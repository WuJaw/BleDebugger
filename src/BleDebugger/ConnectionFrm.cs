
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Drawing;
using System.Windows.Forms;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.Advertisement;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Foundation;
using Windows.Security.Cryptography;
using System.Security.Cryptography;
using System.IO;
using System.Text.RegularExpressions;
using Windows.Storage.Streams;
using BleDebugger;
namespace BlueTooth_Connection
{
    public partial class ConnectionFrm : Form
    {

        private bool _connectInProgress;  // 防止 Connect_Device 并发重复调用
        // =====================================

        public ConnectionFrm()
        {
            // 捕获 UI 线程的 SynchronizationContext，供后台回调安全更新 UI
            _uiContext = SynchronizationContext.Current;
            InitializeComponent();
            InitCharHintLabels();
            InitCodeComboBox();  // 初始化编码下拉框

            // 日志批量刷新（降低 Win11 下 TextBox 频繁重绘导致的卡顿）
            _logFlushTimer = new System.Windows.Forms.Timer();
            _logFlushTimer.Interval = 120;
            _logFlushTimer.Tick += LogFlushTimer_Tick;
            _logFlushTimer.Start();

            // 设备列表低频刷新（1s）：配合 RSSI 死区，避免扫描时下拉框因信号抖动而刷屏
            _listRefreshTimer = new System.Windows.Forms.Timer();
            _listRefreshTimer.Interval = 1000;
            _listRefreshTimer.Tick += DeviceListRefreshTimer_Tick;
            _listRefreshTimer.Start();

            // Win11 双缓冲，减少重绘闪烁/卡顿
            this.DoubleBuffered = true;
            SetDoubleBuffered(Log_textBox);
            SetDoubleBuffered(ComboBox_Mac);

            // 标题栏版本统一从程序集读取（覆盖 Designer 里写死的旧版本号）
            this.Text = $"蓝牙调试助手 V{Program.AppVersion}";

            // 开机即在日志窗首行显示版本信息（便于截图反馈问题时确认版本）
            AppendLog($"===== 蓝牙调试助手 V{Program.AppVersion} | 启动 {DateTime.Now:yyyy-MM-dd HH:mm:ss} =====");
            AppendLog("版本记录\r\n"
                + "v1.0.2  改善 CLI GATT 连接重试，成功和失败分别记录。发布包使用本机 .NET 8。\r\n"
                + "v1.0.1  新增检查更新。原生 CLI 支持扫描、GATT 发现、读写和通知。统一使用 RunLogger。\r\n"
                + "v1.0.0  新增独立会话与设备连接日志，标题栏显示版本。", addTimestamp: false);
        }

