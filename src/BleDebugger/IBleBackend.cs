using System;
using System.Collections.Generic;
using Windows.Devices.Bluetooth.Advertisement;
using Windows.Devices.Bluetooth.GenericAttributeProfile;

namespace BlueTooth_Connection
{
    /// <summary>
    /// 命令行 BLE 后端的设备操作契约。
    /// </summary>
    public interface IBleBackend
    {
        /// <summary>发现新设备或设备改名时触发（参数：广播事件、MAC 字符串、解析后的名称）</summary>
        event Action<BluetoothLEAdvertisementReceivedEventArgs, string, string> DeviceFound;

        /// <summary>开始扫描并在 timeoutMs 后自动停止</summary>
        void ScanBleDevice(int timeoutMs = 5000);
        /// <summary>开始扫描（不自动停止）</summary>
        void StartScanBle();
        /// <summary>停止扫描</summary>
        void StopScanBle();

        /// <summary>连接指定 MAC 地址的设备并发现服务/特征</summary>
        void ConnectDevice(string macAddress);
        /// <summary>写入数据到指定特征值</summary>
        void WriteData(string serviceUuid, string charUuid, byte[] data);
        /// <summary>读取特征值数据</summary>
        byte[] ReadData(string serviceUuid, string charUuid);
        /// <summary>获取已发现特征列表（按属性过滤，空/"all" 返回全部）</summary>
        List<(string serviceUuid, string charUuid, GattCharacteristicProperties props)> GetCharacteristicsInfo(string filter = "");
        /// <summary>断开当前设备连接</summary>
        void DisconnectDevice();

        /// <summary>当前是否已连接 BLE 设备</summary>
        bool IsDeviceConnected { get; }
        /// <summary>当前连接设备的 MAC 字节（6 字节大端），未连接返回 null</summary>
        byte[] GetConnectedMacBytes();
        /// <summary>获取最后一次 Notify 收到的数据</summary>
        byte[] GetLastReceivedData();

        /// <summary>启用 Notify 或 Indicate 监听</summary>
        bool EnableNotify(string charUuid, bool useIndicate);
        /// <summary>设置 Notify 数据接收回调</summary>
        void SetNotifyCallback(Action<byte[]> callback);
        /// <summary>请求更新连接参数（Windows SDK 限制，通常返回 false）</summary>
        bool SetConnectionParameters(ushort connectionInterval, ushort slaveLatency, ushort linkTimeout);
        /// <summary>发起配对</summary>
        void PairDevice();
        /// <summary>完全重置 BLE 状态（断开、关闭 Notify、清空列表、停止扫描、清空设备）</summary>
        void ResetBleState();
    }
}
