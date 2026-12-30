using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.Advertisement;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Foundation;
using Windows.Security.Cryptography;

namespace BlueTooth_Connection
{
    /// <summary>
    /// 命令行（无界面）BLE 后端：直接用 WinRT API 实现 IBleBackend，
    /// 不依赖任何 WinForms 控件，可在控制台进程（BleDebuggerCli.exe）中独立运行。
    /// 业务逻辑对照 ConnectionFrm 中的同名方法（扫描 / 连接 / 特征发现 / 读 / 写 / Notify / 配对）。
    /// 注意：该文件同时被 BleDebuggerCli.csproj 编译，不要引用 WinForms 或 GUI 项目的其它类型。
    /// </summary>
    public class CliBleBackend : IBleBackend, IDisposable
    {
        private readonly Action<string> _log;

        // 扫描相关
        private readonly object _scanLock = new object();
        private BluetoothLEAdvertisementWatcher _watcher;
        private BlockingCollection<BluetoothLEAdvertisementReceivedEventArgs> _advQueue;
        private Task _pumpTask;

        // 设备列表（按 MAC 去重）
        private class DeviceEntry
        {
            public string Mac;
            public string Name;
            public short Rssi;
        }
        private readonly ConcurrentDictionary<string, DeviceEntry> _devices = new ConcurrentDictionary<string, DeviceEntry>();

        // 连接相关
        private readonly object _connLock = new object();
        private BluetoothLEDevice _currentDevice;
        private readonly List<GattDeviceService> _connectedServices = new List<GattDeviceService>();
        private GattCharacteristic _notifyGatt;
        private Action<byte[]> _notifyCallback;
        private byte[] _lastNotifyData;
        private volatile bool _connectionEstablished;   // 服务发现成功即视为已连接（WinRT 的 ConnectionStatus 刚连上时可能短暂仍为 Disconnected）

        // 已发现特征
        private readonly object _charsLock = new object();
        private readonly ConcurrentDictionary<Guid, GattCharacteristic> _charsByUuid = new ConcurrentDictionary<Guid, GattCharacteristic>();
        private readonly List<(string serviceUuid, string charUuid, GattCharacteristicProperties props)> _allCharacteristics =
            new List<(string serviceUuid, string charUuid, GattCharacteristicProperties props)>();

        private bool _disposed;

        public CliBleBackend(Action<string> log = null)
        {
            _log = log ?? (_ => { });
        }

        private void Log(string message)
        {
            try { _log(message); } catch { }
        }

        public event Action<BluetoothLEAdvertisementReceivedEventArgs, string, string> DeviceFound;

        public bool IsDeviceConnected
        {
            get
            {
                var dev = _currentDevice;
                if (dev == null) return false;
                if (dev.ConnectionStatus == BluetoothConnectionStatus.Connected) return true;
                return _connectionEstablished;
            }
        }

        // ==================== 扫描 ====================

        private void EnsureWatcher()
        {
            if (_watcher != null) return;

            _advQueue = new BlockingCollection<BluetoothLEAdvertisementReceivedEventArgs>();
            _watcher = new BluetoothLEAdvertisementWatcher
            {
                // 主动扫描：同 GUI，保证能收到扫描回复里的设备名
                ScanningMode = BluetoothLEScanningMode.Active
            };
            _watcher.SignalStrengthFilter.InRangeThresholdInDBm = -90;
            _watcher.SignalStrengthFilter.OutOfRangeThresholdInDBm = -90;
            _watcher.SignalStrengthFilter.SamplingInterval = TimeSpan.FromMilliseconds(1.25);
            _watcher.SignalStrengthFilter.OutOfRangeTimeout = TimeSpan.FromMilliseconds(0);
            _watcher.Received += (sender, e) =>
            {
                try { _advQueue.Add(e); } catch { }
            };
            _pumpTask = Task.Run(PumpLoop);
        }

        private void PumpLoop()
        {
            try
            {
                foreach (var e in _advQueue.GetConsumingEnumerable())
                {
                    try { ProcessAdvertisement(e); }
                    catch (Exception ex) { Log("处理广播出错: " + ex.Message); }
                }
            }
            catch (ObjectDisposedException) { }
            catch (InvalidOperationException) { }
        }

