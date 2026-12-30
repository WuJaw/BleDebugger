using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;

namespace BleDebugger
{
    /// <summary>
    /// 程序启动时打开会话日志并逐条写入。
    ///
    /// 双通道：
    ///   session 日志 —— 全局事件（启动/扫描/异常/未连接操作），一天一个目录，
    ///                    logs/yyyy-MM-dd/session_HHmmss.log
    ///   conn 日志   —— 仅连接成功后建立，记录该次连接的完整数据流，
    ///                    logs/yyyy-MM-dd/conn_设备名_MAC_日期_时间_序号[_pN].log
    ///                    超过 10MB 自动分片 _p2/_p3；断连即停止写入。
    ///
    /// 一切写入失败都被吞掉，绝不影响主程序。UTF-8 无 BOM，运行时可删除/取走。
    /// </summary>
    public static class RunLogger
    {
        private static readonly object _lock = new object();
        private static bool _ready;
        private static int _pid;
        private static bool _cli;
        private static string _dayDir;
        private static DateTime _lastExistCheck = DateTime.MinValue;
        private const double EXIST_CHECK_INTERVAL_SEC = 1.0;

        // ---- session 通道 ----
        private static string _sessionPath;
        private static StreamWriter _sessionWriter;

        // ---- conn 通道 ----
        private static string _connPath;       // 当前分片路径
        private static string _connBase;       // 不含分片后缀的基础名（含目录）
        private static StreamWriter _connWriter;
        private static int _connPart;          // 当前分片号（1 起）
        private static int _connSeq;           // 同设备同天的连接序号
        private static string _connKey;        // 序号计数键：MAC@日期
        private static readonly Dictionary<string, int> _seqMap = new Dictionary<string, int>();
        private const long MAX_CONN_BYTES = 10L * 1024 * 1024;   // 10MB 分片阈值

        /// <summary>session 日志完整路径</summary>
        public static string CurrentPath
        {
            get { lock (_lock) { return _ready ? _sessionPath : null; } }
        }

        /// <summary>当前连接日志完整路径（未连接时为 null）</summary>
        public static string ConnectionPath
        {
            get { lock (_lock) { return _connWriter != null ? _connPath : null; } }
        }

        /// <summary>程序启动时调用一次；重复调用无副作用。</summary>
        public static void Init(bool cli = false)
        {
            lock (_lock)
            {
                if (_ready) return;
                try
                {
                    _pid = Process.GetCurrentProcess().Id;
                    _cli = cli;
                    string baseDir = AppDomain.CurrentDomain.BaseDirectory;
                    _dayDir = Path.Combine(baseDir, "logs", DateTime.Now.ToString("yyyy-MM-dd"));
                    Directory.CreateDirectory(_dayDir);
                    string stamp = DateTime.Now.ToString("HHmmss");
                    string session = _cli ? $"cli_session_{stamp}_{_pid}.log" : $"session_{stamp}.log";
                    _sessionPath = Path.Combine(_dayDir, session);
                    OpenSession();
                    _ready = true;
                    _lastExistCheck = DateTime.Now;
                    SessionRaw("===== 程序启动 PID=" + _pid + " 日期=" + DateTime.Now.ToString("yyyy-MM-dd") + " =====");
                    try
                    {
                        var asm = Assembly.GetEntryAssembly();
                        string ver = asm == null ? "?" : asm.GetName().Version.ToString();
                        SessionRaw("环境: " + Environment.OSVersion.VersionString +
                                   (Environment.Is64BitProcess ? " x64" : " x86") +
                                   " | .NET " + Environment.Version + " | App " + ver +
                                   " | " + baseDir);
                    }
                    catch { }
                }
                catch
                {
                    _ready = false;
                }
            }
        }

