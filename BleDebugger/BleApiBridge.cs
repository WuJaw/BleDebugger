using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using MoonSharp.Interpreter;
using Windows.Devices.Bluetooth.Advertisement;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Storage.Streams;

namespace BlueTooth_Connection
{
    /// <summary>
    /// BLE API 桥接类 - 将 BLE 功能暴露给 Lua 脚本
    /// </summary>
    [MoonSharp.Interpreter.MoonSharpModule]
    public class BleApiBridge
    {
        private readonly ConnectionFrm _mainForm;
        private Script _script;  // Lua 脚本实例
        private Action<string> _logCallback;  // 日志回调
        private Action<Table> _deviceFoundCallback;  // 设备发现回调

        // ble.wait() 支持：使用 ManualResetEventSlim 实现可取消的等待
        private readonly ManualResetEventSlim _notifyEvent = new ManualResetEventSlim(false);
        private byte[] _lastNotifyData;  // 最新收到的 Notify 数据
        private WaitHandle _cancelWaitHandle;  // 外部取消事件（由 LuaEngine 注入）

        public BleApiBridge(ConnectionFrm mainForm)
        {
            _mainForm = mainForm;
        }

        /// <summary>
        /// 设置日志回调（由 LuaEngine 设置）
        /// </summary>
        public void SetLogCallback(Action<string> callback)
        {
            _logCallback = callback;
        }

        /// <summary>
        /// 设置取消等待句柄（由 LuaEngine 注入，用于 ble.wait() 可取消等待）
        /// </summary>
        public void SetCancelWaitHandle(WaitHandle handle)
        {
            _cancelWaitHandle = handle;
        }

        /// <summary>
        /// 设置设备发现回调（由 LuaEngine 设置）
        /// </summary>
        public void SetDeviceFoundCallback(Action<Table> callback)
        {
            _deviceFoundCallback = callback;
        }

        /// <summary>
        /// 清空设备发现回调（停止脚本时调用）
        /// </summary>
        public void ClearDeviceFoundCallback()
        {
            _deviceFoundCallback = null;
        }

