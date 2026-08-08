using LanPortForwarder.Models;

namespace LanPortForwarder.ViewModels
{
    public sealed class RuleItemViewModel : ObservableObject
    {
        private ForwardRule _rule;
        private RuleRuntimeSnapshot _snapshot;

        public RuleItemViewModel(ForwardRule rule)
        {
            _rule = rule;
            _snapshot = RuleRuntimeSnapshot.Stopped();
        }

        public ForwardRule Rule
        {
            get { return _rule; }
        }

        public string Name { get { return _rule.Name; } }

        public string ProtocolText { get { return _rule.Protocol == ForwardProtocol.Tcp ? "TCP" : "UDP"; } }

        public int LocalPort { get { return _rule.LocalPort; } }

        public string TargetHost { get { return _rule.TargetHost; } }

        public int TargetPort { get { return _rule.TargetPort; } }

        public string EnabledText { get { return _rule.IsEnabled ? "是" : "否"; } }

        public string StatusText
        {
            get
            {
                switch (_snapshot.Status)
                {
                    case RuleRuntimeStatus.Starting: return "启动中";
                    case RuleRuntimeStatus.Running: return "运行中";
                    case RuleRuntimeStatus.Stopping: return "停止中";
                    case RuleRuntimeStatus.Failed: return "失败";
                    default: return "已停止";
                }
            }
        }

        public string ErrorMessage { get { return _snapshot.ErrorMessage; } }

        public int ActiveSessions { get { return _snapshot.ActiveSessions; } }

        public string BytesSentText { get { return FormatBytes(_snapshot.BytesSent); } }

        public string BytesReceivedText { get { return FormatBytes(_snapshot.BytesReceived); } }

        public bool IsRunning
        {
            get
            {
                return _snapshot.Status == RuleRuntimeStatus.Running ||
                       _snapshot.Status == RuleRuntimeStatus.Starting ||
                       _snapshot.Status == RuleRuntimeStatus.Stopping;
            }
        }

        public void ReplaceRule(ForwardRule rule)
        {
            _rule = rule;
            OnPropertyChanged(string.Empty);
        }

        public void UpdateSnapshot(RuleRuntimeSnapshot snapshot)
        {
            _snapshot = snapshot ?? RuleRuntimeSnapshot.Stopped();
            OnPropertyChanged(nameof(StatusText));
            OnPropertyChanged(nameof(ErrorMessage));
            OnPropertyChanged(nameof(ActiveSessions));
            OnPropertyChanged(nameof(BytesSentText));
            OnPropertyChanged(nameof(BytesReceivedText));
            OnPropertyChanged(nameof(IsRunning));
        }

        private static string FormatBytes(long bytes)
        {
            if (bytes < 1024)
            {
                return bytes + " B";
            }

            if (bytes < 1024L * 1024L)
            {
                return (bytes / 1024d).ToString("0.0") + " KB";
            }

            if (bytes < 1024L * 1024L * 1024L)
            {
                return (bytes / (1024d * 1024d)).ToString("0.0") + " MB";
            }

            return (bytes / (1024d * 1024d * 1024d)).ToString("0.0") + " GB";
        }
    }
}