        /// <summary>连接成功后调用：建立该连接的独立日志文件。重复调用会先关闭上一条。</summary>
        /// <param name="devName">设备名称（可空）</param>
        /// <param name="mac">MAC 地址，形如 AA:BB:CC:DD:EE:FF</param>
        public static void BeginConnection(string devName, string mac)
        {
            lock (_lock)
            {
                if (!_ready) return;
                try
                {
                    EndConnectionNoLock();
                    DateTime now = DateTime.Now;
                    string macNoSep = SanitizeMac(mac);
                    string safeName = SanitizeName(devName, macNoSep);

                    string key = macNoSep + "@" + now.ToString("yyyy-MM-dd");
                    _connSeq = _seqMap.ContainsKey(key) ? _seqMap[key] + 1 : 1;
                    _seqMap[key] = _connSeq;
                    _connKey = key;

                    string stamp = now.ToString("yyyyMMdd_HHmmss");
                    string file = string.Format("conn_{0}_{1}_{2}_{3:00}.log",
                                                safeName, macNoSep, stamp, _connSeq);
                    if (_cli) file = $"cli_{Path.GetFileNameWithoutExtension(file)}_{_pid}.log";
                    _connBase = Path.Combine(_dayDir, Path.GetFileNameWithoutExtension(file));
                    _connPart = 1;
                    _connPath = _connBase + ".log";
                    OpenConn(_connPath);

                    ConnRaw("===== 连接开始: " + safeName + " | " + macNoSep +
                            " | " + now.ToString("yyyy-MM-dd HH:mm:ss") + " | 序号 " + _connSeq + " =====");
                    _lastExistCheck = now;
                }
                catch { }
            }
        }

        /// <summary>断开连接时调用：写结束标记并关闭 conn 通道。</summary>
        public static void EndConnection()
        {
            lock (_lock) { EndConnectionNoLock(); }
        }