        /// <summary>
        /// 通知设备被发现（由 ConnectionFrm 调用）
        /// </summary>
        public void NotifyDeviceFound(BluetoothLEAdvertisementReceivedEventArgs eventArgs, string mac, string name)
        {
            if (_deviceFoundCallback == null) return;

            var deviceInfo = new Table(_script);
            deviceInfo["mac"] = mac;
            deviceInfo["name"] = name;
            deviceInfo["rssi"] = eventArgs.RawSignalStrengthInDBm;
            deviceInfo["connectable"] = (eventArgs.AdvertisementType == Windows.Devices.Bluetooth.Advertisement.BluetoothLEAdvertisementType.ConnectableUndirected
                                      || eventArgs.AdvertisementType == Windows.Devices.Bluetooth.Advertisement.BluetoothLEAdvertisementType.ConnectableDirected);
            deviceInfo["advertisement_type"] = (int)eventArgs.AdvertisementType;
            deviceInfo["channel"] = 37;  // Windows BLE API 不暴露通道号，默认设为 37

            // 服务 UUID 列表
            var serviceUuids = new Table(_script);
            int idx = 1;
            foreach (var uuid in eventArgs.Advertisement.ServiceUuids)
            {
                serviceUuids[idx++] = uuid.ToString();
            }
            deviceInfo["service_uuids"] = serviceUuids;

            // 制造商数据
            if (eventArgs.Advertisement.ManufacturerData.Count > 0)
            {
                var mfgData = new Table(_script);
                int mIdx = 1;
                foreach (var mfg in eventArgs.Advertisement.ManufacturerData)
                {
                    byte[] mfgBytes = null;
                    if (mfg.Data != null)
                    {
                        using (var reader = DataReader.FromBuffer(mfg.Data))
                        {
                            mfgBytes = new byte[mfg.Data.Length];
                            reader.ReadBytes(mfgBytes);
                        }
                    }
                    mfgData[mIdx++] = mfg.CompanyId.ToString("X4") + ":" + BitConverter.ToString(mfgBytes ?? new byte[0]).Replace("-", "");
                }
                deviceInfo["manufacturer_data"] = mfgData;
            }
            else
            {
                deviceInfo["manufacturer_data"] = new Table(_script);
            }

            // 服务数据（暂无服务数据解析需求，保留空 table 以维持结构稳定）
            var serviceData = new Table(_script);
            deviceInfo["service_data"] = serviceData;

            // 重建原始广播数据 (BLE 广播包格式)
            var rawDataList = new List<byte>();
            
            // 添加 MAC 地址 (6字节)
            try
            {
                byte[] macBytes = BitConverter.GetBytes(eventArgs.BluetoothAddress & 0xFFFFFFFFFFFF);
                Array.Reverse(macBytes);  // 小端转大端
                rawDataList.AddRange(macBytes);
            }
            catch { }
            
            // 添加 RSSI (1字节，带符号)
            rawDataList.Add((byte)(eventArgs.RawSignalStrengthInDBm & 0xFF));
            
            // 添加广播类型 (1字节)
            rawDataList.Add((byte)eventArgs.AdvertisementType);
            
            // 添加本地名称（LocalName 在无名称广播包中为 null，必须防空引用）
            string localName = eventArgs.Advertisement.LocalName ?? string.Empty;
            if (!string.IsNullOrEmpty(localName))
            {
                byte[] nameBytes = System.Text.Encoding.UTF8.GetBytes(localName);
                rawDataList.Add((byte)0x09);  // 数据类型: 简化的本地名称
                rawDataList.Add((byte)nameBytes.Length);
                rawDataList.AddRange(nameBytes);
            }
            
            // 添加服务 UUID
            foreach (var uuid in eventArgs.Advertisement.ServiceUuids)
            {
                byte[] uuidBytes = uuid.ToByteArray();
                rawDataList.Add((byte)0x02);  // 16位服务 UUID
                rawDataList.Add((byte)(uuidBytes.Length + 1));
                rawDataList.AddRange(uuidBytes);
            }
            
            // 添加制造商数据
            foreach (var mfg in eventArgs.Advertisement.ManufacturerData)
            {
                byte[] mfgBytes = null;
                if (mfg.Data != null)
                {
                    using (var reader = DataReader.FromBuffer(mfg.Data))
                    {
                        mfgBytes = new byte[mfg.Data.Length];
                        reader.ReadBytes(mfgBytes);
                    }
                }
                if (mfgBytes != null && mfgBytes.Length > 0)
                {
                    rawDataList.Add((byte)(mfgBytes.Length + 3));  // +3 for company id (2) + length byte
                    rawDataList.Add(0xFF);  // 数据类型: 制造商特定数据
                    rawDataList.AddRange(BitConverter.GetBytes(mfg.CompanyId).Take(2));
                    rawDataList.AddRange(mfgBytes);
                }
            }
            
            // 生成十六进制字符串
            string rawHex = BitConverter.ToString(rawDataList.ToArray()).Replace("-", " ");
            deviceInfo["raw_data"] = rawHex;
            
            // 生成字节数组
            var rawBytesTable = new Table(_script);
            int i = 1;
            foreach (byte b in rawDataList)
            {
                rawBytesTable[i++] = b;
            }
            deviceInfo["raw_bytes"] = rawBytesTable;

            // 直接触发回调 - 由 LuaEngine 在其专用线程上处理
            _deviceFoundCallback?.Invoke(deviceInfo);
        }

        /// <summary>
        /// 设置 Lua 脚本实例（由 ConnectionFrm 调用）
        /// </summary>
        public void SetScript(Script script)
        {
            _script = script;
        }

