using log4net;
using log4net.Config;
using log4net.Repository;
using System;
using System.IO;
using System.Xml;

namespace WindowsFormsApp1
{
    /// <summary>
    /// 物联网引擎日志辅助类
    /// </summary>
    public static class LogWriter
    {
        private static ILog logger;
        private const string RepositoryName = "Iot.Web";
        private const string EmbeddedConfigName = "log4net.config";

        static LogWriter()
        {
        }
        /// <summary>
        /// 一般信息
        /// </summary>
        /// <param name="message"></param>
        /// <param name="exception"></param>
        public static void Info(string message, Exception exception = null)
        {
            if(logger!=null)
            if (logger.IsInfoEnabled)
            {
                if (exception == null)
                    logger.Info(message);
                else
                    logger.Info(FormartLog(message, exception));
            }
        }

        /// <summary>
        /// 初始化 log4net 日志。
        /// 幂等：仓库已存在时复用，不会重复 CreateRepository。
        /// 优先读 exe 同级目录 log4net.config，缺失时回退程序集内嵌资源（单文件发布兜底）。
        /// 初始化失败不影响主流程（TX/RX 由 RunLogger 独立记录）。
        /// </summary>
        public static void Init(string filename)
        {
            if (logger != null)
            {
                return;
            }

            try
            {
                ILoggerRepository repository = LogManager.GetRepository(RepositoryName);
                if (repository == null)
                {
                    repository = LogManager.CreateRepository(RepositoryName);
                }

                // 加载原始配置文件到内存
                var xmlDoc = new XmlDocument();
                string configPath = Path.Combine(AppContext.BaseDirectory, EmbeddedConfigName);
                if (File.Exists(configPath))
                {
                    xmlDoc.Load(configPath);
                }
                else
                {
                    using (Stream stream = typeof(LogWriter).Assembly.GetManifestResourceStream(EmbeddedConfigName))
                    {
                        if (stream == null)
                        {
                            throw new FileNotFoundException("未找到 log4net.config（同级目录与内嵌资源均缺失）", configPath);
                        }
                        xmlDoc.Load(stream);
                    }
                }

                // 修改 XML 内容
                var fileNode = xmlDoc.SelectSingleNode("//file");
                if (fileNode != null && fileNode.Attributes != null)
                {
                    var valueAttribute = fileNode.Attributes["value"];
                    if (valueAttribute != null)
                    {
                        valueAttribute.Value = $"Log/{filename}/"; // 修改为你的目标路径
                    }
                }

                // 将修改后的 XML 内容转换为 Stream
                using (var memoryStream = new MemoryStream())
                {
                    xmlDoc.Save(memoryStream);
                    memoryStream.Position = 0; // 重置流的位置

                    // 使用内存中的 XML 配置 log4net
                    XmlConfigurator.Configure(repository, memoryStream);
                }
                logger = LogManager.GetLogger(repository.Name, "RollingLogFileAppender");
            }
            catch (Exception ex)
            {
                // 日志初始化失败不得打断连接主流程（TX/RX 由 RunLogger 独立记录）
                BleDebugger.RunLogger.Error("LogWriter.Init 失败: " + ex.Message);
                logger = null;
            }
        }

        private static string FormartLog(string throwMsg, Exception ex)
        {
            return string.Format("【自定义内容】：{0} \r\n【异常类型】：{1} \r\n【异常信息】：{2} \r\n【堆栈调用】：{3}", new object[] { throwMsg, ex.GetType().Name, ex.Message, ex.StackTrace });
        }
    }
}