        public static void RecordConnectionResult(string mac, bool connected, string detail)
        {
            lock (_lock)
            {
                if (!_ready) return;
                try
                {
                    var now = DateTime.Now;
                    var directory = Path.Combine(AppContext.BaseDirectory, "logs", now.ToString("yyyy-MM-dd"));
                    Directory.CreateDirectory(directory);
                    var result = connected ? "success" : "failed";
                    var file = Path.Combine(directory, (_cli ? "cli_" : "gui_") + $"connection_{result}.log");
                    string line = $"[{now:yyyy-MM-dd HH:mm:ss.fff}] PID={_pid} MAC={SanitizeMac(mac)} {detail}";
                    File.AppendAllText(file, line.Replace('\r', ' ').Replace('\n', ' ') + Environment.NewLine,
                        new UTF8Encoding(false));
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        private static void EndConnectionNoLock()
        {
            if (_connWriter == null) return;
            try { _connWriter.WriteLine("[----] [I] ===== 连接结束 ====="); } catch { }
            try { _connWriter.Flush(); _connWriter.Dispose(); } catch { }
            _connWriter = null;
            _connPath = null;
            _connBase = null;
            _connKey = null;
        }

        /// <summary>写一行 INFO（兼容旧调用点）。会话日志 + 连接日志双写。</summary>
        public static void Write(string line) { WriteLevel("I", line); }

        /// <summary>写 INFO 级别。</summary>
        public static void Info(string line) { WriteLevel("I", line); }

        /// <summary>写 WARN 级别。</summary>
        public static void Warn(string line) { WriteLevel("W", line); }

        /// <summary>写 ERROR 级别。</summary>
        public static void Error(string line) { WriteLevel("E", line); }

        /// <summary>写异常（含类型与堆栈），标记为 FATAL。</summary>
        public static void Exception(string context, Exception ex)
        {
            WriteLevel("F", "!! " + context + " | " + (ex == null ? "null" : ex.ToString()));
        }

        private static void WriteLevel(string level, string line)
        {
            if (line == null) return;
            try
            {
                string clean = line;
                if (clean.IndexOf('\r') >= 0 || clean.IndexOf('\n') >= 0)
                    clean = clean.Replace("\r", " ").Replace("\n", " ");
                string text = "[" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + "] [" +
                              level + "] " + clean;
                SessionRaw(text);
                ConnRaw(text);   // 未连接时 ConnRaw 内部直接返回
            }
            catch { }
        }

        /// <summary>程序退出时调用：关闭所有通道。</summary>
        public static void Shutdown()
        {
            Write("===== 程序退出 =====");
            lock (_lock)
            {
                EndConnectionNoLock();
                if (_sessionWriter != null)
                {
                    try { _sessionWriter.Flush(); _sessionWriter.Dispose(); } catch { }
                    _sessionWriter = null;
                }
                _ready = false;
            }
        }

        // ==================== 底层写入 ====================

        private static void OpenSession()
        {
            var fs = new FileStream(_sessionPath, FileMode.Create, FileAccess.Write,
                                    FileShare.ReadWrite | FileShare.Delete);
            _sessionWriter = new StreamWriter(fs, new UTF8Encoding(false));
            _sessionWriter.AutoFlush = true;
        }

        private static void OpenConn(string path)
        {
            var fs = new FileStream(path, FileMode.Create, FileAccess.Write,
                                    FileShare.ReadWrite | FileShare.Delete);
            _connWriter = new StreamWriter(fs, new UTF8Encoding(false));
            _connWriter.AutoFlush = true;
        }

        /// <summary>session 通道写入（含删除检测与重建）</summary>
        private static void SessionRaw(string text)
        {
            lock (_lock)
            {
                if (!_ready || _sessionWriter == null) return;
                try
                {
                    CheckSessionExist();
                    _sessionWriter.WriteLine(text);
                }
                catch
                {
                    try
                    {
                        ReopenSession();
                        _sessionWriter.WriteLine(text);
                    }
                    catch { }
                }
            }
        }

        /// <summary>conn 通道写入（含分片、删除检测与重建）；未连接时直接返回。</summary>
        private static void ConnRaw(string text)
        {
            lock (_lock)
            {
                if (!_ready || _connWriter == null || _connPath == null) return;
                try
                {
                    // 10MB 分片
                    var fs = _connWriter.BaseStream as FileStream;
                    if (fs != null && fs.Length + Encoding.UTF8.GetByteCount(text) + 2 >= MAX_CONN_BYTES)
                    {
                        RollConnPart();
                    }
                    _connWriter.WriteLine(text);
                }
                catch
                {
                    try
                    {
                        ReopenConn();
                        _connWriter.WriteLine(text);
                    }
                    catch { }
                }
            }
        }

        private static void CheckSessionExist()
        {
            DateTime now = DateTime.Now;
            if ((now - _lastExistCheck).TotalSeconds < EXIST_CHECK_INTERVAL_SEC) return;
            _lastExistCheck = now;
            if (!File.Exists(_sessionPath)) ReopenSession();
        }

        private static void ReopenSession()
        {
            try { _sessionWriter.Dispose(); } catch { }
            OpenSession();
        }

        private static void ReopenConn()
        {
            try { _connWriter.Dispose(); } catch { }
            OpenConn(_connPath);
        }

        /// <summary>切到下一分片 _pN，写分片标记。</summary>
        private static void RollConnPart()
        {
            try { _connWriter.Flush(); _connWriter.Dispose(); } catch { }
            _connPart++;
            _connPath = string.Format("{0}_p{1}.log", _connBase, _connPart);
            OpenConn(_connPath);
            _connWriter.WriteLine("===== 日志分片 p" + _connPart + "（10MB 滚动） =====");
        }

        // ==================== 文件名清洗 ====================

        /// <summary>MAC 去分隔符并大写：AA:BB:CC:DD:EE:FF → AABBCCDDEEFF</summary>
        private static string SanitizeMac(string mac)
        {
            if (string.IsNullOrEmpty(mac)) return "UNKNOWNMAC";
            char[] sep = { ':', '-', ' ', '\r', '\n' };
            var sb = new StringBuilder();
            foreach (char c in mac)
                if (Array.IndexOf(sep, c) < 0 && c != '\0') sb.Append(char.ToUpperInvariant(c));
            string s = sb.ToString();
            return s.Length == 0 ? "UNKNOWNMAC" : s;
        }

        /// <summary>设备名清洗：去非法字符、控制字符，空值用 MAC 兜底，截断 32 字符。</summary>
        private static string SanitizeName(string name, string fallbackMac)
        {
            if (string.IsNullOrEmpty(name)) return fallbackMac;
            char[] invalid = Path.GetInvalidFileNameChars();
            var sb = new StringBuilder();
            foreach (char c in name)
            {
                if (Array.IndexOf(invalid, c) >= 0 || char.IsControl(c) || c == '　') sb.Append('_');
                else sb.Append(c);
            }
            string s = sb.ToString().Trim('_', ' ', '.');
            if (s.Length == 0) return fallbackMac;
            if (s.Length > 32) s = s.Substring(0, 32);
            return s;
        }
    }
}
