using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Threading;
using Windows.Storage.Streams;
using BleDebugger;

namespace BlueTooth_Connection
{
    public static class CliProgram
    {
        private static readonly string Version = typeof(CliProgram).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? "unknown";

        public static int Main(string[] args)
        {
            RunLogger.Init(cli: true);
            try
            {
                RunLogger.Info($"CLI 命令：{(args?.Length > 0 ? args[0] : "(无)")}");
                int code = Run(args);
                RunLogger.Info($"CLI 退出码：{code}");
                return code;
            }
            finally
            {
                RunLogger.Shutdown();
            }
        }

        private static int Run(string[] args)
        {
            try { Console.OutputEncoding = new UTF8Encoding(false); } catch { }

            if (args == null || args.Length == 0)
            {
                PrintHelp();
                return 2;
            }

            try
            {
                switch (args[0])
                {
                    case "-h":
                    case "--help":
                    case "help":
                        PrintHelp();
                        return 0;
                    case "-v":
                    case "--version":
                    case "version":
                        Console.WriteLine("BleDebuggerCli " + Version);
                        return 0;
                    case "scan":
                        return CmdScan(Slice(args, 1));
                    case "gatt":
                    case "read":
                    case "write":
                    case "notify":
                        return CmdGatt(args[0], Slice(args, 1));
                    default:
                        RunLogger.Warn("未知命令: " + args[0]);
                        Console.Error.WriteLine("未知命令: " + args[0]);
                        PrintHelp();
                        return 2;
                }
            }
            catch (Exception ex)
            {
                RunLogger.Exception("CLI 未处理异常", ex);
                Console.Error.WriteLine("未处理异常: " + ex.Message);
                return 1;
            }
        }

        private static string[] Slice(string[] args, int start)
        {
            if (start >= args.Length) return new string[0];
            var result = new string[args.Length - start];
            Array.Copy(args, start, result, 0, result.Length);
            return result;
        }

        private static void PrintHelp()
        {
            Console.WriteLine("蓝牙调试助手 BleDebugger 命令行版 " + Version);
            Console.WriteLine();
            Console.WriteLine("用法:");
            Console.WriteLine("  BleDebuggerCli scan [--timeout 秒] [--filter MAC子串] [--raw] [--json]");
            Console.WriteLine("      扫描周围 BLE 广播，列出设备（MAC / 名称 / RSSI / 是否可连接）");
            Console.WriteLine();
            Console.WriteLine("  BleDebuggerCli --version | -h");
            Console.WriteLine("  BleDebuggerCli gatt MAC");
            Console.WriteLine("  BleDebuggerCli read MAC SERVICE CHAR");
            Console.WriteLine("  BleDebuggerCli write MAC SERVICE CHAR HEX [SERVICE CHAR HEX ...]");
            Console.WriteLine("  BleDebuggerCli notify MAC CHAR SECONDS [SERVICE CHAR HEX ...]");
            Console.WriteLine();
            Console.WriteLine("示例:");
            Console.WriteLine("  BleDebuggerCli scan --timeout 5");
        }

        private static int ArgError(string message)
        {
            RunLogger.Warn("参数错误: " + message);
            Console.Error.WriteLine("参数错误: " + message);
            return 2;
        }

        // ==================== scan ====================

        private sealed class ScanDevice
        {
            public string Mac;
            public string Name;
            public int Rssi;
            public bool Connectable;
            public int AdvType;
            public List<string> ServiceUuids = new List<string>();
            public List<string> ManufacturerData = new List<string>();
            public string RawData = "";
        }

        private static readonly JsonSerializerOptions JsonOpts = new JsonSerializerOptions
        {
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            WriteIndented = false
        };

        private static ScanDevice ReadAdvertisement(Windows.Devices.Bluetooth.Advertisement.BluetoothLEAdvertisementReceivedEventArgs e, string mac, string name)
        {
            var info = new ScanDevice
            {
                Mac = mac,
                Name = name,
                Rssi = e.RawSignalStrengthInDBm,
                Connectable = e.AdvertisementType is
                    Windows.Devices.Bluetooth.Advertisement.BluetoothLEAdvertisementType.ConnectableUndirected or
                    Windows.Devices.Bluetooth.Advertisement.BluetoothLEAdvertisementType.ConnectableDirected,
                AdvType = (int)e.AdvertisementType
            };
            foreach (var uuid in e.Advertisement.ServiceUuids)
                info.ServiceUuids.Add(uuid.ToString());
            foreach (var entry in e.Advertisement.ManufacturerData)
            {
                using var reader = DataReader.FromBuffer(entry.Data);
                var bytes = new byte[entry.Data.Length];
                reader.ReadBytes(bytes);
                info.ManufacturerData.Add($"{entry.CompanyId:X4}:{Convert.ToHexString(bytes)}");
            }
            var sections = new List<string>();
            foreach (var section in e.Advertisement.DataSections)
            {
                using var reader = DataReader.FromBuffer(section.Data);
                var bytes = new byte[section.Data.Length];
                reader.ReadBytes(bytes);
                sections.Add($"{section.DataType:X2}:{Convert.ToHexString(bytes)}");
            }
            info.RawData = string.Join(" ", sections);
            return info;
        }