        private void ProcessAdvertisement(BluetoothLEAdvertisementReceivedEventArgs e)
        {
            short rssi = e.RawSignalStrengthInDBm;
            ulong uaddress = e.BluetoothAddress;
            string address = BitConverter.ToString(BitConverter.GetBytes(uaddress & 0xFFFFFFFFFFFF).Take(6).Reverse().ToArray(), 0, 6).Replace('-', ':').ToUpper();
            string name = e.Advertisement.LocalName ?? string.Empty;
            string resolvedName = string.IsNullOrEmpty(name) ? address : name;

            var entry = new DeviceEntry { Mac = address, Name = resolvedName, Rssi = rssi };
            bool isDeviceDirty = _devices.TryAdd(address, entry);
            bool shouldReport = isDeviceDirty;
            if (!isDeviceDirty)
            {
                var existing = _devices[address];
                // 仅当拿到非空真实名称且与已有名称不同才更新（与 GUI 一致，防止无名称广播把真名刷回 MAC）
                if (!string.IsNullOrEmpty(name) && existing.Name != resolvedName)
                {
                    _devices[address] = entry;
                    shouldReport = true;
                }
                else if (existing.Rssi != rssi)
                {
                    existing.Rssi = rssi;
                }
            }

            if (shouldReport || ReportEveryAdvertisement)
            {
                DeviceFound?.Invoke(e, address, resolvedName);
            }
        }

        public bool ReportEveryAdvertisement { get; set; }

        public void ScanBleDevice(int timeoutMs = 5000)
        {
            StartScanBle();
            if (timeoutMs > 0)
            {
                Task.Run(async () =>
                {
                    try { await Task.Delay(timeoutMs).ConfigureAwait(false); } catch { }
                    StopScanBle();
                });
            }
        }

        public void StartScanBle()
        {
            if (_disposed) return;
            lock (_scanLock)
            {
                try
                {
                    EnsureWatcher();
                    if (_watcher.Status == BluetoothLEAdvertisementWatcherStatus.Started) return;
                    _watcher.Start();
                }
                catch (Exception ex)
                {
                    Log("启动扫描失败: " + ex.Message);
                }
            }
        }

        public void StopScanBle()
        {
            lock (_scanLock)
            {
                try
                {
                    if (_watcher != null && _watcher.Status == BluetoothLEAdvertisementWatcherStatus.Started)
                        _watcher.Stop();
                }
                catch { }
            }
        }

        // ==================== 连接 / 服务发现 ====================

        /// <summary>
        /// 解析 MAC（支持 AA:BB:CC:DD:EE:FF 或 AABBCCDDEEFF），返回 BluetoothAddress 数值。
        /// </summary>
        private static bool TryParseMac(string mac, out ulong address)
        {
            address = 0;
            if (string.IsNullOrWhiteSpace(mac)) return false;
            string s = mac.Trim().Replace("-", ":").Replace(" ", "");
            if (s.Contains(':'))
            {
                var parts = s.Split(':');
                if (parts.Length != 6 || parts.Any(p => p.Length != 2)) return false;
                s = string.Concat(parts);
            }
            if (s.Length != 12) return false;
            return ulong.TryParse(s, System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out address);
        }

        /// <summary>
        /// 同步等待 WinRT 异步操作完成（带超时）。
        /// </summary>
        private static T WaitFor<T>(IAsyncOperation<T> op, int timeoutMs, string what)
        {
            if (op.Status == AsyncStatus.Completed)
                return op.GetResults();
            if (op.Status != AsyncStatus.Started)
                throw new InvalidOperationException(what + " 失败: " + op.Status);

            using (var done = new ManualResetEventSlim(false))
            {
                T result = default(T);
                AsyncStatus finalStatus = AsyncStatus.Started;
                Exception error = null;

                op.Completed = (info, status) =>
                {
                    try
                    {
                        finalStatus = status;
                        if (status == AsyncStatus.Completed)
                            result = info.GetResults();
                        else if (status == AsyncStatus.Error)
                            error = info.ErrorCode;
                    }
                    catch (Exception ex)
                    {
                        error = ex;
                    }
                    finally
                    {
                        try { done.Set(); } catch { }
                    }
                };

                if (!done.Wait(timeoutMs))
                {
                    try { op.Cancel(); } catch (Exception) { }
                    throw new TimeoutException(what + " 超时（" + timeoutMs + "ms）");
                }

                if (finalStatus != AsyncStatus.Completed || error != null)
                    throw new InvalidOperationException(what + " 失败: " + (error != null ? error.Message : finalStatus.ToString()));

                return result;
            }
        }