        private async void BtnUpdate_Click(object sender, EventArgs e)
        {
            btnUpdate.Enabled = false;
            btnUpdate.Text = "检查中…";
            string staged = null;
            try
            {
                var release = await AppUpdate.CheckAsync();
                if (IsDisposed || Disposing) return;
                if (!Version.TryParse(Program.AppVersion, out var current))
                    throw new InvalidOperationException("无法读取当前版本。");
                if (release.Version <= current)
                {
                    MessageBox.Show(this, $"当前 v{current}，最新公开版本 v{release.Version}。没有可用更新。", "检查更新");
                    return;
                }

                if (release.PageOnly || release.Digest == null || release.Size <= 0)
                {
                    var open = MessageBox.Show(this,
                        $"发现 v{release.Version}，暂时无法取得附件校验信息。是否打开 GitHub 发布页？",
                        "检查更新", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
                    if (open == DialogResult.Yes)
                        Process.Start(new ProcessStartInfo(AppUpdate.ReleasePage) { UseShellExecute = true });
                    return;
                }

                var answer = MessageBox.Show(this,
                    $"发现 v{release.Version}（当前 v{current}）。下载并重启后，当前蓝牙连接会断开。\r\n\r\n{release.Notes}",
                    "检查更新", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
                if (answer != DialogResult.Yes) return;

                btnUpdate.Text = "下载中…";
                AppendLog($"正在下载 BleDebugger v{release.Version}…");
                staged = await AppUpdate.DownloadAsync(release);
                if (IsDisposed || Disposing) return;
                AppUpdate.RestartWith(staged);
                staged = null;
                Close();
            }
            catch (Exception ex)
            {
                if (IsDisposed || Disposing) return;
                AppendLog($"更新失败：{ex.Message}", level: "W");
                MessageBox.Show(this, ex.Message, "检查更新", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                AppUpdate.TryDelete(staged);
                if (!IsDisposed && !Disposing)
                {
                    btnUpdate.Text = "更新";
                    btnUpdate.Enabled = true;
                }
            }
        }

        /// <summary>
        /// 通过反射为子控件开启双缓冲（WinForms TextBox/ComboBox 的 DoubleBuffered 为受保护属性）
        /// </summary>
        private static void SetDoubleBuffered(Control control)
        {
            if (control == null) return;
            var prop = typeof(Control).GetProperty("DoubleBuffered",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            prop?.SetValue(control, true, null);
        }

        private readonly SynchronizationContext _uiContext;

        /// <summary>
        /// 将操作 post 到 UI 线程执行
        /// </summary>
        private void PostToUI(Action action)
        {
            _uiContext?.Post(_ => action(), null);
        }

        // ========== 编码模式相关 ==========
        private enum CodeMode { ASCII, HEX }
        private CodeMode _currentSendMode = CodeMode.ASCII;
        private CodeMode _currentReceiveMode = CodeMode.ASCII;

        /// <summary>
        /// 初始化编码下拉框，默认选择 ASCII
        /// </summary>
        private void InitCodeComboBox()
        {
            if (comboBox_code != null)
            {
                comboBox_code.SelectedIndex = 0;  // 默认选择 ASCII
            }
        }

        /// <summary>
        /// 编码下拉框选择改变事件：切换时同步转换 send_textBox 中的内容
        /// </summary>
        private void comboBox_code_SelectedIndexChanged(object sender, EventArgs e)
        {
            string currentText = send_textBox.Text;

            if (comboBox_code.SelectedIndex == 0)
            {
                // 切换到 ASCII：把 HEX 字符串（xx xx xx）转回 ASCII 字符串
                if (!string.IsNullOrEmpty(currentText))
                {
                    try
                    {
                        // 去掉空格等分隔符，解析十六进制字节
                        string cleaned = new string(currentText
                            .Where(c => Uri.IsHexDigit(c)).ToArray());
                        if (cleaned.Length % 2 != 0)
                            throw new FormatException("HEX 长度不合法");
                        byte[] bytes = new byte[cleaned.Length / 2];
                        for (int i = 0; i < cleaned.Length; i += 2)
                            bytes[i / 2] = Convert.ToByte(cleaned.Substring(i, 2), 16);
                        send_textBox.Text = Encoding.UTF8.GetString(bytes);
                    }
                    catch
                    {
                        send_textBox.Text = string.Empty;
                    }
                }
                _currentSendMode = CodeMode.ASCII;
                _currentReceiveMode = CodeMode.ASCII;
                AppendLog("编码模式切换为: ASCII");
            }
            else
            {
                // 切换到 HEX：把 ASCII 字符串编码成 "xx xx xx" 格式
                if (!string.IsNullOrEmpty(currentText))
                {
                    try
                    {
                        byte[] bytes = Encoding.UTF8.GetBytes(currentText);
                        send_textBox.Text = BitConverter.ToString(bytes).Replace("-", " ");
                    }
                    catch
                    {
                        send_textBox.Text = string.Empty;
                    }
                }
                _currentSendMode = CodeMode.HEX;
                _currentReceiveMode = CodeMode.HEX;
                AppendLog("编码模式切换为: HEX");
            }
        }
        // ==================================

        // ========== Notify / Write 提示 Label ==========
        private Label _notifyHintLabel;
        private Label _writeHintLabel;

        /// <summary>
        /// 初始化 Notify 和 Write 下拉框上方的提示 Label
        /// </summary>
        private void InitCharHintLabels()
        {
            // ---- Write 提示：覆盖在左侧 comboBox_wirte 上 ----
            _writeHintLabel = new Label();
            _writeHintLabel.Text = "⚠ 连接设备后，下拉选择 Write 属性";
            _writeHintLabel.Font = new System.Drawing.Font("微软雅黑", 8.5F, System.Drawing.FontStyle.Regular);
            _writeHintLabel.ForeColor = System.Drawing.Color.FromArgb(180, 100, 0);
            _writeHintLabel.BackColor = System.Drawing.Color.FromArgb(255, 248, 220); // 淡黄色
            _writeHintLabel.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            _writeHintLabel.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            _writeHintLabel.AutoSize = false;
            _writeHintLabel.Enabled = false;
            _writeHintLabel.Location = comboBox_wirte.Location;   // 左侧 x=5
            _writeHintLabel.Size = comboBox_wirte.Size;
            _writeHintLabel.Visible = true;

            // ---- Notify 提示：覆盖在右侧 comboBox_notify 上 ----
            _notifyHintLabel = new Label();
            _notifyHintLabel.Text = "⚠ 连接设备后，下拉选择 Notify 属性";
            _notifyHintLabel.Font = new System.Drawing.Font("微软雅黑", 8.5F, System.Drawing.FontStyle.Regular);
            _notifyHintLabel.ForeColor = System.Drawing.Color.FromArgb(0, 100, 160);
            _notifyHintLabel.BackColor = System.Drawing.Color.FromArgb(220, 240, 255); // 淡蓝色
            _notifyHintLabel.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            _notifyHintLabel.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            _notifyHintLabel.AutoSize = false;
            _notifyHintLabel.Enabled = false;
            _notifyHintLabel.Location = comboBox_notify.Location; // 右侧 x=461
            _notifyHintLabel.Size = comboBox_notify.Size;
            _notifyHintLabel.Visible = true;

            mainPanel.Controls.Add(_writeHintLabel);
            mainPanel.Controls.Add(_notifyHintLabel);
            _writeHintLabel.BringToFront();
            _notifyHintLabel.BringToFront();
            UpdateCharHintLabels();
        }

        /// <summary>
        /// 根据特征值列表是否有内容，更新提示 Label 的显示状态
        /// </summary>
        private void UpdateCharHintLabels()
        {
            if (_writeHintLabel == null || _notifyHintLabel == null) return;

            if (_writeHintLabel.InvokeRequired)
            {
                _writeHintLabel.BeginInvoke(new Action(UpdateCharHintLabels));
                return;
            }

            _writeHintLabel.Visible  = WriteCharacteristicList.IsEmpty;
            _notifyHintLabel.Visible = NotifyCharacteristicList.IsEmpty;
        }
        // ================================================

        // ============================================

        private const GattClientCharacteristicConfigurationDescriptorValue CHARACTERISTIC_NOTIFICATION_TYPE = GattClientCharacteristicConfigurationDescriptorValue.Notify;
        private BluetoothLEAdvertisementWatcher Watcher = null;
        private BluetoothLEDevice CurrentDevice = null;
        private List<GattDeviceService> _connectedServices = new List<GattDeviceService>();  // 保存已连接的服务，断开时关闭

        ConcurrentDictionary<ulong, int> listview_indexs = new ConcurrentDictionary<ulong, int>();
        public ConcurrentDictionary<Guid, GattCharacteristic> WriteCharacteristicList = new ConcurrentDictionary<Guid, GattCharacteristic>();
        public ConcurrentDictionary<Guid, GattCharacteristic> NotifyCharacteristicList = new ConcurrentDictionary<Guid, GattCharacteristic>();

        // 所有已发现 characteristic 的完整信息（服务UUID、特征UUID、属性）
        public List<(string serviceUuid, string charUuid, GattCharacteristicProperties props)> AllCharacteristics =
            new List<(string, string, GattCharacteristicProperties)>();
        ConcurrentQueue<BluetoothLEAdvertisementReceivedEventArgs> eventArgsQueue = new ConcurrentQueue<BluetoothLEAdvertisementReceivedEventArgs>();
        ConcurrentDictionary<ulong, string> NameMac = new ConcurrentDictionary<ulong, string>();

        public string fiter = string.Empty;
        
        // 过滤相关
        private class DeviceInfo
        {
            public string Mac { get; set; }      // MAC 地址
            public string Name { get; set; }    // 设备名称
            public short Rssi { get; set; }      // 信号强度 (dBm)，越小越弱
            public DeviceInfo(string mac, string name)
            {
                Mac = mac;
                Name = name;
            }
            public override string ToString()
            {
                // 下拉框只显示 MAC：名称/RSSI 不再参与显示（2026-11-07 回退 09-07 的改造）
                return Mac;
            }
        }

        private ConcurrentDictionary<string, DeviceInfo> _allDevices = new ConcurrentDictionary<string, DeviceInfo>();  // 按 MAC 去重保存设备

        // 设备列表刷新限流时间戳（避免每条广播都重建 ComboBox 把 UI 线程打爆）
        private long _lastListRefreshTicks = 0;
        private bool _deviceListDirty = false;

        // 设备下拉框显示内容的稳定指纹（MAC+RSSI分桶），仅当指纹变化才真正重建 ComboBox，
        // 用 5dBm 死区抵消 RSSI 抖动，从根本上消除扫描时的持续刷屏
        private string _lastDisplayedKey = null;
        // 周期性刷新设备列表的定时器（低频率，配合 RSSI 死区，避免持续重绘）
        private System.Windows.Forms.Timer _listRefreshTimer;

        // MAC 地址格式验证正则 (支持 AA:BB:CC:DD:EE:FF 或 AABBCCDDEEFF)
        private Regex _macRegex = new Regex(@"^([0-9A-Fa-f]{2}[:]){5}[0-9A-Fa-f]{2}$|^([0-9A-Fa-f]{2}){6}$");
        private void ConnectionFrm_Load(object sender, EventArgs e)
        {
            // 主窗体：上下居中，右边缘贴屏幕中心线
            var screen = Screen.FromHandle(this.Handle).WorkingArea;
            this.Left = screen.Left + screen.Width / 2 - this.Width;
            this.Top = screen.Top + (screen.Height - this.Height) / 2;

            Watcher = new BluetoothLEAdvertisementWatcher
            {
                // 改为主动扫描：被动(Passive)模式不会发扫描请求，永远收不到“扫描回复(scan response)”，
                // 设备名若只放在扫描回复里就取不到。Active 模式会发扫描请求并接收扫描回复，
                // 名称通常随扫描回复作为单独一条 Received 事件到达，其 Advertisement.LocalName 即为真实名称。
                ScanningMode = BluetoothLEScanningMode.Active
            };
            // 放宽信号过滤，提高接收灵敏度
            Watcher.SignalStrengthFilter.InRangeThresholdInDBm = -90;
            Watcher.SignalStrengthFilter.OutOfRangeThresholdInDBm = -90;
            Watcher.SignalStrengthFilter.SamplingInterval = TimeSpan.FromMilliseconds(1.25);  // 最小采样间隔
            Watcher.SignalStrengthFilter.OutOfRangeTimeout = TimeSpan.FromMilliseconds(0);     // 禁用超时
            Watcher.Received += OnAdvertisementReceived;
            RunTask();

        }

        // ---- 性能优化：日志批量刷新 ----
        // 扫描/Notify 回调频率极高，若每条都 BeginInvoke+AppendText，Win11 下大文本框整框重绘会严重卡顿。
        // 改为线程安全的缓冲队列，由 UI 线程定时器每 120ms 合并一次 AppendText。
        private readonly ConcurrentQueue<string> _logQueue = new ConcurrentQueue<string>();
        private System.Windows.Forms.Timer _logFlushTimer;

        public void AppendLog(string message, bool addTimestamp = true, string level = "I")
        {
            if (Log_textBox == null || Log_textBox.IsDisposed) return;

            // 移除末尾已有的换行符，避免双重换行
            message = message.TrimEnd('\r', '\n');

            // 构建日志行，自动添加换行（两条日志之间空一行）
            string logLine = addTimestamp
                ? $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] {message}\r\n\r\n"
                : $"{message}\r\n\r\n";

            _logQueue.Enqueue(logLine);
            // 独立运行日志：按级别路由，便于 grep [E]/[W] 快速定位问题
            if (level == "E") RunLogger.Error(message);
            else if (level == "W") RunLogger.Warn(message);
            else RunLogger.Info(message);
        }

        private const int LOG_TEXT_LIMIT = 20000;
        private const int LOG_TEXT_KEEP = 16000;

        private void LogFlushTimer_Tick(object sender, EventArgs e)
        {
            if (_logQueue.IsEmpty || Log_textBox == null || Log_textBox.IsDisposed) return;

            var sb = new StringBuilder();
            while (_logQueue.TryDequeue(out var s)) sb.Append(s);

            // 用户正在回看历史时不要抢滚动位置；停在底部才自动跟随最新日志。
            bool followTail = Log_textBox.SelectionStart == Log_textBox.TextLength;
            Log_textBox.AppendText(sb.ToString());

            // 必须先追加再裁剪旧内容。原先在追加前 Clear，超长后会不断整窗清空，
            // 新日志被顶出可视区，表现为“磁盘日志持续增长，GUI 却看不到日志”。
            if (Log_textBox.TextLength > LOG_TEXT_LIMIT)
            {
                int cut = Log_textBox.TextLength - LOG_TEXT_KEEP;
                int lineEnd = Log_textBox.Text.IndexOf('\n', cut);
                if (lineEnd >= 0 && lineEnd < Log_textBox.TextLength - 1)
                    cut = lineEnd + 1;
                Log_textBox.Text = Log_textBox.Text.Substring(cut);
                Log_textBox.SelectionStart = 0;
                Log_textBox.SelectionLength = 0;
            }

            if (followTail)
            {
                Log_textBox.SelectionStart = Log_textBox.TextLength;
                Log_textBox.SelectionLength = 0;
                Log_textBox.ScrollToCaret();
            }
        }

        /// <summary>
        /// 清空日志（线程安全）
        /// </summary>
        public void ClearLog()
        {
            if (Log_textBox == null || Log_textBox.IsDisposed) return;
            if (Log_textBox.InvokeRequired)
            {
                Log_textBox.BeginInvoke(new Action(ClearLog));
                return;
            }
            while (_logQueue.TryDequeue(out _)) { }
            Log_textBox.Clear();
        }
        #region 按钮事件
        private void BtnScan_Click(object sender, EventArgs e)
        {
            if (Watcher == null) return;
            // Watcher.Start() 在蓝牙 radio 未就绪时会抛 COMException(0x800710DF 设备未就绪)，
            // 原先无保护 → 走 Program.cs 的全局 ThreadException 弹通用异常框并写 logs/error.log。
            // 这里就地捕获并给出可操作提示；失败时界面状态原样保留，方便开蓝牙后直接重试。
            if (Watcher.Status != BluetoothLEAdvertisementWatcherStatus.Started)
            {
                try
                {
                    Watcher.Start();
                }
                catch (System.Runtime.InteropServices.COMException ex)
                {
                    string hr = $"0x{(uint)ex.HResult:X8}";
                    AppendLog($"启动扫描失败: {hr} {ex.Message}", level: "E");
                    string tip = (uint)ex.HResult == 0x800710DF
                        ? "无法启动扫描：本机蓝牙未开启或蓝牙适配器未就绪（设备未就绪）。\n\n请先打开本机蓝牙：\n  1. 设置 → 蓝牙和设备 → 打开「蓝牙」，并关闭飞行模式；\n  2. 若已开启，重新插拔 USB 蓝牙适配器或在设备管理器中禁用/启用；\n  3. 再点击「扫描」重试。\n\n错误码: " + hr
                        : $"无法启动扫描（{hr}）。\n\n请检查本机蓝牙是否已开启、适配器是否正常，然后重试。\n\n{ex.Message}";
                    MessageBox.Show(tip, "请打开本机蓝牙", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                catch (Exception ex)
                {
                    AppendLog($"启动扫描失败: {ex.GetType().Name} {ex.Message}", level: "E");
                    MessageBox.Show($"无法启动扫描：{ex.Message}", "扫描失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
            }

            listview_indexs.Clear();
            Log_textBox.Clear();
            ComboBox_Mac.Items.Clear();
            _allDevices.Clear();  // 清空所有设备列表
            _lastDisplayedKey = null;  // 强制下次刷新真正重建下拉框（否则会与旧指纹相同而跳过）
            //txtFilter.Clear();    // 清空过滤框
            BtnScan.Enabled = false;
            btnClose.Enabled = false;
            btnStopScan.Enabled = true;
            ComboBox_Mac.SelectedIndex = -1;
            ComboBox_Mac.Text = string.Empty;
        }
        private void btnStopScan_Click(object sender, EventArgs e)
        {
            Watcher.Stop();
            BtnScan.Enabled = true;
        }
        private void btnConnec_Click(object sender, EventArgs e)
        {
            Watcher.Stop();
            btnClose.Enabled = true;
            BtnScan.Enabled = false;
            btnStopScan.Enabled = false;
            btnConnec.Enabled = false;
         
            var selDevice = ComboBox_Mac.SelectedItem as DeviceInfo;
            if (selDevice == null)
            {
                AppendLog("请先选择设备再进行连接！！！", level: "W");
                btnClose.Enabled = false;
                BtnScan.Enabled = true;
                btnStopScan.Enabled = false;
                btnConnec.Enabled = true;
                return;
            }
            string str = selDevice.Mac;  // 形如 AA:BB:CC:DD:EE:FF
            ulong address = 0;
            string part_no=string.Empty;
            string part_no1 = string.Empty;
            try
            {
                string[] s = str.Split(':');
                str = s[5] + s[4] + s[3] + s[2] + s[1] + s[0];
                part_no= "ocamar@"+s[2] + s[3] + s[4] + s[5];
                part_no1= s[2]+" " + s[3]+" " + s[4] + " " + s[5]+" " ;
                byte[] bytes = Enumerable.Range(0, str.Length)
                         .Where(x => x % 2 == 0)
                         .Select(x => Convert.ToByte(str.Substring(x, 2), 16))
                         .Concat(new byte[2]) // 补全到 8 字节
                         .ToArray();
                address = BitConverter.ToUInt64(bytes, 0);
            }
            catch (FormatException)
            {
                AppendLog("请先选择设备mac地址再进行连接！！！", level: "W");
                btnClose.Enabled = false;
                BtnScan.Enabled = true;
                btnStopScan.Enabled = false;
                btnConnec.Enabled = true;
                return;
            }
            AppendLog("开始连接...");
            BluetoothLEDevice.FromBluetoothAddressAsync(address).Completed = (asyncInfo, asyncStatus) =>
            {
                PostToUI(() =>
                {
                    if (asyncStatus == AsyncStatus.Completed)
                    {
                        var device = asyncInfo.GetResults();
                        if (device == null)
                        {
                            RunLogger.RecordConnectionResult(selDevice.Mac, false, "Windows 未返回设备");
                            AppendLog("连接设备失败！！！", level: "E");
                        }
                        else
                        {
                            string filname;
                            NameMac.TryGetValue(address, out filname);
                            Connect_Device(device, filname, selDevice.Mac);
                            button_send.Enabled = true;
                         }
                    }
                    else
                    {
                        RunLogger.RecordConnectionResult(selDevice.Mac, false, $"获取蓝牙设备失败：{asyncStatus}");
                        AppendLog("连接设备失败！！！", level: "E");
                    }
                });
            };
        }
        // ConnectionParametersChanged 需要更高版本的 Windows SDK，暂不启用
        // private void CurrentDevice_ConnectionParametersChanged(BluetoothLEDevice sender, object args)
        // {
        //     var parameters = sender.GetConnectionParameters();
        //     if (parameters != null)
        //     {
        //         string logMessage = "\r\n" + $"Connection Parameters: " + "\r\n" +
        //                            $"Latency: {parameters.ConnectionLatency}, " + "\r\n" +
        //                            $"Timeout: {parameters.LinkTimeout}, " + "\r\n" +
        //                            $"Interval: {parameters.ConnectionInterval}" + "\r\n";
        //         Log_textBox.AppendText(Environment.NewLine+logMessage + Environment.NewLine);
        //     }
        // }

        private void CurrentDevice_ConnectionStatusChanged(BluetoothLEDevice sender, object args)
        {
            // 使用枚举直接比较，避免字符串转换问题
            if (CurrentDevice != null && CurrentDevice.ConnectionStatus == BluetoothConnectionStatus.Disconnected)
            {
                // 在 UI 线程上更新界面
                this.BeginInvoke(new Action(() =>
                {
                    _connectInProgress = false;
                    AppendLog("[系统] 连接已断开！！！", level: "W");
                    RunLogger.EndConnection();

                    // 关闭所有服务
                    foreach (var service in _connectedServices)
                    {
                        try { service.Dispose(); } catch { }
                    }
                    _connectedServices.Clear();

                    if (notifyGatt != null)
                    {
                        try
                        {
                            _ = notifyGatt.WriteClientCharacteristicConfigurationDescriptorAsync(
                                GattClientCharacteristicConfigurationDescriptorValue.None);
                            notifyGatt.ValueChanged -= NotifyGatt_ValueChanged;
                        }
                        catch { }
                        notifyGatt = null;
                    }

                    CurrentDevice?.Dispose();
                    CurrentDevice = null;  // 置 null

                    NotifyCharacteristicList.Clear();
                    WriteCharacteristicList.Clear();
                    AllCharacteristics.Clear();

                    btnClose.Enabled = false;
                    btnConnec.Enabled = false;
                    btnStopScan.Enabled = false;
                    BtnScan.Enabled = true;
                    button_send.Enabled = false;

                    comboBox_notify.Items.Clear();
                    comboBox_wirte.Items.Clear();
                    ComboBox_Mac.Items.Clear();
                    _allDevices.Clear();  // 清空设备列表
                    comboBox_wirte.Text = string.Empty;
                    comboBox_notify.Text = string.Empty;
                    ComboBox_Mac.Text = string.Empty;
                    txtFilter.Clear();    // 清空过滤框
                    UpdateCharHintLabels(); // 重新显示提示
                }));
            }
        }

        private void btnClose_Click(object sender, EventArgs e)
        {

            if (CurrentDevice == null) return;

            RunLogger.EndConnection();   // 主动断开：先收尾连接日志

            // ========== 关键修复：先关闭所有 GATT 服务，再释放设备 ==========
            // 关闭 Notify/Indicate 连接
            if (notifyGatt != null)
            {
                try
                {
                    // 先禁用 Notify，再关闭服务
                    _ = notifyGatt.WriteClientCharacteristicConfigurationDescriptorAsync(
                        GattClientCharacteristicConfigurationDescriptorValue.None);
                    notifyGatt.ValueChanged -= NotifyGatt_ValueChanged;
                }
                catch { }
                notifyGatt = null;
            }

            // 关闭所有已发现的服务
            foreach (var service in _connectedServices)
            {
                try
                {
                    service.Dispose();
                }
                catch { }
            }
            _connectedServices.Clear();

            // 取消事件订阅
            CurrentDevice.ConnectionStatusChanged -= CurrentDevice_ConnectionStatusChanged;

            // 释放设备对象
            CurrentDevice.Dispose();
            CurrentDevice = null;  // 置 null，确保状态一致

            // 清空所有特征值列表
            WriteCharacteristicList.Clear();
            NotifyCharacteristicList.Clear();
            AllCharacteristics.Clear();

            btnClose.Enabled = false;
            btnConnec.Enabled = false;
            btnStopScan.Enabled = false;
            BtnScan.Enabled = true;
            button_send.Enabled = false;
            comboBox_notify.Items.Clear();
            comboBox_wirte.Items.Clear();
            ComboBox_Mac.Items.Clear();
            _allDevices.Clear();  // 清空设备列表
            comboBox_wirte.Text = string.Empty;
            comboBox_notify.Text = string.Empty;
            ComboBox_Mac.Text = string.Empty;
            txtFilter.Clear();    // 清空过滤框
            UpdateCharHintLabels(); // 重新显示提示

        }
        #endregion



        /// <summary>
        /// 计算字符串的显示宽度（中文/全角=2，英文/半角=1）
        /// </summary>
        private static int GetDisplayWidth(string s)
        {
            int width = 0;
            foreach (char c in s)
            {
                if (c >= 0x4E00 && c <= 0x9FFF || c >= 0x3000 && c <= 0x303F || c >= 0xFF00 && c <= 0xFFEF)
                    width += 2;
                else
                    width += 1;
            }
            return width;
        }

        /// <summary>
        /// 按显示宽度补齐字符串，宽截窄补（中英文兼容）
        /// </summary>
        private static string PadToWidth(string s, int targetWidth)
        {
            int currentWidth = GetDisplayWidth(s);
            if (currentWidth > targetWidth)
            {
                // 截断到目标宽度
                int w = 0;
                int i = 0;
                for (; i < s.Length; i++)
                {
                    int cw = (s[i] >= 0x4E00 && s[i] <= 0x9FFF || s[i] >= 0x3000 && s[i] <= 0x303F || s[i] >= 0xFF00 && s[i] <= 0xFFEF) ? 2 : 1;
                    if (w + cw > targetWidth) break;
                    w += cw;
                }
                s = s.Substring(0, i);
                currentWidth = w;
            }
            if (currentWidth < targetWidth)
            {
                s += new string(' ', targetWidth - currentWidth);
            }
            return s;
        }


        #region  扫描
        private void OnAdvertisementReceived(BluetoothLEAdvertisementWatcher watcher, BluetoothLEAdvertisementReceivedEventArgs eventArgs)
        {
            eventArgsQueue.Enqueue(eventArgs);

        }

        public delegate void Gatt_Tree_Add_Server_delegate(string s);
        private void RunTask()
        {
            Task.Run(() =>
            {
                while (true)
                {
                    while (eventArgsQueue.TryDequeue(out BluetoothLEAdvertisementReceivedEventArgs eventArgs))
                    {
                        if (eventArgs != null)
                            EventArgProcess(eventArgs);
                    }
                    if (eventArgsQueue.Count > 10000)
                        RunLogger.Warn("eventArgsQueue队列累计超过10000");
                    // 让出 CPU，避免扫描线程 100% 空转占满一个核心
                    Thread.Sleep(1);
                }
            });
        }
        private void EventArgProcess(BluetoothLEAdvertisementReceivedEventArgs eventArgs)
        {  
            Int16 rssi = eventArgs.RawSignalStrengthInDBm;
            ulong uaddress = eventArgs.BluetoothAddress;

            String address = BitConverter.ToString(BitConverter.GetBytes(uaddress & 0xFFFFFFFFFFFF).Take(6).Reverse().ToArray(), 0, 6).Replace('-', ':').ToUpper(); 
            String name = eventArgs.Advertisement.LocalName ?? string.Empty;   // 主动扫描下，无名称的广播包 LocalName 为 null，需防空引用
            
            // 调试日志：输出所有收到的广播（无论是否有名称）
            var advType = eventArgs.AdvertisementType;
            System.Diagnostics.Debug.WriteLine($"[BLE] MAC: {address}, RSSI: {rssi}, AdvType: {advType}, LocalName: '{name}', HasMfgData: {eventArgs.Advertisement.ManufacturerData.Count}");

            // AdvertisementType 枚举值：
            // 0=ConnectableUndirected, 1=ConnectableDirected, 2=ScannableUndirected,
            // 3=NonConnectableUndirected, 4=ScannableDirected, 5=Extended(含PA)
            bool isConnectable = (advType == Windows.Devices.Bluetooth.Advertisement.BluetoothLEAdvertisementType.ConnectableUndirected
                               || advType == Windows.Devices.Bluetooth.Advertisement.BluetoothLEAdvertisementType.ConnectableDirected);
            {
                // 过滤框匹配判断：过滤框为空则直接写，否则按 MAC 模糊匹配
                string filter = txtFilter.Text.Trim().ToUpper();
                bool matchLog = string.IsNullOrEmpty(filter);
                if (!matchLog)
                {
                    string addressNoSep = address.Replace(":", "").Replace("-", "").Replace(" ", "");
                    string filterNoSep = filter.Replace(":", "").Replace("-", "").Replace(" ", "");
                    matchLog = addressNoSep.Contains(filterNoSep);
                }
                // 注意：这里【不再】为每条广播包写日志（几十包/秒会把日志框刷爆）。
                // 日志改为仅在“新设备发现”或“名称解析出来”时记一行（见下方 isDeviceDirty 判定）。
                // 用 AddOrUpdate 而非 TryAdd：扫描回复可能晚于广播到达，
                // 必须让真实名称覆盖占位用的 MAC，否则连接/日志文件名始终拿不到设备名。
                NameMac.AddOrUpdate(uaddress,
                    string.IsNullOrEmpty(name) ? address : name,
                    (k, existing) => string.IsNullOrEmpty(name) ? existing : name);

                // 解析显示/存储用的名称：空名称用 MAC 兜底
                string resolvedName = string.IsNullOrEmpty(name) ? address : name;

                // 按 MAC 去重；仅当“新设备出现”或“拿到更有效的名称/信号强度变化”时才算脏。
                // 关键点：空名称（仅广播包、尚无扫描回复）绝不能把已获得的真实名称覆盖回 MAC，
                // 否则主动扫描下每条无名称广播都会把真实名刷回 MAC，导致名称反复丢失。
                bool isDeviceDirty = _allDevices.TryAdd(address, new DeviceInfo(address, resolvedName) { Rssi = rssi });
                if (!isDeviceDirty)
                {
                    var existing = _allDevices[address];
                    // 仅当本次拿到“非空名称”且不同于已有名称时才更新，避免无名称广播反复覆盖真实名称
                    if (!string.IsNullOrEmpty(name) && existing.Name != resolvedName)
                    {
                        _allDevices[address] = new DeviceInfo(address, resolvedName) { Rssi = rssi };
                        isDeviceDirty = true; // 名称变化也视为脏
                    }
                    else if (existing.Rssi != rssi)
                    {
                        // 信号强度变化：实时更新 RSSI 数值（供后续排序使用），但【不】标记脏、不触发重建。
                        // 旧逻辑这里会标脏并在 250ms 节流内整体重建下拉框；而 RSSI 每条包都在抖动，
                        // 导致下拉框每 250ms 重排+重绘一次 → 用户看到的“刷屏”。
                        // 现在改由 _listRefreshTimer 周期性、带 5dBm 死区地重排，抖动不再触发刷屏。
                        existing.Rssi = rssi;
                    }
                }

                // 纯信号强度变化不通知，只标记列表需在节流周期内重建。
                if (isDeviceDirty)
                {
                    _deviceListDirty = true;
                }

                // 日志防刷屏：仅在“新设备发现”或“名称解析出来”时记一行（isDeviceDirty 已涵盖这两种），
                // 不再每条广播包都写，避免日志框被几十包/秒刷爆。默认仍受过滤框 MAC 模糊匹配约束。
                if (matchLog && isDeviceDirty)
                {
                    string displayName = string.IsNullOrEmpty(name) ? "(无)" : name;
                    displayName = PadToWidth(displayName, 20);
                    string connectable = isConnectable ? "是" : "否";
                    AppendLog($"{displayName} | {address,-17} | {rssi,3} | {connectable}");
                }

                // 限流：仅当“新设备/改名”这类真正影响列表内容的事件发生时，才触发一次低成本的
                // 指纹比对+按需重建（RebuildDeviceListIfChanged 内部带 RSSI 死区，抖动不会触发重建）。
                // 纯 RSSI 变化不再走这里，改由 _listRefreshTimer 周期、带死区地重排，彻底消除刷屏。
                long nowTicks = DateTime.UtcNow.Ticks;
                if (nowTicks - _lastListRefreshTicks > TimeSpan.TicksPerMillisecond * 250)
                {
                    _lastListRefreshTicks = nowTicks;
                    if (_deviceListDirty)
                    {
                        _deviceListDirty = false;
                        RebuildDeviceListIfChanged();
                    }
                    PostToUI(() =>
                    {
                        if (btnConnec != null && !btnConnec.IsDisposed && !btnConnec.Enabled)
                            btnConnec.Enabled = true;
                    });
                }
            }
        }
        
        /// <summary>
        /// 根据过滤条件刷新设备列表
        /// </summary>
        private void ApplyFilter(string filterText)
        {
            // 确保在 UI 线程执行
            if (ComboBox_Mac.InvokeRequired)
            {
                ComboBox_Mac.BeginInvoke(new Action(() => ApplyFilter(filterText)));
                return;
            }

            // 记录刷新前的选中项（按 MAC 记忆，刷新后恢复选中）
            string previousSelectedMac = null;
            var prevSel = ComboBox_Mac.SelectedItem as DeviceInfo;
            if (prevSel != null) previousSelectedMac = prevSel.Mac;

            ComboBox_Mac.Items.Clear();

            // 去除空格并转大写
            string filter = filterText.Trim().ToUpper();

            // 按 MAC 模糊过滤，然后按信号强度(RSSI)降序排列，取信号最强的 16 个蓝牙标签
            string filterMacClean = filter.Replace(":", "").Replace("-", "").Replace(" ", "");
            var candidates = _allDevices.Values
                .Where(d => string.IsNullOrEmpty(filter) ||
                            d.Mac.Replace(":", "").Replace("-", "").Replace(" ", "").Contains(filterMacClean))
                .OrderByDescending(d => d.Rssi)
                .Take(16)
                .ToList();

            foreach (var device in candidates)
            {
                ComboBox_Mac.Items.Add(device);  // 显示文本由 DeviceInfo.ToString() 提供：仅 MAC
            }

            // 决定选中逻辑
            if (string.IsNullOrEmpty(filter))
            {
                // 无过滤条件时（扫描触发）：保持之前的选中项
                RestoreSelectedMac(previousSelectedMac);
            }
            else
            {
                // 有过滤条件时：
                // 1. 如果之前的选中项仍在列表中，保持选择
                // 2. 否则自动选择第一个完全匹配的
                if (!RestoreSelectedMac(previousSelectedMac))
                {
                    AutoSelectExactMatch(filter);
                }
            }

            // 记录本次显示指纹（MAC + RSSI 5dBm 分桶），供 RebuildDeviceListIfChanged 判断是否需刷新。
            // 从过滤框输入路径也会走到这里，统一在此更新，保证两条刷新路径的指纹一致。
            _lastDisplayedKey = string.Join("|", candidates.Select(d => $"{d.Mac}:{RssiBucket(d.Rssi)}"));
        }

        /// <summary>
        /// 自动选择第一个完全匹配的 MAC 地址
        /// </summary>
        private void AutoSelectExactMatch(string filterMac)
        {
            // 去除分隔符
            string filterClean = filterMac.Replace(":", "").Replace("-", "").Replace(" ", "");

            for (int i = 0; i < ComboBox_Mac.Items.Count; i++)
            {
                var d = ComboBox_Mac.Items[i] as DeviceInfo;
                if (d != null)
                {
                    string itemMac = d.Mac.Replace(":", "").Replace("-", "").Replace(" ", "");
                    if (itemMac == filterClean)
                    {
                        ComboBox_Mac.SelectedIndex = i;
                        return;
                    }
                }
            }
        }

        /// <summary>
        /// 恢复用户之前选中的 MAC 地址
        /// </summary>
        /// <returns>是否成功恢复</returns>
        private bool RestoreSelectedMac(string macToRestore)
        {
            if (string.IsNullOrEmpty(macToRestore)) return false;

            // 在当前列表中查找匹配的项
            for (int i = 0; i < ComboBox_Mac.Items.Count; i++)
            {
                var d = ComboBox_Mac.Items[i] as DeviceInfo;
                if (d != null && d.Mac == macToRestore)
                {
                    ComboBox_Mac.SelectedIndex = i;
                    return true;
                }
            }
            return false;
        }

        #endregion

        #region 设备列表防刷屏刷新（指纹+死区）

        /// <summary>
        /// 基于“指纹+死区”策略重建设备下拉框：仅在设备集合或信号排序发生“有意义”的变化时才真正重建，
        /// 否则跳过。RSSI 抖动（落在同一 5dBm 分桶内）不会触发重建，从而杜绝扫描时的持续刷屏。
        /// </summary>
        private void RebuildDeviceListIfChanged()
        {
            if (ComboBox_Mac.InvokeRequired)
            {
                ComboBox_Mac.BeginInvoke(new Action(RebuildDeviceListIfChanged));
                return;
            }
            if (this.IsDisposed || ComboBox_Mac.IsDisposed) return;

            string filter = txtFilter.Text.Trim().ToUpper();
            string filterMacClean = filter.Replace(":", "").Replace("-", "").Replace(" ", "");
            var candidates = _allDevices.Values
                .Where(d => string.IsNullOrEmpty(filter) ||
                            d.Mac.Replace(":", "").Replace("-", "").Replace(" ", "").Contains(filterMacClean))
                .OrderByDescending(d => d.Rssi)
                .Take(16)
                .ToList();

            // 指纹 = 各设备 MAC + RSSI 分桶(5dBm)。分桶即在 RSSI 上施加死区：小幅抖动不会改变指纹，
            // 因此不会触发重建/重排；仅当某设备信号跨过 5dBm 边界或成员增减时才刷新。
            string key = string.Join("|", candidates.Select(d => $"{d.Mac}:{RssiBucket(d.Rssi)}"));
            if (key == _lastDisplayedKey) return;   // 无实质变化，跳过重建 → 不刷屏
            _lastDisplayedKey = key;

            // 包在 Begin/EndUpdate 之间，避免 Clear+Add 过程中的中间态重绘闪烁
            ComboBox_Mac.BeginUpdate();
            try
            {
                ApplyFilter(filter);
            }
            finally
            {
                ComboBox_Mac.EndUpdate();
            }
        }

        /// <summary>
        /// RSSI 分桶（5dBm 死区）：四舍五入到最近的 5dBm，作为稳定指纹的一部分。
        /// </summary>
        private static int RssiBucket(short rssi) => ((int)Math.Round(rssi / 5.0)) * 5;

        /// <summary>
        /// 周期刷新定时器：扫描期间以较低频率（1s）重排设备列表，体现信号强度变化；
        /// 但因 RebuildDeviceListIfChanged 内部带 5dBm 死区，正常 RSSI 抖动不会引起刷屏。
        /// </summary>
        private void DeviceListRefreshTimer_Tick(object sender, EventArgs e)
        {
            if (this.IsDisposed || ComboBox_Mac == null || Watcher == null) return;
            // 仅在扫描真正进行中才刷新；停止扫描后列表不应再变动
            try
            {
                if (Watcher.Status != BluetoothLEAdvertisementWatcherStatus.Started) return;
            }
            catch
            {
                return;
            }
            RebuildDeviceListIfChanged();
        }

        #endregion

        #region 读取蓝牙BLE特征值
        private void Connect_Device(BluetoothLEDevice device, string deviceName, string mac)
        {
            // 防止并发重复调用
            if (_connectInProgress) return;
            _connectInProgress = true;

            // 取消旧的事件订阅，防止重复触发
            device.ConnectionStatusChanged -= CurrentDevice_ConnectionStatusChanged;
            device.ConnectionStatusChanged += CurrentDevice_ConnectionStatusChanged;

            device.GetGattServicesAsync().Completed = (asyncInfo, asyncStatus) =>
            {
                PostToUI(() =>
                {
                    if (asyncStatus == AsyncStatus.Completed)
                    {
                        _connectInProgress = false;
                        CurrentDevice = device;

                        var result = asyncInfo.GetResults();
                        var services = result.Services;
                        if (result.Status != GattCommunicationStatus.Success || services == null || services.Count == 0)
                        {
                            string detail = $"GATT 服务发现失败：{result.Status}，服务数 {services?.Count ?? 0}";
                            RunLogger.RecordConnectionResult(mac, false, detail);
                            AppendLog(detail, level: "W");
                            return;
                        }
                        RunLogger.BeginConnection(deviceName, mac);
                        RunLogger.RecordConnectionResult(mac, true, $"发现 {services.Count} 个 GATT 服务");
                        AppendLog($"连接成功,获取服务数量: " + services.Count);
                        List<string> addresses = new List<string>();
                        foreach (GattDeviceService ser in services)
                        {
                            _connectedServices.Add(ser);  // 保存服务对象
                            FindCharacteristic(ser);
                        }
                        btnConnec.Enabled = false;
                    }
                    else
                    {
                        _connectInProgress = false;
                        RunLogger.RecordConnectionResult(mac, false, $"GATT 服务发现失败：{asyncStatus}");
                    }
                });
            };
        }
        private void FindCharacteristic(GattDeviceService gattDeviceService)
        {
            string serviceUuid = gattDeviceService.Uuid.ToString();
            gattDeviceService.GetCharacteristicsAsync().Completed = (asyncInfo, asyncStatus) =>
            {
                PostToUI(() =>
                {
                    if (asyncStatus == AsyncStatus.Completed)
                    {
                        var services = asyncInfo.GetResults().Characteristics;
                        foreach (var c in services)
                        {
                            AllCharacteristics.Add((serviceUuid, c.Uuid.ToString(), c.CharacteristicProperties));

                            if ((c.CharacteristicProperties & (GattCharacteristicProperties.Write | GattCharacteristicProperties.WriteWithoutResponse)) != 0)
                            {

                                comboBox_wirte.Items.Add(c.Uuid.ToString());
                                WriteCharacteristicList.TryAdd(c.Uuid, c);
                            }
                            if ((c.CharacteristicProperties & (GattCharacteristicProperties.Notify)) != 0)
                            {
                                comboBox_notify.Items.Add(c.Uuid.ToString());
                                NotifyCharacteristicList.TryAdd(c.Uuid, c);
                            }
                        }
                        UpdateCharHintLabels();
                    }
                });
            };
        }



        #endregion

        private void label1_Click(object sender, EventArgs e)
        {

        }


        #region Notify绑定
        private GattCharacteristic notifyGatt;
        //Notify绑定
        private void Notify()
        {
            if (comboBox_notify.SelectedItem == null)
            {
                AppendLog("未选择 Notify 特征值，无法打开 Notify", level: "W");
                return;
            }
            string notify = comboBox_notify.SelectedItem.ToString();
            Guid guid = Guid.Parse(notify);
            AppendLog("打开Notify中...");
            NotifyCharacteristicList.TryGetValue(guid, out notifyGatt);
            if (notifyGatt != null)
            {
                notifyGatt.ValueChanged -= NotifyGatt_ValueChanged;
            }
            notifyGatt.ValueChanged += NotifyGatt_ValueChanged;

            notifyGatt.WriteClientCharacteristicConfigurationDescriptorAsync(CHARACTERISTIC_NOTIFICATION_TYPE).Completed = (asyncInfo, asyncStatus) =>
            {
                PostToUI(() =>
                {
                    if (asyncStatus == AsyncStatus.Completed)
                    {
                        // 注意：asyncInfo 已是 Completed 状态，GetResults() 立即返回同一结果。
                        // 原 do…while(Unreachable) 在设备不可达时会无限自旋并卡死 UI 线程，
                        // 因此只取一次结果，不可达时按失败处理而非重试。
                        GattCommunicationStatus status = asyncInfo.GetResults();
                        if (status == GattCommunicationStatus.Unreachable)
                        {
                            AppendLog($"[{guid}]特征值不可用", level: "E");
                            notifyGatt.ValueChanged -= NotifyGatt_ValueChanged;
                            notifyGatt = null;
                        }
                        else
                        {
                            AppendLog($"特征值[{guid}] Notify已打开,开始监听！！！");
                        }
                    }
                });
            };
        }


        private void NotifyGatt_ValueChanged(GattCharacteristic sender, GattValueChangedEventArgs args)
        {
            // 注：本方法运行在 BLE 回调线程。日志改由线程安全的缓冲队列处理，
            // 不再在此直接访问 UI 控件，避免高频 Notify 数据时的 UI 线程重绘瓶颈。
            byte[] data;
            CryptographicBuffer.CopyToByteArray(args.CharacteristicValue, out data);

            string str;
            string hexStr = BitConverter.ToString(data).Replace("-", " ");

            if (_currentReceiveMode == CodeMode.ASCII)
            {
                // ASCII 模式：直接显示原始字符串
                try
                {
                    str = Encoding.UTF8.GetString(data);
                    // 过滤不可见字符
                    str = new string(str.Where(c => !char.IsControl(c) || c == '\r' || c == '\n').ToArray());
                }
                catch
                {
                    str = "[解析失败]";
                }
            }
            else
            {
                // HEX 模式：转换为十六进制字符串显示
                str = hexStr;
            }

            AppendLog($"RX ({_currentReceiveMode}): {str}");
            // ASCII 模式下显示的是解析文本，额外补记原始 HEX 便于排查；HEX 模式已含原始值
            if (_currentReceiveMode != CodeMode.HEX)
                RunLogger.Write($"RX [{_currentReceiveMode}] 原始HEX: {hexStr}");
        }
        #endregion

        private void ComboBox_Mac_SelectedIndexChanged(object sender, EventArgs e)
        {

        }

        private void Log_textBox_TextChanged_1(object sender, EventArgs e)
        {

        }

        private void button1_Click(object sender, EventArgs e)
        {
            string String = send_textBox.Text.ToString();

            int sentBytes = Send_data(String);
            if (sentBytes >= 0)
            {
                AppendLog($"数据发送成功！！！ ({sentBytes} bytes)");
            }
            else
            {
                AppendLog("数据发送失败！！！", level: "E");
            }
        }

        public static byte[] AESEncrypt(byte[] data)
        {
            byte[] key = { 0x60, 0x15, 0x18, 0x62, 0x3A, 0x90, 0xD9, 0xCB, 0xC7, 0xB6, 0x7C, 0xC1, 0xCF, 0xB7, 0xF2, 0x2A };
            byte[] iv = { 0x42, 0X1A, 0XDF, 0X93, 0X0C, 0XCF, 0X8A, 0X0F, 0XA3, 0X28, 0X54, 0X96, 0X2C, 0XDF, 0XBB, 0XE7 };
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
        public static byte[] AESDecrypt(byte[] encryptedData)
        {
            byte[] key = { 0x60, 0x15, 0x18, 0x62, 0x3A, 0x90, 0xD9, 0xCB,
                  0xC7, 0xB6, 0x7C, 0xC1, 0xCF, 0xB7, 0xF2, 0x2A };
            byte[] iv = { 0x42, 0x1A, 0xDF, 0x93, 0x0C, 0xCF, 0x8A, 0x0F,
                 0xA3, 0x28, 0x54, 0x96, 0x2C, 0xDF, 0xBB, 0xE7 };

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
        /// 发送数据。成功时返回实际发送的字节数，失败时返回 -1。
        /// </summary>
        private int Send_data(string buf)
        {
            if (comboBox_wirte.SelectedIndex == -1)
            {
                AppendLog("请选择write属性后重试！！！", level: "W");
                return -1;
            }
            string write = comboBox_wirte.SelectedItem.ToString();
            Guid guid = Guid.Parse(write);
            WriteCharacteristicList.TryGetValue(guid, out GattCharacteristic writerGatt);
            if (writerGatt != null)
            {
                byte[] data;
                string displayStr;

                if (_currentSendMode == CodeMode.ASCII)
                {
                    // ASCII 模式：直接发送字符串
                    data = Encoding.UTF8.GetBytes(buf);
                    displayStr = buf;
                }
                else
                {
                    // HEX 模式：将输入框中的文本按两位字符转成16进制数据
                    data = HexStringToBytes(buf, out displayStr);
                    if (data == null)
                    {
                        AppendLog("HEX 格式错误，请输入有效的十六进制数据（如：48 65 6C 6C 6F）", level: "W");
                        return -1;
                    }
                }

                // 记录发送的原始内容
                AppendLog($"TX ({_currentSendMode}): {displayStr}");
                if (_currentSendMode == CodeMode.ASCII)
                    RunLogger.Write($"TX [{_currentSendMode}] 原始HEX: {BitConverter.ToString(data).Replace('-', ' ')}");

                var result = writerGatt.WriteValueAsync(CryptographicBuffer.CreateFromByteArray(data)).Status;
                if (result != Windows.Foundation.AsyncStatus.Started)
                    return -1;

                return data.Length;
            }
            return -1;
        }

        /// <summary>
        /// 将十六进制字符串转换为字节数组
        /// 输入格式示例："48 65 6C 6C 6F" 或 "48656C6C6F"
        /// </summary>
        private byte[] HexStringToBytes(string hexString, out string displayStr)
        {
            try
            {
                // 移除非十六进制字符（空格、逗号、冒号、横杠等）
                string cleaned = "";
                foreach (char c in hexString)
                {
                    if (char.IsDigit(c) || (c >= 'A' && c <= 'F') || (c >= 'a' && c <= 'f'))
                        cleaned += c;
                }

                // 清理后长度必须为偶数
                if (cleaned.Length % 2 != 0)
                    throw new FormatException("HEX 字符串长度必须为偶数");

                byte[] result = new byte[cleaned.Length / 2];
                for (int i = 0; i < cleaned.Length; i += 2)
                {
                    result[i / 2] = Convert.ToByte(cleaned.Substring(i, 2), 16);
                }

                // 转换为可显示格式（如 "48 65 6C 6C 6F"）
                displayStr = BitConverter.ToString(result).Replace("-", " ");
                return result;
            }
            catch
            {
                displayStr = null;
                return null;
            }
        }


        private void textBox1_TextChanged(object sender, EventArgs e)
        {
        }
        private void textBox1_key(object sender, KeyPressEventArgs e)
        {

        }

        private void button_clear_Click_1(object sender, EventArgs e)
        {
            Log_textBox.Clear();
        }

        private void label2_Click_1(object sender, EventArgs e)
        {

        }

        private void comboBox_notify_SelectedIndexChanged(object sender, EventArgs e)
        {
            Notify();
        }

        private void textBox2_TextChanged(object sender, EventArgs e)
        {

        }

        private void button1_Click_1(object sender, EventArgs e)
        {

        }

        private bool _filterUpdating = false;

        /// <summary>
        /// 过滤框文本改变事件
        /// </summary>
        private void txtFilter_TextChanged(object sender, EventArgs e)
        {
            // 跳过自身修改触发的 TextChanged，避免光标跳转
            if (_filterUpdating) return;

            int selStart = txtFilter.SelectionStart;
            string rawText = txtFilter.Text;

            string text = rawText.ToUpper();
            string filtered = "";

            // 只保留有效的 MAC 地址字符（含分隔符）
            foreach (char c in text)
            {
                if (char.IsDigit(c) || 
                    (c >= 'A' && c <= 'F') || 
                    (c >= 'a' && c <= 'f') || 
                    c == ':' || c == '-' || c == ' ')
                {
                    filtered += c;
                }
            }

            // 自动格式化：每两个字符插入冒号
            filtered = FormatMacInput(filtered);

            // 如果有变化，更新文本框
            if (rawText != filtered)
            {
                _filterUpdating = true;

                // 统计原始光标前有多少个纯十六进制字符（不含分隔符）
                string rawBeforeCursor = rawText.Substring(0, Math.Min(selStart, rawText.Length));
                int hexCount = 0;
                foreach (char c in rawBeforeCursor)
                {
                    if (char.IsDigit(c) || (c >= 'A' && c <= 'F') || (c >= 'a' && c <= 'f'))
                        hexCount++;
                }

                // 在格式化后的文本中，数到相同数量的十六进制字符，光标定位到其后
                int pos = 0;
                int counted = 0;
                for (int i = 0; i < filtered.Length; i++)
                {
                    if (char.IsDigit(filtered[i]) || (filtered[i] >= 'A' && filtered[i] <= 'F'))
                    {
                        counted++;
                    }
                    // 当计数达到目标，定位到当前字符之后（包含紧跟的冒号）
                    if (counted == hexCount)
                    {
                        pos = i + 1;
                        break;
                    }
                }
                if (counted < hexCount)
                    pos = filtered.Length;

                txtFilter.Text = filtered;
                txtFilter.SelectionStart = pos;
                _filterUpdating = false;
            }

            ApplyFilterWithAutoSelect(txtFilter.Text);
        }

        private void ApplyFilterWithAutoSelect(string filterText)
        {
            ApplyFilter(filterText); // 先执行原有过滤逻辑

            // 确保在 UI 线程执行
            if (ComboBox_Mac.InvokeRequired)
            {
                ComboBox_Mac.BeginInvoke(new Action(() => ApplyFilterWithAutoSelect(filterText)));
                return;
            }

            // 如果过滤后列表不为空，自动选择第一个项
            if (ComboBox_Mac.Items.Count > 0)
            {
                ComboBox_Mac.SelectedIndex = 0; // 直接选中第一项
            }else
            {
                ComboBox_Mac.SelectedIndex = -1;
                ComboBox_Mac.Text= string.Empty;
            }
        }

        /// <summary>
        /// 格式化 MAC 输入（每两个字符插入冒号）
        /// </summary>
        private string FormatMacInput(string input)
        {
            // 移除所有分隔符
            string digits = input.Replace(":", "").Replace("-", "").Replace(" ", "");
            
            // 限制最大长度
            if (digits.Length > 12)
                digits = digits.Substring(0, 12);
            
            // 每两个字符插入冒号
            string result = "";
            for (int i = 0; i < digits.Length; i++)
            {
                if (i > 0 && i % 2 == 0)
                    result += ":";
                result += digits[i];
            }
            
            return result;
        }
        
        /// <summary>
        /// 清除过滤按钮点击事件
        /// </summary>
        private void btnClearFilter_Click(object sender, EventArgs e)
        {
            Log_textBox.Clear();
        }

        private void mainPanel_Paint(object sender, PaintEventArgs e)
        {

        }

        private void button1_Click_2(object sender, EventArgs e)
        {

        }

        private void button2_Click(object sender, EventArgs e)
        {
            Log_textBox.Clear();
        }

    }
}
