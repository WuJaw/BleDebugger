using System;
using System.IO;
using System.Windows.Forms;
using BlueTooth_Connection;

namespace BleDebugger
{
    internal static class Program
    {
        /// <summary>
        /// 软件版本号：从程序集 InformationalVersion 读取（源自 csproj 的 Version），
        /// 单一真相源——以后只改 csproj 的 Version 即可，界面和日志自动同步。
        /// </summary>
        public static readonly string AppVersion = ReadAppVersion();

        private static string ReadAppVersion()
        {
            try
            {
                var v = typeof(Program).Assembly
                    .GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
                    as System.Reflection.AssemblyInformationalVersionAttribute[];
                if (v != null && v.Length > 0 && !string.IsNullOrEmpty(v[0].InformationalVersion))
                {
                    string s = v[0].InformationalVersion;
                    int plus = s.IndexOf('+');   // 去掉可能存在的 git hash 后缀
                    return plus > 0 ? s.Substring(0, plus) : s;
                }
            }
            catch { }
            return "unknown";
        }

        /// <summary>
        /// 应用程序的主入口点。
        /// </summary>
        [STAThread]
        static void Main()
        {
            // 启动时创建会话日志，存放在 logs 日期目录下。
            RunLogger.Init();

            // 全局未捕获异常兜底：避免 ValueChanged 回调中
            // 的未处理异常直接让整个进程崩溃而无任何提示。
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);

            Application.ThreadException += (sender, e) =>
            {
                LogFatal("UI 线程未处理异常", e.Exception);
                MessageBox.Show(
                    "捕获到 UI 线程异常：\n" + (e.Exception?.Message ?? "未知错误") +
                    "\n\n程序已尝试继续运行，详细错误见 logs/error.log。",
                    "未捕获异常", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            };

            AppDomain.CurrentDomain.UnhandledException += (sender, e) =>
            {
                var ex = e.ExceptionObject as Exception;
                LogFatal("全局未处理异常", ex);
                // 非 UI 线程异常，仍尽量用 MessageBox 提示（进程可能已不稳定）
                try
                {
                    MessageBox.Show(
                        "捕获到致命异常：\n" + (ex?.Message ?? "未知错误") +
                        "\n\n程序可能已处于不稳定状态，建议保存工作后重启。详细错误见 logs/error.log。",
                        "致命异常", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                catch { }
            };

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try
            {
                Application.Run(new ConnectionFrm());
            }
            finally
            {
                RunLogger.Shutdown();
            }
        }

        /// <summary>
        /// 将致命异常写入 logs/error.log（不依赖 UI 线程）
        /// </summary>
        private static void LogFatal(string context, Exception ex)
        {
            RunLogger.Exception(context, ex);
            try
            {
                string logDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logs");
                Directory.CreateDirectory(logDir);
                string path = Path.Combine(logDir, "error.log");
                var sb = new System.Text.StringBuilder();
                sb.AppendLine("========== " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + " ==========");
                sb.AppendLine("上下文: " + context);
                sb.AppendLine("异常: " + (ex?.ToString() ?? "null"));
                sb.AppendLine();
                File.AppendAllText(path, sb.ToString());
            }
            catch { }
        }
    }
}