        public void ConnectDevice(string macAddress)
        {
            if (string.IsNullOrEmpty(macAddress)) return;

            if (!TryParseMac(macAddress, out ulong address))
            {
                Log("MAC 地址格式错误: " + macAddress);
                return;
            }

            StopScanBle();

            const int attempts = 3;
            for (int attempt = 1; attempt <= attempts; attempt++)
            {
                try
                {
                    var device = WaitFor(BluetoothLEDevice.FromBluetoothAddressAsync(address), 15000, "连接设备");
                    if (device == null)
                        Log("Windows 未返回蓝牙设备: " + macAddress);
                    else
                        DiscoverDevice(device);
                    if (_connectionEstablished) return;
                }
                catch (Exception ex)
                {
                    Log("连接失败: " + ex.Message);
                }

                CleanupConnection();
                if (attempt < attempts)
                {
                    int delayMs = 1000 * attempt;
                    Log($"第 {attempt}/{attempts} 次连接失败，等待 {delayMs}ms 后重试 {macAddress}");
                    Thread.Sleep(delayMs);
                }
            }
        }

        private void DiscoverDevice(BluetoothLEDevice device)
        {
            lock (_connLock)
            {
                // 若已有旧连接，先清理
                CleanupConnectionLocked();
                device.ConnectionStatusChanged -= OnConnectionStatusChanged;
                device.ConnectionStatusChanged += OnConnectionStatusChanged;
                _currentDevice = device;
            }

            try
            {
                var svcResult = WaitFor(device.GetGattServicesAsync(BluetoothCacheMode.Uncached), 20000, "获取 GATT 服务");
                if (svcResult.Status != GattCommunicationStatus.Success)
                {
                    Log("获取服务失败: " + svcResult.Status);
                    CleanupConnection();
                    return;
                }

                var services = svcResult.Services;
                if (services == null || services.Count == 0)
                {
                    Log("获取服务数量为0,请尝试断电后重连");
                    CleanupConnection();
                    return;
                }
                Log("连接成功,获取服务数量: " + services.Count);

                lock (_connLock)
                {
                    foreach (var s in services)
                        _connectedServices.Add(s);
                }

                int charCount = 0;
                foreach (var svc in services)
                {
                    try
                    {
                        var charResult = WaitFor(svc.GetCharacteristicsAsync(), 15000, "获取特征");
                        if (charResult.Status != GattCommunicationStatus.Success) continue;
                        foreach (var c in charResult.Characteristics)
                        {
                            lock (_charsLock)
                            {
                                var item = (svc.Uuid.ToString(), c.Uuid.ToString(), c.CharacteristicProperties);
                                _allCharacteristics.Add(item);
                                _charsByUuid.TryAdd(c.Uuid, c);
                            }
                            charCount++;
                        }
                    }
                    catch (Exception ex)
                    {
                        Log("读取服务特征失败: " + ex.Message);
                    }
                }
                Log("特征发现完成，共 " + charCount + " 个特征");
                _connectionEstablished = true;
            }
            catch (Exception ex)
            {
                Log("服务发现失败: " + ex.Message);
                CleanupConnection();
            }
        }

        private void OnConnectionStatusChanged(BluetoothLEDevice sender, object args)
        {
            try
            {
                if (sender.ConnectionStatus == BluetoothConnectionStatus.Disconnected)
                {
                    Log("[系统] 连接已断开！！！");
                    // 不在 WinRT 回调里直接释放设备对象，交给线程池处理
                    Task.Run(() =>
                    {
                        lock (_connLock)
                        {
                            if (ReferenceEquals(_currentDevice, sender))
                                CleanupConnectionLocked();
                        }
                    });
                }
            }
            catch { }
        }

        private void CleanupConnectionLocked()
        {
            _connectionEstablished = false;
            if (_notifyGatt != null)
            {
                try
                {
                    _ = _notifyGatt.WriteClientCharacteristicConfigurationDescriptorAsync(
                        GattClientCharacteristicConfigurationDescriptorValue.None);
                    _notifyGatt.ValueChanged -= NotifyValueChanged;
                }
                catch { }
                _notifyGatt = null;
            }

            foreach (var service in _connectedServices)
            {
                try { service.Dispose(); } catch { }
            }
            _connectedServices.Clear();

            if (_currentDevice != null)
            {
                try
                {
                    _currentDevice.ConnectionStatusChanged -= OnConnectionStatusChanged;
                    _currentDevice.Dispose();
                }
                catch { }
                _currentDevice = null;
            }

            lock (_charsLock)
            {
                _charsByUuid.Clear();
                _allCharacteristics.Clear();
            }
        }

