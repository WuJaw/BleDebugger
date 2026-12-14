using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MoonSharp.Interpreter;
using System.Collections;

namespace BlueTooth_Connection
{
    /// <summary>
    /// Lua 脚本引擎 - 使用 MoonSharp
    /// 专用线程执行模式：所有 MoonSharp 操作都在专用线程上执行
    /// </summary>
    public class LuaEngine : IDisposable
    {
        private Script _script;
        private CancellationTokenSource _cts;
        private bool _isRunning;
        private volatile bool _clearingQueue;
        private volatile bool _userStopped;  // 区分用户主动停止和脚本自然结束
        private volatile bool _stoppedNotified;  // 防止 OnScriptStopped 重复调用
        private volatile bool _forceStop;  // 强制停止标志：一旦设置，任何 delay()/ble.wait() 立即失败
        private readonly ManualResetEventSlim _forceStopEvent = new ManualResetEventSlim(false);  // 供 ble.wait() 监听
        private readonly SemaphoreSlim _runLock = new SemaphoreSlim(1, 1);
        
        // Script 版本号：每次 ResetAll() 时递增，用于废弃旧队列中的回调
        private volatile int _scriptVersion;

        // 运行 ID 计数器：防止并发调用 RunScriptAsync
        private int _runIdCounter;
        private volatile int _currentRunId;
        
        // 专用线程和任务队列
        private readonly Thread _luaThread;
        private BlockingCollection<Action> _actionQueue = new BlockingCollection<Action>();

        // BLE API 引用（用于清回调）
        private BleApiBridge _bleApi;
        
        // TCP 桥接引用（用于重置时停止服务）
        private TcpBridge _tcpBridge;
        
        // Lua 线程初始化完成信号
        private readonly ManualResetEventSlim _scriptReady = new ManualResetEventSlim(false);
        


        public event Action<string> OnLog;
        public event Action<string> OnError;
        public event Action OnScriptStarted;
        public event Action OnScriptStopped;
        public event Action OnScriptDone;  // 脚本自然执行完毕（DoString 返回，不一定是停止）

        public bool IsRunning => _isRunning;
        /// <summary>
        /// 强制停止标志（供 BleApiBridge.ble.wait() 使用）
        /// </summary>
        public bool IsForceStopping => _forceStop;
        /// <summary>
        /// 强制停止事件（供 BleApiBridge.ble.wait() 使用 WaitHandle.WaitAny）
        /// </summary>
        public WaitHandle ForceStopWaitHandle => _forceStopEvent.WaitHandle;

        /// <summary>
        /// 主窗体日志输出（Lua 运行时通过 Lua 日志输出，否则忽略）
        /// </summary>
        public void LogPublic(string message)
        {
            OnLog?.Invoke(message);
        }

        public LuaEngine() : this(null) { }

        public LuaEngine(BleApiBridge bleApi)
        {
            _bleApi = bleApi;
            // 创建专用 Lua 执行线程
            _luaThread = new Thread(LuaThreadMain)
            {
                IsBackground = true,
                Name = "LuaEngine_Thread"
            };
            _luaThread.Start();
        }