        private static string FormatScanLine(ScanDevice d, bool raw)
        {
            string name = (string.IsNullOrEmpty(d.Name) || d.Name == d.Mac) ? "(无名)" : d.Name;
            string line = string.Format(CultureInfo.InvariantCulture, "{0}  {1,4} dBm  可连接={2}  {3}",
                d.Mac, d.Rssi, d.Connectable ? "是" : "否", name);
            if (d.ServiceUuids.Count > 0)
                line += "  uuid=" + string.Join(",", d.ServiceUuids);
            if (d.ManufacturerData.Count > 0)
                line += "  mfg=" + string.Join(",", d.ManufacturerData);
            if (raw && !string.IsNullOrEmpty(d.RawData))
                line += "  raw=" + d.RawData;
            return line;
        }

        private static string FormatScanJson(ScanDevice d, bool raw)
        {
            var dict = new Dictionary<string, object>
            {
                ["mac"] = d.Mac,
                ["name"] = d.Name,
                ["rssi"] = d.Rssi,
                ["connectable"] = d.Connectable,
                ["advertisement_type"] = d.AdvType,
                ["service_uuids"] = d.ServiceUuids,
                ["manufacturer_data"] = d.ManufacturerData,
            };
            if (raw) dict["raw_data"] = d.RawData;
            return JsonSerializer.Serialize(dict, JsonOpts);
        }

        private static int CmdScan(string[] args)
        {
            double timeoutSec = 5.0;
            string filter = null;
            bool json = false, raw = false;

            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                switch (a)
                {
                    case "-t":
                    case "--timeout":
                        if (i + 1 >= args.Length || !double.TryParse(args[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out timeoutSec) || !double.IsFinite(timeoutSec) || timeoutSec <= 0 || timeoutSec > 3600)
                            return ArgError("--timeout 需要一个正数（秒），例如 --timeout 5");
                        i++;
                        break;
                    case "-f":
                    case "--filter":
                        if (i + 1 >= args.Length) return ArgError("--filter 需要参数");
                        filter = args[++i];
                        break;
                    case "--json":
                        json = true;
                        break;
                    case "--raw":
                        raw = true;
                        break;
                    case "-h":
                    case "--help":
                        PrintHelp();
                        return 0;
                    default:
                        return ArgError("未知参数: " + a);
                }
            }

            string filterNorm = filter == null ? null : filter.ToUpperInvariant().Replace(":", "").Replace("-", "").Replace(" ", "");
            var seenOrder = new List<string>();
            var seen = new Dictionary<string, ScanDevice>();
            var printLock = new object();

            using (var backend = CreateBackend())
            {
                backend.ReportEveryAdvertisement = raw;
                backend.DeviceFound += (e, mac, name) =>
                {
                    var info = ReadAdvertisement(e, mac, name);
                    if (string.IsNullOrEmpty(info.Mac)) return;
                    if (filterNorm != null && !info.Mac.Replace(":", "").Contains(filterNorm)) return;

                    lock (printLock)
                    {
                        if (seen.ContainsKey(info.Mac))
                        {
                            // 后端只在新设备/改名时回调：重复出现说明名称更新了，有真实名称时再输出一行
                            var prev = seen[info.Mac];
                            seen[info.Mac] = info;
                            if (!raw && (string.IsNullOrEmpty(info.Name) || info.Name == info.Mac || info.Name == prev.Name))
                                return;
                        }
                        else
                        {
                            seen[info.Mac] = info;
                            seenOrder.Add(info.Mac);
                        }
                    }

                    Console.WriteLine(json ? FormatScanJson(info, raw) : FormatScanLine(info, raw));
                };

                backend.StartScanBle();
                Thread.Sleep((int)(timeoutSec * 1000));
                backend.StopScanBle();
                Thread.Sleep(200);   // 等广播队列处理完
            }

            Console.Error.WriteLine(string.Format(CultureInfo.InvariantCulture, "[scan] 共发现 {0} 个设备（{1:0.#} 秒）", seenOrder.Count, timeoutSec));
            RunLogger.Info($"扫描完成，发现 {seenOrder.Count} 个设备");
            return 0;
        }

