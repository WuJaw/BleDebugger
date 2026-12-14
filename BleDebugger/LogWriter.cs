using log4net;
using log4net.Config;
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

        public static void Init(string filename)
        {
            if (logger == null)
            {
                var repository = LogManager.CreateRepository("Iot.Web");
                //指定配置文件
                string configPath = Path.Combine(AppContext.BaseDirectory, "log4net.config");

                // 加载原始配置文件到内存
                var xmlDoc = new XmlDocument();
                xmlDoc.Load(configPath);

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

        }

        private static string FormartLog(string throwMsg, Exception ex)
        {
            return string.Format("【自定义内容】：{0} \r\n【异常类型】：{1} \r\n【异常信息】：{2} \r\n【堆栈调用】：{3}", new object[] { throwMsg, ex.GetType().Name, ex.Message, ex.StackTrace });
        }
    }
}
