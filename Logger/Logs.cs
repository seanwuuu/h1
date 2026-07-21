using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Logger
{
    public static class Logs
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        public static void Logtrace(string message)
        {
            logger.Trace(message);
        }

        public static void LogWarning(string message)
        {
            logger.Warn(message);
        }

        public static void LogError(string message)
        {
            logger.Error(message);
        }

      

        public static void LogFatal(string message)
        {
            logger.Fatal(message);
        }

        public static void LogInfo(string message)
        {
            logger.Info(message);
        }

        public static void LogError(Exception ex)
        {
            logger.Error(ex.Message+ex.StackTrace);
        }
    }

}