        /// <summary>
        /// 重置 Lua 脚本实例（用于 ResetAll 时更新 Script 引用）
        /// 同时清除所有回调，模拟"重建 BLE 状态"效果
        /// </summary>
        public void ResetScript(Script newScript)
        {
            _script = newScript;
            // 清除所有回调，防止旧回调继续触发
            ClearDeviceFoundCallback();
            ClearNotifyCallback();
        }

        /// <summary>
        /// 完全重置 BLE 状态（模拟"断开连接 + 关闭 Notify"效果）
        /// 用于 Lua 脚本停止时重置所有 BLE 状态
        /// </summary>
        public void ResetAll()
        {
            _mainForm.BeginInvoke(new Action(() => _mainForm.ResetBleState()));
        }

        /// <summary>
        /// 扫描 BLE 设备（使用主窗口的扫描功能）
        /// </summary>
        /// <param name="timeoutMs">扫描超时（毫秒），实际扫描由主窗口控制</param>
        /// <returns>返回 0，设备列表在主窗口显示</returns>
        public int Scan(int timeoutMs = 5000)
        {
            // 触发主窗口扫描（fire-and-forget，不阻塞 Lua 线程）
            _mainForm.BeginInvoke(new Action(() =>
            {
                _mainForm.ScanBleDevice(timeoutMs);
            }));

            return 0;
        }

        /// <summary>
        /// 启动扫描（fire-and-forget，不阻塞 Lua 线程）
        /// </summary>
        public void StartScan()
        {
            _mainForm.BeginInvoke(new Action(() =>
            {
                _mainForm.StartScanBle();
            }));
        }

        /// <summary>
        /// 停止扫描（fire-and-forget，不阻塞 Lua 线程）
        /// </summary>
        /// 
        public void StopScan()
        {
            _mainForm.BeginInvoke(new Action(() =>
            {
                _mainForm.StopScanBle();
            }));
        }

        /// <summary>
        /// </summary>
        public void Connect(string macAddress)
        {
            Log($"连接设备: {macAddress}");
            _mainForm.ConnectDevice(macAddress);
        }

        /// <summary>
        /// 写入数据到特征值
        /// </summary>
        /// <param name="serviceUuid">服务 UUID</param>
        /// <param name="charUuid">特征值 UUID</param>
        /// <param name="data">字节数组（Lua table）</param>
        public void Write(string serviceUuid, string charUuid, object data)
        {
            var bytes = ConvertToBytes(data);
            Log($"Write {serviceUuid}/{charUuid}: {BitConverter.ToString(bytes)}");
            _mainForm.WriteData(serviceUuid, charUuid, bytes);
        }

        /// <summary>
        /// 读取特征值数据
        /// </summary>
        /// <param name="serviceUuid">服务 UUID</param>
        /// <param name="charUuid">特征值 UUID</param>
        /// <returns>读取到的字节数组</returns>
        public object Read(string serviceUuid, string charUuid)
        {
            Log($"Read {serviceUuid}/{charUuid}");
            var data = _mainForm.ReadData(serviceUuid, charUuid);
            return ConvertToLuaTable(data);
        }

        /// <summary>
        /// 获取所有已发现 characteristic，按属性过滤并自动打印到日志
        /// </summary>
        /// <param name="filter">属性过滤: "read"/"write"/"writeWithoutResponse"/"notify"/"indicate"/"all"/""（不区分大小写）</param>
        /// <returns>Lua table，包含 count, charUuids, serviceUuids, properties 四个字段</returns>
        public Table GetCharacteristics(string filter = "")
        {
            var chars = _mainForm.GetCharacteristicsInfo(filter);
            var result = new Table(_script);
            result["count"] = chars.Count;

            var charUuids = new Table(_script);
            var serviceUuids = new Table(_script);
            var properties = new Table(_script);

            for (int i = 0; i < chars.Count; i++)
            {
                charUuids[i + 1] = chars[i].charUuid;
                serviceUuids[i + 1] = chars[i].serviceUuid;
                properties[i + 1] = PropsToString(chars[i].props);
            }

            result["charUuids"] = charUuids;
            result["serviceUuids"] = serviceUuids;
            result["properties"] = properties;

            return result;
        }