        private static CliBleBackend CreateBackend() =>
            new CliBleBackend(message =>
            {
                RunLogger.Info(message);
                Console.Error.WriteLine("[ble] " + message);
            });

        private static int CmdGatt(string command, string[] args)
        {
            if (args.Length == 1 && (args[0] == "--help" || args[0] == "-h"))
            {
                PrintHelp();
                return 0;
            }

            int writeStart = command == "notify" ? 3 : 1;
            if (args.Length == 0 || !System.Text.RegularExpressions.Regex.IsMatch(
                args[0], @"\A(?:[0-9a-fA-F]{12}|(?:[0-9a-fA-F]{2}[:-]){5}[0-9a-fA-F]{2})\z"))
                return ArgError("请指定有效的 MAC 地址");

            int seconds = 0;
            if (command == "gatt" && args.Length != 1
                || command == "read" && (args.Length != 3 || !Guid.TryParse(args[1], out _) || !Guid.TryParse(args[2], out _))
                || command == "write" && args.Length < 4
                || command == "notify" && (args.Length < 3 || !Guid.TryParse(args[1], out _)
                    || !int.TryParse(args[2], out seconds) || seconds < 1 || seconds > 3600))
                return ArgError("参数格式错误，请查看 --help");

            var writes = new List<(string Service, string Characteristic, byte[] Data)>();
            if (command == "write" || command == "notify")
            {
                if ((args.Length - writeStart) % 3 != 0)
                    return ArgError("每次写入需要 SERVICE CHAR HEX");
                for (int i = writeStart; i < args.Length; i += 3)
                {
                    if (!Guid.TryParse(args[i], out _) || !Guid.TryParse(args[i + 1], out _))
                        return ArgError("无效的服务或特征 UUID");
                    try
                    {
                        byte[] data = Convert.FromHexString(args[i + 2].Replace(" ", "").Replace("-", ""));
                        if (data.Length == 0) return ArgError("写入数据不能为空");
                        writes.Add((args[i], args[i + 1], data));
                    }
                    catch (FormatException)
                    {
                        return ArgError("写入数据必须为完整的十六进制字节");
                    }
                }
            }

            using var backend = CreateBackend();
            backend.ConnectDevice(args[0]);
            var characteristics = backend.GetCharacteristicsInfo();
            bool connected = backend.IsDeviceConnected || characteristics.Count > 0;
            RunLogger.RecordConnectionResult(args[0], connected, connected
                ? $"发现 {characteristics.Count} 个 GATT 特征"
                : "连接或 GATT 服务发现失败，详见会话日志");
            if (!connected) return 1;
            RunLogger.BeginConnection(null, args[0]);
            if (command == "gatt")
                foreach (var item in characteristics)
                    Console.WriteLine(JsonSerializer.Serialize(new { service = item.serviceUuid, characteristic = item.charUuid, properties = item.props.ToString() }, JsonOpts));

            if (command == "read")
            {
                var service = Guid.Parse(args[1]);
                var characteristic = Guid.Parse(args[2]);
                if (characteristics.FindAll(item => Guid.Parse(item.charUuid) == characteristic
                    && Guid.Parse(item.serviceUuid) == service).Count != 1
                    || characteristics.FindAll(item => Guid.Parse(item.charUuid) == characteristic).Count != 1)
                {
                    Console.Error.WriteLine("读取特征不存在或 UUID 不唯一");
                    RunLogger.Warn("读取特征不存在或 UUID 不唯一");
                    return 1;
                }
                var data = backend.ReadData(args[1], args[2]);
                if (data == null) return 1;
                Console.WriteLine(Convert.ToHexString(data));
            }

            if (command == "notify")
            {
                backend.SetNotifyCallback(data =>
                {
                    string hex = Convert.ToHexString(data);
                    RunLogger.Info("Notify RX: " + hex);
                    Console.WriteLine(hex);
                });
                if (!backend.EnableNotify(args[1], false)) return 1;
            }
            foreach (var write in writes)
                if (!backend.TryWriteData(write.Service, write.Characteristic, write.Data)) return 1;
            if (command == "notify") Thread.Sleep(TimeSpan.FromSeconds(seconds));
            return 0;
        }
    }
}