        private void CleanupConnection()
        {
            lock (_connLock)
            {
                CleanupConnectionLocked();
            }
        }

        public void DisconnectDevice()
        {
            CleanupConnection();
        }

        public void ResetBleState()
        {
            StopScanBle();
            CleanupConnection();
            _devices.Clear();
        }

        // ==================== 数据读写 ====================

        private GattCharacteristic FindCharacteristic(Guid guid)
        {
            _charsByUuid.TryGetValue(guid, out GattCharacteristic ch);
            return ch;
        }

        public void WriteData(string serviceUuid, string charUuid, byte[] data)
        {
            TryWriteData(serviceUuid, charUuid, data);
        }

        public bool TryWriteData(string serviceUuid, string charUuid, byte[] data)
        {
            data = data ?? new byte[0];
            try
            {
                if (!Guid.TryParse(charUuid, out Guid guid))
                {
                    Log("特征值 UUID 格式错误: " + charUuid);
                    return false;
                }
                var ch = FindCharacteristic(guid);
                if (ch == null || !Guid.TryParse(serviceUuid, out Guid service) || ch.Service.Uuid != service)
                {
                    Log("未找到特征值: " + charUuid);
                    return false;
                }
                var status = WaitFor(ch.WriteValueAsync(CryptographicBuffer.CreateFromByteArray(data)), 10000, "写入特征值");
                if (status == GattCommunicationStatus.Success)
                    Log("写入成功: " + BitConverter.ToString(data));
                else
                    Log("写入失败: " + status);
                return status == GattCommunicationStatus.Success;
            }
            catch (Exception ex)
            {
                Log("写入错误: " + ex.Message);
                return false;
            }
        }

        public byte[] ReadData(string serviceUuid, string charUuid)
        {
            try
            {
                if (!Guid.TryParse(charUuid, out Guid guid)) return new byte[0];
                var ch = FindCharacteristic(guid);
                if (ch == null)
                {
                    Log("未找到特征值: " + charUuid);
                    return new byte[0];
                }
                var result = WaitFor(ch.ReadValueAsync(), 10000, "读取特征值");
                if (result.Status == GattCommunicationStatus.Success)
                {
                    CryptographicBuffer.CopyToByteArray(result.Value, out byte[] data);
                    data = data ?? new byte[0];
                    Log("读取成功: " + BitConverter.ToString(data));
                    return data;
                }
                Log("读取失败: " + result.Status);
            }
            catch (Exception ex)
            {
                Log("读取错误: " + ex.Message);
            }
            return new byte[0];
        }

        public List<(string serviceUuid, string charUuid, GattCharacteristicProperties props)> GetCharacteristicsInfo(string filter = "")
        {
            List<(string serviceUuid, string charUuid, GattCharacteristicProperties props)> snapshot;
            lock (_charsLock)
            {
                snapshot = new List<(string, string, GattCharacteristicProperties)>(_allCharacteristics);
            }

            if (string.IsNullOrWhiteSpace(filter) || filter.Equals("all", StringComparison.OrdinalIgnoreCase))
                return snapshot;

            filter = filter.Trim().ToLowerInvariant();
            GattCharacteristicProperties? matchFlag = null;
            switch (filter)
            {
                case "read": matchFlag = GattCharacteristicProperties.Read; break;
                case "write": matchFlag = GattCharacteristicProperties.Write; break;
                case "writewithoutresponse": matchFlag = GattCharacteristicProperties.WriteWithoutResponse; break;
                case "notify": matchFlag = GattCharacteristicProperties.Notify; break;
                case "indicate": matchFlag = GattCharacteristicProperties.Indicate; break;
                case "broadcast": matchFlag = GattCharacteristicProperties.Broadcast; break;
                case "extendedproperties": matchFlag = GattCharacteristicProperties.ExtendedProperties; break;
                case "writableauxiliaries": matchFlag = GattCharacteristicProperties.WritableAuxiliaries; break;
            }

            if (!matchFlag.HasValue) return new List<(string, string, GattCharacteristicProperties)>();

            var result = new List<(string, string, GattCharacteristicProperties)>();
            foreach (var item in snapshot)
            {
                if ((item.props & matchFlag.Value) != 0)
                    result.Add(item);
            }
            return result;
        }