        /// <summary>
        /// 将 GattCharacteristicProperties 转为可读字符串（复制自 ConnectionFrm）
        /// </summary>
        private static string PropsToString(GattCharacteristicProperties props)
        {
            var flags = new List<string>();
            if ((props & GattCharacteristicProperties.Read) != 0)                       flags.Add("Read");
            if ((props & GattCharacteristicProperties.Write) != 0)                      flags.Add("Write");
            if ((props & GattCharacteristicProperties.WriteWithoutResponse) != 0)       flags.Add("WriteWithoutResponse");
            if ((props & GattCharacteristicProperties.Notify) != 0)                     flags.Add("Notify");
            if ((props & GattCharacteristicProperties.Indicate) != 0)                   flags.Add("Indicate");
            if ((props & GattCharacteristicProperties.Broadcast) != 0)                  flags.Add("Broadcast");
            if ((props & GattCharacteristicProperties.ExtendedProperties) != 0)         flags.Add("ExtendedProperties");
            if ((props & GattCharacteristicProperties.WritableAuxiliaries) != 0)        flags.Add("WritableAuxiliaries");
            return string.Join("|", flags);
        }

        /// <summary>
        /// 断开连接
        /// </summary>
        public void Disconnect()
        {
            _mainForm.BeginInvoke(new Action(() => _mainForm.DisconnectDevice()));
        }

        /// <summary>
        /// 判断当前是否已连接 BLE 设备
        /// </summary>
        /// <returns>true = 已连接，false = 未连接</returns>
        public bool IsConnected()
        {
            return _mainForm.IsDeviceConnected;
        }

        /// <summary>
        /// 获取当前连接设备的 MAC 地址
        /// 返回 table：{ bytes={0xD5,0xAA,...}, str="D5:AA:44:00:00:12" }
        /// 未连接时 bytes 为空 table，str 为 ""
        /// </summary>
        public Table GetMAC()
        {
            var result = new Table(_script);
            var bytesTable = new Table(_script);
            string macStr = "";

            byte[] mac = _mainForm.GetConnectedMacBytes();
            if (mac != null)
            {
                for (int i = 0; i < mac.Length; i++)
                    bytesTable[i + 1] = mac[i];
                macStr = BitConverter.ToString(mac).Replace("-", ":");
            }


            result["bytes"] = bytesTable;
            result["str"] = macStr;

            // 认证明码：前缀 "ocamar@" + MAC 字节[2..5] 的16进制字符串（大写，无冒号）
            // 例: D5:AA:44:00:00:12 → "ocamar@44000012" → 15字节 ASCII
            if (mac != null)
            {
                string hex = BitConverter.ToString(mac).Replace("-", "").Substring(4).ToUpper();
                string ocKey = "ocamar@" + hex;  // "ocamar@44000012"
                var ocBytes = System.Text.Encoding.ASCII.GetBytes(ocKey);
                var ocTable = new Table(_script);
                for (int i = 0; i < ocBytes.Length; i++)
                    ocTable[i + 1] = ocBytes[i];
                result["authentication"] = ocTable;
            }
            else
            {
                result["authentication"] = new Table(_script);
            }

            return result;
        }

        /// <summary>
        /// 获取最后一个接收到的数据
        /// </summary>
        public object GetLastData()
        {
            var data = _mainForm.GetLastReceivedData();
            return ConvertToLuaTable(data);
        }

        /// <summary>
        /// 等待通知数据（带超时）
        /// </summary>
        public object WaitForNotify(int timeoutMs = 5000)
        {
            // 每次等待前重置事件，确保只等待下一次通知
            _notifyEvent.Reset();
            _lastNotifyData = null;

