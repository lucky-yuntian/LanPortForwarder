using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using LanPortForwarder.Models;

namespace LanPortForwarder.Services
{
    public sealed class ForwardingManager : IDisposable
    {
        private readonly object _syncRoot = new object();
        private readonly Dictionary<Guid, IForwardingService> _services = new Dictionary<Guid, IForwardingService>();
        private bool _disposed;

        public event EventHandler<RuleSnapshotEventArgs> SnapshotChanged;

        public event EventHandler<RuleLogEventArgs> LogCreated;

        public async Task StartAsync(ForwardRule rule)
        {
            ThrowIfDisposed();
            IForwardingService previous;
            lock (_syncRoot)
            {
                _services.TryGetValue(rule.Id, out previous);
            }

            if (previous != null)
            {
                await StopAsync(rule.Id).ConfigureAwait(false);
            }

            var service = CreateService(rule);
            service.SnapshotChanged += ServiceOnSnapshotChanged;
            service.LogCreated += ServiceOnLogCreated;
            lock (_syncRoot)
            {
                _services[rule.Id] = service;
            }

            await service.StartAsync().ConfigureAwait(false);
        }

        public async Task StopAsync(Guid ruleId)
        {
            IForwardingService service;
            lock (_syncRoot)
            {
                _services.TryGetValue(ruleId, out service);
            }

            if (service == null)
            {
                RaiseSnapshot(ruleId, RuleRuntimeSnapshot.Stopped());
                return;
            }

            await service.StopAsync().ConfigureAwait(false);
            lock (_syncRoot)
            {
                IForwardingService current;
                if (_services.TryGetValue(ruleId, out current) && ReferenceEquals(current, service))
                {
                    _services.Remove(ruleId);
                }
            }

            service.SnapshotChanged -= ServiceOnSnapshotChanged;
            service.LogCreated -= ServiceOnLogCreated;
            service.Dispose();
        }

        public RuleRuntimeSnapshot GetSnapshot(Guid ruleId)
        {
            lock (_syncRoot)
            {
                IForwardingService service;
                return _services.TryGetValue(ruleId, out service)
                    ? service.Snapshot
                    : RuleRuntimeSnapshot.Stopped();
            }
        }

        public async Task ShutdownAsync()
        {
            Guid[] ruleIds;
            lock (_syncRoot)
            {
                ruleIds = _services.Keys.ToArray();
            }

            foreach (var ruleId in ruleIds)
            {
                await StopAsync(ruleId).ConfigureAwait(false);
            }
        }

        private static IForwardingService CreateService(ForwardRule rule)
        {
            return rule.Protocol == ForwardProtocol.Tcp
                ? (IForwardingService)new TcpForwardingService(rule)
                : new UdpForwardingService(rule);
        }

        private void ServiceOnSnapshotChanged(object sender, EventArgs e)
        {
            var service = (IForwardingService)sender;
            RaiseSnapshot(service.Rule.Id, service.Snapshot);
        }

        private void ServiceOnLogCreated(object sender, ForwardingLogEventArgs e)
        {
            var service = (IForwardingService)sender;
            var handler = LogCreated;
            if (handler != null)
            {
                handler(this, new RuleLogEventArgs(service.Rule.Id, service.Rule.Name, e.Level, e.Message));
            }
        }

        private void RaiseSnapshot(Guid ruleId, RuleRuntimeSnapshot snapshot)
        {
            var handler = SnapshotChanged;
            if (handler != null)
            {
                handler(this, new RuleSnapshotEventArgs(ruleId, snapshot));
            }
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(GetType().Name);
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            lock (_syncRoot)
            {
                foreach (var service in _services.Values)
                {
                    service.Dispose();
                }

                _services.Clear();
            }
        }
    }
}
