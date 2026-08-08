using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Threading;
using LanPortForwarder.Infrastructure;
using LanPortForwarder.Models;
using LanPortForwarder.Services;

namespace LanPortForwarder.ViewModels
{
    public sealed class MainViewModel : ObservableObject, IDisposable
    {
        private const int MaximumLogCount = 500;
        private readonly IRuleRepository _repository;
        private readonly ForwardingManager _manager;
        private readonly Dispatcher _dispatcher;
        private bool _initialized;

        public MainViewModel(IRuleRepository repository, ForwardingManager manager, Dispatcher dispatcher)
        {
            _repository = repository;
            _manager = manager;
            _dispatcher = dispatcher;
            Rules = new ObservableCollection<RuleItemViewModel>();
            Logs = new ObservableCollection<LogEntry>();
            _manager.SnapshotChanged += ManagerOnSnapshotChanged;
            _manager.LogCreated += ManagerOnLogCreated;
        }

        public ObservableCollection<RuleItemViewModel> Rules { get; private set; }

        public ObservableCollection<LogEntry> Logs { get; private set; }

        public async Task InitializeAsync()
        {
            if (_initialized)
            {
                return;
            }

            _initialized = true;
            try
            {
                foreach (var rule in _repository.Load())
                {
                    Rules.Add(new RuleItemViewModel(rule));
                }
            }
            catch (Exception ex)
            {
                AddLog(string.Empty, "错误", "读取配置失败，将以空规则列表启动：" + ex.Message);
            }

            foreach (var item in Rules.Where(rule => rule.Rule.IsEnabled).ToArray())
            {
                await _manager.StartAsync(item.Rule).ConfigureAwait(true);
            }
        }

        public async Task AddRuleAsync(ForwardRule rule)
        {
            var error = RuleValidator.Validate(rule, Rules.Select(existing => existing.Rule));
            if (error != null)
            {
                throw new InvalidOperationException(error);
            }

            if (rule.Id == Guid.Empty)
            {
                rule.Id = Guid.NewGuid();
            }

            var item = new RuleItemViewModel(rule);
            Rules.Add(item);
            SaveRules();
            if (rule.IsEnabled)
            {
                await _manager.StartAsync(rule).ConfigureAwait(true);
            }
        }

        public async Task UpdateRuleAsync(RuleItemViewModel item, ForwardRule rule)
        {
            var error = RuleValidator.Validate(rule, Rules.Select(current => current.Rule));
            if (error != null)
            {
                throw new InvalidOperationException(error);
            }

            await _manager.StopAsync(item.Rule.Id).ConfigureAwait(true);
            item.ReplaceRule(rule);
            SaveRules();
            if (rule.IsEnabled)
            {
                await _manager.StartAsync(rule).ConfigureAwait(true);
            }
        }

        public async Task DeleteRuleAsync(RuleItemViewModel item)
        {
            await _manager.StopAsync(item.Rule.Id).ConfigureAwait(true);
            Rules.Remove(item);
            SaveRules();
            AddLog(item.Name, "信息", "规则已删除。");
        }

        public async Task StartRuleAsync(RuleItemViewModel item)
        {
            item.Rule.IsEnabled = true;
            item.ReplaceRule(item.Rule);
            SaveRules();
            await _manager.StartAsync(item.Rule).ConfigureAwait(true);
        }

        public async Task StopRuleAsync(RuleItemViewModel item)
        {
            await _manager.StopAsync(item.Rule.Id).ConfigureAwait(true);
            item.Rule.IsEnabled = false;
            item.ReplaceRule(item.Rule);
            SaveRules();
        }

        public async Task ShutdownAsync()
        {
            await _manager.ShutdownAsync().ConfigureAwait(true);
        }

        private void SaveRules()
        {
            _repository.Save(Rules.Select(item => item.Rule));
        }

        private void ManagerOnSnapshotChanged(object sender, RuleSnapshotEventArgs e)
        {
            _dispatcher.BeginInvoke(new Action(() =>
            {
                var item = Rules.FirstOrDefault(rule => rule.Rule.Id == e.RuleId);
                if (item != null)
                {
                    item.UpdateSnapshot(e.Snapshot);
                }
            }));
        }

        private void ManagerOnLogCreated(object sender, RuleLogEventArgs e)
        {
            _dispatcher.BeginInvoke(new Action(() => AddLog(e.RuleName, e.Level, e.Message)));
        }

        private void AddLog(string ruleName, string level, string message)
        {
            Logs.Insert(0, new LogEntry
            {
                Timestamp = DateTime.Now,
                RuleName = ruleName,
                Level = level,
                Message = message
            });

            while (Logs.Count > MaximumLogCount)
            {
                Logs.RemoveAt(Logs.Count - 1);
            }
        }

        public void Dispose()
        {
            _manager.SnapshotChanged -= ManagerOnSnapshotChanged;
            _manager.LogCreated -= ManagerOnLogCreated;
            _manager.Dispose();
        }
    }
}
