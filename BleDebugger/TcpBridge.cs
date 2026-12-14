using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace BlueTooth_Connection
{
    /// <summary>
    /// TCP 桥接类 - 实现 TCP 服务与 BLE 之间的双向数据转发
    /// TCP 客户端发送数据 → 转发到 BLE Write
    /// BLE 收到 Notify 数据 → 转发到所有 TCP 客户端
    /// </summary>
    public class TcpBridge : IDisposable
    {
        private TcpListener _listener;
        private CancellationTokenSource _cts;
        private readonly ConcurrentDictionary<string, TcpClient> _clients = new ConcurrentDictionary<string, TcpClient>();
        private readonly object _clientsLock = new object();

        // BLE 数据接收回调（收到蓝牙数据时触发）
        private Action<byte[]> _bleReceiveCallback;

        // TCP 数据接收回调（收到 TCP 数据时触发，可选，用于日志/调试）
        private Action<string, byte[]> _tcpReceiveCallback;

        // 日志回调
        private Action<string> _logCallback;

        // 端口号
        private int _port;
        private bool _isRunning;

        public bool IsRunning => _isRunning;
        public int Port => _port;
        public int ClientCount => _clients.Count;

        /// <summary>
        /// 启动 TCP 服务
        /// </summary>
        /// <param name="port">监听端口</param>
        /// <returns>是否启动成功</returns>
        public bool Start(int port)
        {
            if (_isRunning)
            {
                Log("[TCP] 服务已在运行中");
                return false;
            }

            try
            {
                _port = port;
                _cts = new CancellationTokenSource();
                _listener = new TcpListener(IPAddress.Any, port);
                _listener.Start();

                _isRunning = true;

                // 异步接受客户端连接
                _ = AcceptClientsAsync(_cts.Token);

                Log($"[TCP] 服务已启动，监听端口: {port}");
                return true;
            }
            catch (Exception ex)
            {
                Log($"[TCP] 启动失败: {ex.Message}");
                Stop();
                return false;
            }
        }

        /// <summary>
        /// 停止 TCP 服务
        /// </summary>
        public void Stop()
        {
            _isRunning = false;

            try
            {
                _cts?.Cancel();
            }
            catch { }

            // 关闭所有客户端连接
            lock (_clientsLock)
            {
                foreach (var client in _clients.Values)
                {
                    try { client.Close(); } catch { }
                }
                _clients.Clear();
            }

            try
            {
                _listener?.Stop();
            }
            catch { }

            _cts?.Dispose();
            _cts = null;
            _listener = null;

            Log("[Lua] 服务已停止");
        }

        /// <summary>
        /// 异步接受客户端连接
        /// </summary>
        private async Task AcceptClientsAsync(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested && _listener != null)
            {
                try
                {
                    // 不传 ct，让 AcceptTcpClientAsync 无限等待连接
                    // 当 Stop() 被调用时，_listener 被 Close()，这里会自然结束
                    var client = await _listener.AcceptTcpClientAsync();
                    var clientId = Guid.NewGuid().ToString("N").Substring(0, 8);

                    // 添加到客户端列表
                    lock (_clientsLock)
                    {
                        _clients[clientId] = client;
                    }

                    Log($"[TCP] 客户端连接: {clientId} ({((IPEndPoint)client.Client.RemoteEndPoint).Address}:{((IPEndPoint)client.Client.RemoteEndPoint).Port})");

                    // 为每个客户端启动数据接收任务（传 CancellationToken.None 防止 ct 取消时中断读取）
                    _ = ReceiveFromClientAsync(clientId, client);
                }
                catch (ObjectDisposedException)
                {
                    // _listener 被 Close()，正常退出
                    break;
                }
                catch (Exception ex)
                {
                    if (_isRunning)
                    {
                        Log($"[TCP] 接受客户端异常: {ex.Message}");
                    }
                }
            }
        }

        /// <summary>
        /// 从 TCP 客户端接收数据
        /// </summary>
        private async Task ReceiveFromClientAsync(string clientId, TcpClient client)
        {
            var buffer = new byte[1024];
            var sb = new StringBuilder();

            try
            {
                var stream = client.GetStream();
                while (client.Connected)
                {
                    // 使用 CancellationToken.None，让读取操作在客户端断开时自然返回 0
                    int bytesRead = await stream.ReadAsync(buffer, 0, buffer.Length);
                    if (bytesRead == 0)
                    {
                        // 客户端断开连接
                        break;
                    }

                    // 触发 TCP 数据接收回调
                    byte[] data = new byte[bytesRead];
                    Array.Copy(buffer, data, bytesRead);
                    _tcpReceiveCallback?.Invoke(clientId, data);

                    // 直接将数据转发给 BLE（byte[] 原始数据）
                    _bleReceiveCallback?.Invoke(data);

                    // 同时尝试按行转发（用于文本协议）
                    sb.Clear();
                    for (int i = 0; i < bytesRead; i++)
                    {
                        char c = (char)buffer[i];
                        if (c == '\n')
                        {
                            string line = sb.ToString();
                            if (line.EndsWith("\r"))
                                line = line.Substring(0, line.Length - 1);

                            if (!string.IsNullOrEmpty(line))
                            {
                                // 将文本行转换为字节并转发给 BLE
                                byte[] lineData = Encoding.UTF8.GetBytes(line);
                                _bleReceiveCallback?.Invoke(lineData);
                            }
                            sb.Clear();
                        }
                        else if (c != '\r')
                        {
                            sb.Append(c);
                        }
                    }
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                if (_isRunning)
                {
                    Log($"[TCP] 客户端 {clientId} 接收异常: {ex.Message}");
                }
            }
            finally
            {
                // 移除客户端
                lock (_clientsLock)
                {
                    _clients.TryRemove(clientId, out _);
                }

                try { client.Close(); } catch { }
                Log($"[TCP] 客户端断开: {clientId}");
            }
        }

        /// <summary>
        /// 从 BLE 接收数据并转发给所有 TCP 客户端
        /// </summary>
        /// <param name="data">BLE 收到的原始字节数据</param>
        public void OnBleDataReceived(byte[] data)
        {
            if (data == null || data.Length == 0) return;

            lock (_clientsLock)
            {
                if (_clients.Count == 0) return;

                var disconnectedClients = new List<string>();

                foreach (var kvp in _clients)
                {
                    try
                    {
                        if (kvp.Value.Connected)
                        {
                            var stream = kvp.Value.GetStream();
                            stream.Write(data, 0, data.Length);
                            stream.Flush();
                        }
                        else
                        {
                            disconnectedClients.Add(kvp.Key);
                        }
                    }
                    catch (Exception ex)
                    {
                        Log($"[TCP] 转发到客户端 {kvp.Key} 失败: {ex.Message}");
                        disconnectedClients.Add(kvp.Key);
                    }
                }

                // 清理断开的客户端
                foreach (var clientId in disconnectedClients)
                {
                    if (_clients.TryRemove(clientId, out TcpClient removedClient))
                    {
                        try { removedClient.Close(); } catch { }
                    }
                }
            }

            // 日志输出
            string hexStr = BitConverter.ToString(data).Replace("-", " ");
            Log($"[TCP] 转发 BLE→TCP ({_clients.Count} 客户端): {hexStr}");
        }

        /// <summary>
        /// 从 BLE 接收文本数据并转发给所有 TCP 客户端
        /// </summary>
        /// <param name="text">BLE 收到的文本数据</param>
        public void OnBleTextReceived(string text)
        {
            if (string.IsNullOrEmpty(text)) return;

            byte[] data = Encoding.UTF8.GetBytes(text);
            OnBleDataReceived(data);
        }

        /// <summary>
        /// 发送数据到所有 TCP 客户端
        /// </summary>
        /// <param name="data">要发送的字节数据</param>
        /// <returns>成功发送的客户端数量</returns>
        public int SendToAll(byte[] data)
        {
            if (data == null || data.Length == 0) return 0;

            int sent = 0;
            lock (_clientsLock)
            {
                foreach (var kvp in _clients)
                {
                    try
                    {
                        if (kvp.Value.Connected)
                        {
                            var stream = kvp.Value.GetStream();
                            stream.Write(data, 0, data.Length);
                            stream.Flush();
                            sent++;
                        }
                    }
                    catch { }
                }
            }
            return sent;
        }

        /// <summary>
        /// 发送文本到所有 TCP 客户端
        /// </summary>
        /// <param name="text">要发送的文本</param>
        /// <returns>成功发送的客户端数量</returns>
        public int SendTextToAll(string text)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            byte[] data = Encoding.UTF8.GetBytes(text);
            return SendToAll(data);
        }

        /// <summary>
        /// 设置 BLE 数据接收回调（收到 TCP 数据后调用此回调发送到 BLE）
        /// </summary>
        public void SetBleReceiveCallback(Action<byte[]> callback)
        {
            _bleReceiveCallback = callback;
        }

        /// <summary>
        /// 设置 TCP 数据接收回调（收到 TCP 数据时触发，用于日志）
        /// </summary>
        public void SetTcpReceiveCallback(Action<string, byte[]> callback)
        {
            _tcpReceiveCallback = callback;
        }

        /// <summary>
        /// 设置日志回调
        /// </summary>
        public void SetLogCallback(Action<string> callback)
        {
            _logCallback = callback;
        }

        /// <summary>
        /// 清除 BLE 数据接收回调
        /// </summary>
        public void ClearBleReceiveCallback()
        {
            _bleReceiveCallback = null;
        }

        /// <summary>
        /// 清除 TCP 数据接收回调
        /// </summary>
        public void ClearTcpReceiveCallback()
        {
            _tcpReceiveCallback = null;
        }

        private void Log(string message)
        {
            _logCallback?.Invoke(message);
        }

        public void Dispose()
        {
            Stop();
        }
    }
}