            try
            {
                bool wasSignaled;
                if (_cancelWaitHandle != null)
                {
                    // 同时监听 BLE 通知事件和取消事件
                    var handles = new[] { _notifyEvent.WaitHandle, _cancelWaitHandle };
                    int idx = WaitHandle.WaitAny(handles, timeoutMs);
                    wasSignaled = (idx == 0);  // 0 = _notifyEvent 被信号
                }
                else
                {
                    wasSignaled = _notifyEvent.WaitHandle.WaitOne(timeoutMs);
                }

                if (wasSignaled && _lastNotifyData != null)
                {
                    return ConvertToLuaTable(_lastNotifyData);
                }
            }
            catch (ObjectDisposedException)
            {
                // 事件已被释放，返回空
            }
            return ConvertToLuaTable(new byte[0]);  // 超时或取消
        }

        // ==================== 新增：Notify/Indicate / 连接参数 / 配对 ====================

        private Action<Table> _notifyCallback;  // Lua Notify 回调（在 LuaEngine 中注册）

        // 当前选中的 Write Service/Characteristic（供 TCP 桥接使用）
        public string WriteService { get; set; }
        public string WriteCharacteristic { get; set; }

        /// <summary>
        /// 启用 Notify 或 Indicate 监听
        /// </summary>
        /// <param name="charUuid">特征值 UUID</param>
        /// <param name="useIndicate">true=Indicate, false=Notify</param>
        public bool EnableNotify(string charUuid, bool useIndicate)
        {
            Log($"EnableNotify: {charUuid} (Indicate={useIndicate})");
            return _mainForm.EnableNotify(charUuid, useIndicate);
        }

        public bool EnableIndicate(string charUuid)
        {
            Log($"EnableIndicate: {charUuid}");
            return _mainForm.EnableNotify(charUuid, true);
        }

        /// <summary>
        /// 设置 Notify 数据回调（由 LuaEngine 调用）
        /// </summary>
        public void SetNotifyCallback(Action<Table> callback)
        {
            _notifyCallback = callback;
            // 设置 C# 原始字节数组回调，收到数据时：
            // 1. 触发 Lua 回调
            // 2. 存储数据（供 ble.wait() 使用）
            // 3. 发出信号（唤醒等待中的 ble.wait()）
            _mainForm.SetNotifyCallback((byte[] data) =>
            {
                // 存储最新数据
                _lastNotifyData = data;
                // 发出信号，唤醒等待中的 ble.wait()
                _notifyEvent.Set();
                // 触发 Lua 回调
                if (_notifyCallback != null)
                {
                    var table = ConvertToLuaTable(data);
                    _notifyCallback(table);
                }
            });
        }

        /// <summary>
        /// 清空 Notify 回调
        /// </summary>
        public void ClearNotifyCallback()
        {
            _notifyCallback = null;
        }

        /// <summary>
        /// 设置 BLE 连接参数（连接间隔、从机延迟、链路超时）
        /// </summary>
        /// <param name="connectionInterval">连接间隔 (1.25ms单位), 范围 6~3200</param>
        /// <param name="slaveLatency">从机延迟, 范围 0~499</param>
        /// <param name="linkTimeout">超时 (10ms单位), 范围 10~32000</param>
        public bool SetConnectionParameters(ushort connectionInterval, ushort slaveLatency, ushort linkTimeout)
        {
            Log($"SetConnectionParams: interval={connectionInterval}, latency={slaveLatency}, timeout={linkTimeout}");
            return _mainForm.SetConnectionParameters(connectionInterval, slaveLatency, linkTimeout);
        }

        /// <summary>
        /// 发起蓝牙配对请求（显示系统配对对话框）
        /// </summary>
        public void PairDevice()
        {
            Log("PairDevice called");
            _mainForm.PairDevice();
        }

        // ==================== end 新增 ====================

