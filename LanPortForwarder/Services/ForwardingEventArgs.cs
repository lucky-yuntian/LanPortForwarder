using System;
using LanPortForwarder.Models;

namespace LanPortForwarder.Services
{
    public sealed class ForwardingLogEventArgs : EventArgs
    {
        public ForwardingLogEventArgs(string level, string message)
        {
            Level = level;
            Message = message;
        }

        public string Level { get; private set; }

        public string Message { get; private set; }
    }

    public sealed class RuleSnapshotEventArgs : EventArgs
    {
        public RuleSnapshotEventArgs(Guid ruleId, RuleRuntimeSnapshot snapshot)
        {
            RuleId = ruleId;
            Snapshot = snapshot;
        }

        public Guid RuleId { get; private set; }

        public RuleRuntimeSnapshot Snapshot { get; private set; }
    }

    public sealed class RuleLogEventArgs : EventArgs
    {
        public RuleLogEventArgs(Guid ruleId, string ruleName, string level, string message)
        {
            RuleId = ruleId;
            RuleName = ruleName;
            Level = level;
            Message = message;
        }

        public Guid RuleId { get; private set; }

        public string RuleName { get; private set; }

        public string Level { get; private set; }

        public string Message { get; private set; }
    }
}
