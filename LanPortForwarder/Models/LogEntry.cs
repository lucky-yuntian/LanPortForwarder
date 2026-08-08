using System;

namespace LanPortForwarder.Models
{
    public sealed class LogEntry
    {
        public DateTime Timestamp { get; set; }

        public string RuleName { get; set; }

        public string Level { get; set; }

        public string Message { get; set; }

        public string TimeText
        {
            get { return Timestamp.ToString("yyyy-MM-dd HH:mm:ss"); }
        }
    }
}