        /// <summary>
        /// 延时（毫秒）- 供 Lua 直接调用
        /// </summary>
        public void Delay(int milliseconds)
        {
            System.Threading.Thread.Sleep(milliseconds);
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
        private Table ConvertToLuaTable(byte[] data)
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
        /// 输出日志 - 供 Lua print 函数回调
        /// </summary>
        public void Log(string message)
        {
            _logCallback?.Invoke(message);
        }

        /// <summary>
        /// AES128-CBC-PKCS7 加密
        /// </summary>
        /// <param name="data">要加密的字节数组</param>
        /// <returns>加密后的字节数组</returns>
        public byte[] AesEncrypt(byte[] data)
        {
            byte[] key = { 0x60, 0x15, 0x18, 0x62, 0x3A, 0x90, 0xD9, 0xCB, 0xC7, 0xB6, 0x7C, 0xC1, 0xCF, 0xB7, 0xF2, 0x2A };
            byte[] iv = { 0x42, 0x1A, 0xDF, 0x93, 0x0C, 0xCF, 0x8A, 0x0F, 0xA3, 0x28, 0x54, 0x96, 0x2C, 0xDF, 0xBB, 0xE7 };
            using (Aes aesAlg = Aes.Create())
            {
                aesAlg.Key = key;
                aesAlg.IV = iv;
                aesAlg.Mode = CipherMode.CBC;
                aesAlg.Padding = PaddingMode.PKCS7;
                ICryptoTransform encryptor = aesAlg.CreateEncryptor(aesAlg.Key, aesAlg.IV);
                using (MemoryStream msEncrypt = new MemoryStream())
                {
                    using (CryptoStream csEncrypt = new CryptoStream(msEncrypt, encryptor, CryptoStreamMode.Write))
                    {
                        csEncrypt.Write(data, 0, data.Length);
                        csEncrypt.FlushFinalBlock();
                    }
                    return msEncrypt.ToArray();
                }
            }
        }

        /// <summary>
        /// AES128-CBC-PKCS7 解密
        /// </summary>
        /// <param name="encryptedData">要解密的字节数组</param>
        /// <returns>解密后的字节数组</returns>
        public byte[] AesDecrypt(byte[] encryptedData)
        {
            byte[] key = { 0x60, 0x15, 0x18, 0x62, 0x3A, 0x90, 0xD9, 0xCB, 0xC7, 0xB6, 0x7C, 0xC1, 0xCF, 0xB7, 0xF2, 0x2A };
            byte[] iv = { 0x42, 0x1A, 0xDF, 0x93, 0x0C, 0xCF, 0x8A, 0x0F, 0xA3, 0x28, 0x54, 0x96, 0x2C, 0xDF, 0xBB, 0xE7 };
            using (Aes aesAlg = Aes.Create())
            {
                aesAlg.Key = key;
                aesAlg.IV = iv;
                aesAlg.Mode = CipherMode.CBC;
                aesAlg.Padding = PaddingMode.PKCS7;
                ICryptoTransform decryptor = aesAlg.CreateDecryptor(aesAlg.Key, aesAlg.IV);
                using (MemoryStream msDecrypt = new MemoryStream(encryptedData))
                using (CryptoStream csDecrypt = new CryptoStream(msDecrypt, decryptor, CryptoStreamMode.Read))
                using (MemoryStream msResult = new MemoryStream())
                {
                    csDecrypt.CopyTo(msResult);
                    return msResult.ToArray();
                }
            }
        }

        /// <summary>
        /// CRC16/MODBUS 计算（与 C 代码逻辑一致）
        /// </summary>
        /// <param name="data">输入字节数组</param>
        /// <returns>CRC16 结果（16位无符号）</returns>
        public ushort Crc16(byte[] data)
        {
            ushort crc_reg = 0;
            for (int i = 0; i < data.Length; i++)
            {
                ushort current = data[i];
                for (int j = 0; j < 8; j++)
                {
                    if ((crc_reg ^ current) != 0)
                        crc_reg = (ushort)((crc_reg >> 1) ^ 0x8408);
                    else
                        crc_reg >>= 1;
                    current >>= 1;
                }
            }
            return crc_reg;
        }
    }
}