        // ==================== Notify / Indicate ====================

        public bool EnableNotify(string charUuid, bool useIndicate)
        {
            if (string.IsNullOrEmpty(charUuid)) return false;
            if (!Guid.TryParse(charUuid, out Guid guid))
            {
                Log("特征值 UUID 格式错误: " + charUuid);
                return false;
            }
            var target = FindCharacteristic(guid);
            if (target == null)
            {
                Log("未找到特征值: " + charUuid);
                return false;
            }

            try
            {
                if (_notifyGatt != null)
                {
                    try { _notifyGatt.ValueChanged -= NotifyValueChanged; } catch { }
                }
                _notifyGatt = target;
                target.ValueChanged -= NotifyValueChanged;
                target.ValueChanged += NotifyValueChanged;

                var cccdType = useIndicate
                    ? GattClientCharacteristicConfigurationDescriptorValue.Indicate
                    : GattClientCharacteristicConfigurationDescriptorValue.Notify;
                string modeStr = useIndicate ? "Indicate" : "Notify";
                Log($"正在打开{modeStr} [{charUuid}]...");

                var status = WaitFor(target.WriteClientCharacteristicConfigurationDescriptorAsync(cccdType), 10000, "打开" + modeStr);
                if (status != GattCommunicationStatus.Success)
                {
                    Log($"[{charUuid}] {modeStr} 特征值不可用: {status}");
                    target.ValueChanged -= NotifyValueChanged;
                    if (ReferenceEquals(_notifyGatt, target)) _notifyGatt = null;
                    return false;
                }

                Log($"[{charUuid}] {modeStr} 已启用，开始监听！！！");
                return true;
            }
            catch (Exception ex)
            {
                Log("EnableNotify 错误: " + ex.Message);
                return false;
            }
        }

        private void NotifyValueChanged(GattCharacteristic sender, GattValueChangedEventArgs args)
        {
            byte[] data = null;
            try
            {
                CryptographicBuffer.CopyToByteArray(args.CharacteristicValue, out data);
            }
            catch { }
            data = data ?? new byte[0];
            _lastNotifyData = data;
            try { _notifyCallback?.Invoke(data); } catch { }
        }

        public void SetNotifyCallback(Action<byte[]> callback)
        {
            _notifyCallback = callback;
        }

        public byte[] GetLastReceivedData()
        {
            return _lastNotifyData ?? new byte[0];
        }

        // ==================== 其它 ====================

        public byte[] GetConnectedMacBytes()
        {
            var dev = _currentDevice;
            if (dev == null) return null;
            ulong addr = dev.BluetoothAddress;
            return BitConverter.GetBytes(addr & 0xFFFFFFFFFFFF).Take(6).Reverse().ToArray();
        }

        public bool SetConnectionParameters(ushort connectionInterval, ushort slaveLatency, ushort linkTimeout)
        {
            if (_currentDevice == null)
            {
                Log("未连接设备，无法设置连接参数");
                return false;
            }
            Log($"连接参数请求: Interval={connectionInterval}({connectionInterval * 1.25}ms), Latency={slaveLatency}, Timeout={linkTimeout * 10}ms");
            Log("当前 Windows SDK 版本不支持 PreferredConnectionParameters API，请通过设备特有的 GATT 特征写入来设置连接参数");
            return false;
        }

        public void PairDevice()
        {
            var dev = _currentDevice;
            if (dev == null)
            {
                Log("未连接设备，无法发起配对");
                return;
            }
            try
            {
                var pairing = dev.DeviceInformation.Pairing;
                if (pairing.IsPaired)
                {
                    Log("设备已配对");
                    return;
                }
                Log("正在发起配对请求...");
                var result = WaitFor(pairing.PairAsync(), 120000, "配对");
                Log("配对完成: " + result.Status);
            }
            catch (Exception ex)
            {
                Log("PairDevice 异常: " + ex.Message);
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            try { StopScanBle(); } catch { }
            try { CleanupConnection(); } catch { }
            try { _advQueue?.CompleteAdding(); } catch { }
            try { _pumpTask?.Wait(500); } catch { }
            try { _advQueue?.Dispose(); } catch { }
        }
    }
}
