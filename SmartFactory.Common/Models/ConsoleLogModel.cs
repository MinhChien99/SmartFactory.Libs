using System;

namespace SmartFactory.Models
{
    public enum ConsoleLogLevel
    {
        Debug,
        Info,
        Success,
        Warning,
        Error,
        All
    }

    public class ConsoleLogModel
    {
        public DateTime Time { get; set; }

        public ConsoleLogLevel Level { get; set; }

        public string Message { get; set; }

        public string LevelText
        {
            get
            {
                switch (Level)
                {
                    case ConsoleLogLevel.Debug:
                        return "DEBUG";
                    case ConsoleLogLevel.Info:
                        return "INFO";
                    case ConsoleLogLevel.Success:
                        return "SUCCESS";
                    case ConsoleLogLevel.Warning:
                        return "WARNING";
                    case ConsoleLogLevel.Error:
                        return "ERROR";
                    default:
                        return "UNKNOWN";
                }
            }
        }
    }
}