        /// <summary>
        /// 专用 Lua 线程主循环
        /// </summary>
        private void LuaThreadMain()
        {
            // 在 Lua 线程上创建 MoonSharp Script
            _script = new Script(CoreModules.Preset_SoftSandbox);

            // 注册核心全局函数（print/delay/tick/now/strToBytes/bytesToStr/bytesToHex）
            RegisterCoreGlobals(_script);

            // 通知初始化完成
            _scriptReady.Set();

            // 处理任务队列
            // 注意：本线程永不主动 break。_clearingQueue 仅表示"丢弃待处理回调"，
            // 由本线程在队列排空后自行复位，避免 Stop 后线程自杀导致 onNotify /
            // onDeviceFound / tcp.onData 等回调永久失效（原 break 写法存在竞态死亡）。
            while (!_actionQueue.IsCompleted)
            {
                Action action = null;
                if (_actionQueue.TryTake(out action, 10))
                {
                    // 处于清空阶段时，丢弃任务（Stop/Reset 后不再触发旧回调）
                    if (_clearingQueue)
                    {
                        if (_actionQueue.Count == 0)
                            _clearingQueue = false;
                        continue;
                    }

                    try { action(); }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"[LuaEngine] 队列执行错误: {ex.Message}");
                    }
                }
                else
                {
                    // TryTake 超时（队列暂时为空）。若仍处于清空阶段且队列确已空，复位标记。
                    if (_clearingQueue && _actionQueue.Count == 0)
                    {
                        _clearingQueue = false;
                    }
                }
            }
        }

        // 注：原 ExecuteOnLuaThread / ExecuteOnLuaThreadAsync 为未使用的死代码，已删除。

        #region 共享 API 注册（初始化与 ResetAll 复用，消除重复注册）

        /// <summary>
        /// 注册核心全局函数（print/delay/tick/now/strToBytes/bytesToStr/bytesToHex）。
        /// 供初始化与 ResetAll 重建 Script 时复用，避免多处复制粘贴。
        /// </summary>
        private void RegisterCoreGlobals(Script script)
        {
            script.Globals["print"] = (Action<object>)((msg) =>
            {
                string output = msg?.ToString() ?? "nil";
                System.Diagnostics.Debug.WriteLine($"[Lua] {output}");
                OnLog?.Invoke(output);
            });
            script.Globals["delay"] = (Action<int>)Sleep;
            script.Globals["tick"] = (Func<long>)(() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            script.Globals["now"] = (Func<string>)(() => DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff"));

            script.Globals["strToBytes"] = (Func<string, string, Table>)((str, enc) =>
            {
                System.Text.Encoding encoding = GetEncoding(enc);
                byte[] bytes = encoding.GetBytes(str ?? "");
                var tbl = new Table(script);
                for (int i = 0; i < bytes.Length; i++) tbl[i + 1] = bytes[i];
                return tbl;
            });
            script.Globals["bytesToStr"] = (Func<object, string, string>)((data, enc) =>
            {
                byte[] bytes = ConvertToBytes(data);
                return GetEncoding(enc).GetString(bytes);
            });
            script.Globals["bytesToHex"] = (Func<object, string>)((data) =>
            {
                byte[] bytes = ConvertToBytes(data);
                return string.Join(" ", bytes.Select(b => b.ToString("X2")));
            });
        }

        /// <summary>
        /// 注册 ble.* 全局表（含 onDeviceFound/onNotify，带版本号失效保护）。
        /// version 用于废弃 ResetAll 后的旧回调，避免旧脚本回调在重建后误触发。
        /// </summary>
        private void RegisterBleApis(Script script, int version)
        {
            if (_bleApi == null) return;

            Table bleTable = new Table(script);
            script.Globals["ble"] = bleTable;

            bleTable["scan"] = (Func<int, int>)_bleApi.Scan;
            bleTable["startScan"] = (Action)_bleApi.StartScan;
            bleTable["stopScan"] = (Action)_bleApi.StopScan;
            bleTable["connect"] = (Action<string>)_bleApi.Connect;
            bleTable["write"] = (Action<string, string, object>)_bleApi.Write;
            bleTable["read"] = (Func<string, string, object>)_bleApi.Read;
            bleTable["disconnect"] = (Action)_bleApi.Disconnect;
            bleTable["isConnected"] = (Func<bool>)_bleApi.IsConnected;
            bleTable["wait"] = (Func<int, object>)((int timeoutMs) =>
            {
                if (_forceStop) throw new ScriptRuntimeException("script was stopped");
                return _bleApi.WaitForNotify(timeoutMs);
            });
            bleTable["lastData"] = (Func<object>)_bleApi.GetLastData;
            bleTable["log"] = (Action<string>)_bleApi.Log;
            bleTable["getCharacteristics"] = (Func<string, Table>)_bleApi.GetCharacteristics;
            bleTable["enableNotify"] = (Func<string, bool, bool>)_bleApi.EnableNotify;
            bleTable["enableIndicate"] = (Func<string, bool>)_bleApi.EnableIndicate;
            bleTable["setConnectionParams"] = (Func<ushort, ushort, ushort, bool>)_bleApi.SetConnectionParameters;
            bleTable["pairDevice"] = (Action)_bleApi.PairDevice;
            bleTable["crc16"] = (Func<byte[], ushort>)_bleApi.Crc16;
            bleTable["getMAC"] = (Func<Table>)_bleApi.GetMAC;

            int ver1 = version;
            bleTable["onDeviceFound"] = (Action<object>)((luaCallback) =>
            {
                _bleApi.SetDeviceFoundCallback((deviceInfo) =>
                {
                    int cv = ver1;
                    _actionQueue.Add(() =>
                    {
                        if (_scriptVersion != cv) return;  // 废弃旧版本回调
                        try { _script.Call(luaCallback, deviceInfo); }
                        catch (ScriptRuntimeException ex) { OnError?.Invoke($"回调错误: {ex.DecoratedMessage}"); }
                    });
                });
            });

            int ver2 = version;
            bleTable["onNotify"] = (Action<object>)((luaCallback) =>
            {
                _bleApi.SetNotifyCallback((data) =>
                {
                    int cv = ver2;
                    _actionQueue.Add(() =>
                    {
                        if (_scriptVersion != cv) return;
                        try { _script.Call(luaCallback, data); }
                        catch (ScriptRuntimeException ex) { OnError?.Invoke($"Notify回调错误: {ex.DecoratedMessage}"); }
                    });
                });
            });
        }

        /// <summary>
        /// 注册 aes.* 全局表（加密/解密）。
        /// </summary>
        private void RegisterAesApis(Script script)
        {
            if (_bleApi == null) return;

            Table aesTable = new Table(script);
            script.Globals["aes"] = aesTable;

            aesTable["encrypt"] = (Func<object, object>)((data) =>
            {
                var bytes = ConvertToBytes(data);
                var encrypted = _bleApi.AesEncrypt(bytes);
                return ConvertToLuaTable(encrypted);
            });
            aesTable["decrypt"] = (Func<object, object>)((data) =>
            {
                var bytes = ConvertToBytes(data);
                var decrypted = _bleApi.AesDecrypt(bytes);
                return ConvertToLuaTable(decrypted);
            });
        }

        /// <summary>
        /// 注册 tcp.* 全局表（含 onData/onEvent，带版本号失效保护）。
        /// </summary>
        private void RegisterTcpApis(Script script, int version)
        {
            if (_tcpBridge == null) return;

            Table tcpTable = new Table(script);
            script.Globals["tcp"] = tcpTable;

            tcpTable["start"] = (Func<int, bool>)((port) => _tcpBridge.Start(port));
            tcpTable["stop"] = (Action)(() => _tcpBridge.Stop());
            tcpTable["status"] = (Func<string>)(() =>
            {
                if (!_tcpBridge.IsRunning) return "stopped";
                return $"running:" + _tcpBridge.Port;
            });
            tcpTable["clients"] = (Func<int>)(() => _tcpBridge.ClientCount);
            tcpTable["send"] = (Func<object, int>)((data) =>
            {
                var bytes = ConvertToBytes(data);
                return _tcpBridge.SendToAll(bytes);
            });
            tcpTable["sendText"] = (Func<string, int>)((text) => _tcpBridge.SendTextToAll(text));

            int ver3 = version;
            tcpTable["onData"] = (Action<object>)((luaCallback) =>
            {
                _tcpBridge.SetTcpReceiveCallback((clientId, data) =>
                {
                    int cv = ver3;
                    _actionQueue.Add(() =>
                    {
                        if (_scriptVersion != cv) return;
                        try { _script.Call(luaCallback, clientId, ConvertToLuaTable(data)); }
                        catch (ScriptRuntimeException ex) { OnError?.Invoke($"TCP回调错误: {ex.DecoratedMessage}"); }
                    });
                });
            });

            int ver4 = version;
            tcpTable["onEvent"] = (Action<object>)((luaCallback) =>
            {
                _tcpBridge.SetLogCallback((msg) =>
                {
                    OnLog?.Invoke(msg);
                    int cv = ver4;
                    _actionQueue.Add(() =>
                    {
                        if (_scriptVersion != cv) return;
                        try { _script.Call(luaCallback, msg); }
                        catch { }
                    });
                });
            });
        }

        #endregion

        /// <summary>
        /// 获取 Lua 脚本实例
        /// </summary>
        public Script GetScript()
        {
            return _script;
        }

        /// <summary>
        /// 注册 BLE API 桥接对象
        /// </summary>
        public void RegisterBleApi(BleApiBridge bleApi)
        {
            // 等待 Lua 脚本引擎初始化完成
            _scriptReady.Wait();

            bleApi.SetCancelWaitHandle(_forceStopEvent.WaitHandle);  // 注入取消事件
            bleApi.SetLogCallback((msg) => OnLog?.Invoke(msg));

            // 统一注册所有 Lua API（核心全局 + ble + aes），消除重复注册
            RegisterCoreGlobals(_script);
            RegisterBleApis(_script, _scriptVersion);
            RegisterAesApis(_script);
        }

        /// <summary>
        /// 注册 TCP 桥接对象
        /// </summary>
        public void RegisterTcpBridge(TcpBridge tcpBridge)
        {
            // 保存引用用于 ResetAll
            _tcpBridge = tcpBridge;
            
            // 等待 Lua 脚本引擎初始化完成
            _scriptReady.Wait();

            // 日志转发（onEvent 注册后会覆盖此基础转发器，行为与原实现一致）
            tcpBridge.SetLogCallback((msg) => OnLog?.Invoke(msg));

            // 统一注册 tcp.* API（含 onData/onEvent，带版本号失效保护）
            RegisterTcpApis(_script, _scriptVersion);
        }




        /// <summary>
        /// 将 Lua table 转换为字节数组
        /// </summary>
        private byte[] ConvertToBytes(object data)
        {
            if (data == null) return new byte[0];

            var list = new List<byte>();

            if (data is Table table)
            {
                foreach (var item in table.Values)
                {
                    if (item.Type == DataType.Number)
                    {
                        list.Add((byte)item.Number);
                    }
                    else if (item.Type == DataType.String && item.String.Length > 0)
                    {
                        list.Add((byte)item.String[0]);
                    }
                }
            }
            else if (data is byte[] bytes)
            {
                return bytes;
            }

            return list.ToArray();
        }

        /// <summary>
        /// 将字节数组转换为 Lua table
        /// </summary>
        private object ConvertToLuaTable(byte[] data)
        {
            var table = new Table(_script);
            if (data != null)
            {
                for (int i = 0; i < data.Length; i++)
                {
                    table[i + 1] = data[i];
                }
            }
            return table;
        }

        /// <summary>
        /// 安全释放运行锁：SemaphoreSlim 在计数已为最大值时 Release 会抛 SemaphoreFullException，
        /// 在 Stop/Reset 已释放锁的竞态场景下可能出现，这里吞掉该异常以保证“运行”按钮不卡死。
        /// </summary>
        private void SafeReleaseRunLock()
        {
            try { _runLock.Release(); }
            catch (SemaphoreFullException) { }
        }

        /// <summary>
        /// 执行 Lua 脚本（fire-and-forget）
        /// SemaphoreSlim.Release() 可在任何线程调用，无需和 Wait() 同一线程
        /// </summary>
        public void RunScriptAsync(string luaCode)
        {
            if (!_runLock.Wait(0))
            {
                OnError?.Invoke("脚本正在运行中，请先停止");
                return;
            }

            _isRunning = true;
            _cts = new CancellationTokenSource();
            _userStopped = false;
            _stoppedNotified = false;
            _forceStop = false;  // 重置停止标志
            _forceStopEvent.Reset();  // 重置事件
            int runId = Interlocked.Increment(ref _runIdCounter);

            OnScriptStarted?.Invoke();

            // 关键：确保 Lua 引擎已初始化完成
            _scriptReady.Wait();

            // 必须在入队前设置，确保 Lua 线程执行 finally 时 _currentRunId 已是最新值（避免竞态导致锁不释放）
            _currentRunId = runId;

            // 改造：将 DoString 作为动作入队，由 Lua 专用线程执行，
            // 从而与 onNotify/onDeviceFound/tcp.onData 等回调共用同一线程，
            // 彻底消除“线程池线程执行脚本主体 + Lua 线程执行回调”对同一 Script 的并发竞争。
            int capturedRunId = runId;
            _actionQueue.Add(() =>
            {
                bool wasStopped = false;
                try
                {
                    _script.DoString(luaCode);
                }
                catch (SyntaxErrorException ex)
                {
                    OnError?.Invoke($"Lua 语法错误: {ex.DecoratedMessage}");
                }
                catch (ScriptRuntimeException ex) when (ex.DecoratedMessage != null && ex.DecoratedMessage.Contains("was stopped"))
                {
                    // _forceStop 触发的停止，不报告错误
                }
                catch (ScriptRuntimeException ex)
                {
                    OnError?.Invoke($"Lua 运行时错误: {ex.DecoratedMessage}");
                }
                catch (OperationCanceledException)
                {
                    // 用户主动停止，不报告错误
                }
                catch (Exception ex)
                {
                    OnError?.Invoke(ex.Message);
                }
                finally
                {
                    // 仅当本次运行仍然活跃时才释放锁和触发事件
                    if (_currentRunId == capturedRunId)
                    {
                        _isRunning = false;
                        _currentRunId = 0;
                        _cts?.Dispose();
                        _cts = null;
                        SafeReleaseRunLock();

                        wasStopped = _userStopped;
                        if (wasStopped)
                        {
                            if (!_stoppedNotified)
                            {
                                _stoppedNotified = true;
                                OnScriptStopped?.Invoke();
                            }
                        }
                        else
                        {
                            OnScriptDone?.Invoke();
                        }
                    }
                }
            });
        }

        /// <summary>
        /// 完全重置 Lua 环境（模拟"重启程序"效果）
        /// 停止服务、清空队列、清除所有回调、重建 Script
        /// </summary>
        public void ResetAll()
        {
            // 1. 取消脚本执行
            _userStopped = true;
            _forceStop = true;  // 立即中断任何 delay()/ble.wait()
            _forceStopEvent.Set();  // 唤醒任何阻塞中的 ble.wait()
            if (_cts != null)
            {
                _cts.Cancel();
            }

            // 2. 停止 TCP、清除回调（在清队列之前，防止新回调入队）
            _tcpBridge?.Stop();
            _tcpBridge?.ClearBleReceiveCallback();
            _tcpBridge?.ClearTcpReceiveCallback();

            // 3. 重置 BLE 状态
            _bleApi?.ResetAll();

            // 4. 释放锁（允许重新运行）
            SafeReleaseRunLock();

            // 5. 立即触发 OnScriptStopped
            if (_isRunning && !_stoppedNotified)
            {
                _stoppedNotified = true;
                OnScriptStopped?.Invoke();
            }
            _isRunning = false;
            _currentRunId = 0;
            _cts?.Dispose();
            _cts = null;

            // 6. 准备 Script 重建任务
            int newVersion = _scriptVersion + 1;
            Action rebuildScript = () => {
                _scriptVersion = newVersion;
                // 创建新的 MoonSharp Script
                _script = new Script(CoreModules.Preset_SoftSandbox);

                // 更新 BleApiBridge 的 Script 引用
                _bleApi?.ResetScript(_script);

                // 统一注册所有 API（核心全局 + ble + aes + tcp），与初始化共用同一组方法，消除重复
                RegisterCoreGlobals(_script);
                RegisterBleApis(_script, newVersion);
                RegisterAesApis(_script);
                RegisterTcpApis(_script, newVersion);
            };  // 关闭 rebuildScript lambda

            // 关键：先 drain，再加入 rebuildScript
            // 如果先加再 drain，rebuildScript 会被 TryTake 移除（永远得不到执行）
            // 先 drain 结束后，Lua 线程开始处理 rebuildScript
            _clearingQueue = true;
            while (_actionQueue.TryTake(out Action _)) { }
            _clearingQueue = false;
            _actionQueue.Add(rebuildScript);
        }

        /// <summary>
        /// 停止脚本执行，清空待处理队列，断开 BLE 回调
        /// </summary>
        public void StopScript()
        {
            _userStopped = true;
            _forceStop = true;  // 立即生效：任何 delay()/ble.wait() 都会立即失败
            _forceStopEvent.Set();  // 唤醒任何阻塞中的 ble.wait()

            if (_cts != null)
            {
                _cts.Cancel();
            }

            // 标记清空状态：Lua 线程的 foreach 会跳过后续入队的任务
            _clearingQueue = true;

            // 清空队列中的所有待处理任务（不替换队列引用，保持 Lua 线程的 GetConsumingEnumerable 有效）
            while (_actionQueue.TryTake(out Action _)) { }

            // 清掉 BLE 设备发现回调，防止新事件继续入队
            _bleApi?.ClearDeviceFoundCallback();
            // 清掉 Notify 数据回调
            _bleApi?.ClearNotifyCallback();
            // 停止 BLE 扫描
            _bleApi?.StopScan();

            // 强制重置运行状态，防止按钮卡死
            bool shouldFireStop = _isRunning;
            _isRunning = false;
            _currentRunId = 0;
            _cts?.Dispose();
            _cts = null;

            // 延迟清除标记，让 Lua 线程有机会跳过旧任务后再接受新任务
            _actionQueue.Add(() => { _clearingQueue = false; });

            // 释放锁（防止脚本意外不结束时锁住按钮）
            SafeReleaseRunLock();

            // 通知 UI 脚本已停止（仅在脚本实际在运行时触发）
            if (shouldFireStop && !_stoppedNotified)
            {
                _stoppedNotified = true;
                OnScriptStopped?.Invoke();
            }
        }

        /// <summary>
        /// 延迟函数（毫秒）- 可被取消
        /// 使用可取消的睡眠模式，确保停止按钮能立即生效
        /// </summary>
        /// <summary>
        /// 根据编码名称获取 Encoding（utf8/ascii/gbk，默认 utf8）
        /// </summary>
        private static System.Text.Encoding GetEncoding(string enc)
        {
            switch ((enc ?? "").ToLowerInvariant().Trim())
            {
                case "ascii": return System.Text.Encoding.ASCII;
                case "gbk":
                case "gb2312":
                    try { return System.Text.Encoding.GetEncoding("GBK"); }
                    catch { return System.Text.Encoding.UTF8; }
                default: return System.Text.Encoding.UTF8;
            }
        }

        private void Sleep(int milliseconds)
        {
            // 优先检查强制停止标志（立即响应 StopScript）
            if (_forceStop)
                throw new ScriptRuntimeException("script was stopped");

            var token = _cts?.Token ?? CancellationToken.None;
            int elapsed = 0;
            int step = 10;  // 每 10ms 检查一次取消，快速响应

            while (elapsed < milliseconds)
            {
                if (_forceStop)
                    throw new ScriptRuntimeException("script was stopped");

                if (token.IsCancellationRequested)
                    throw new ScriptRuntimeException("script was stopped");

                int remaining = milliseconds - elapsed;
                int sleepTime = Math.Min(step, remaining);
                Thread.Sleep(sleepTime);
                elapsed += sleepTime;
            }
        }

        public void Dispose()
        {
            StopScript();
            _actionQueue.CompleteAdding();
            _luaThread.Join(1000);
            _actionQueue.Dispose();
            _scriptReady.Dispose();
            _script = null;
        }
    }
}
