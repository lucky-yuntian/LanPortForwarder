namespace LanPortForwarder.Models
{
    public sealed class RuleRuntimeSnapshot
    {
        public RuleRuntimeStatus Status { get; set; }

        public string ErrorMessage { get; set; }

        public int ActiveSessions { get; set; }

        public long BytesSent { get; set; }

        public long BytesReceived { get; set; }

        public static RuleRuntimeSnapshot Stopped()
        {
            return new RuleRuntimeSnapshot { Status = RuleRuntimeStatus.Stopped };
        }
    }
}
