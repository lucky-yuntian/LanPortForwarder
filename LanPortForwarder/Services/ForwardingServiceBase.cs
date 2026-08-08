using System;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using LanPortForwarder.Models;

namespace LanPortForwarder.Services
{
    public abstract class ForwardingServiceBase : IForwardingService
    {
        private readonly object _stateLock = new object();
        private RuleRuntimeStatus _status = RuleRuntimeStatus.Stopped;
        private string _errorMessage;
        private int _activeSessions;
        private long _bytesSent;
        private long _bytesReceived;
        private bool _disposed;

        protected ForwardingServiceBase(ForwardRule rule)
        {
            Rule = rule.Clone();
        }

        public ForwardRule Rule { get; private set; }

        public RuleRuntimeSnapshot Snapshot
        {
            get
            {
                lock (_stateLock)
                {
                    return new RuleRuntimeSnapshot
                    {
                        Status = _status,
                        ErrorMessage = _errorMessage,
                        ActiveSessions = Volatile.Read(ref _activeSessions),
                        BytesSent = Interlocked.Read(ref _bytesSent),
                        BytesReceived = Interlocked.Read(ref _bytesReceived)
                    };
                }
            }
        }

        public event EventHandler SnapshotChanged;

        public event EventHandler<ForwardingLogEventArgs> LogCreated;

        public abstract Task StartAsync();

        public abstract Task StopAsync();

        protected void ResetStatistics()
        {
            Volatile.Write(ref _activeSessions, 0);
            Interlocked.Exchange(ref _bytesSent, 0);
            Interlocked.Exchange(ref _bytesReceived, 0);
            RaiseSnapshotChanged();
        }

        protected void SetStatus(RuleRuntimeStatus status, string errorMessage = null)
        {
            lock (_stateLock)
            {
                _status = status;
                _errorMessage = errorMessage;
            }

            RaiseSnapshotChanged();
        }

        protected void IncrementSessions()
        {
            Interlocked.Increment(ref _activeSessions);
            RaiseSnapshotChanged();
        }

        protected void DecrementSessions()
        {
            Interlocked.Decrement(ref _activeSessions);
            RaiseSnapshotChanged();
        }

        protected void AddSentBytes(int count)
        {
            Interlocked.Add(ref _bytesSent, count);
            RaiseSnapshotChanged();
        }

        protected void AddReceivedBytes(int count)
        {
            Interlocked.Add(ref _bytesReceived, count);
            RaiseSnapshotChanged();
        }

        protected void WriteLog(string level, string message)
        {
            var handler = LogCreated;
            if (handler != null)
            {
                handler(this, new ForwardingLogEventArgs(level, message));
            }
        }

        protected static async Task<IPAddress> ResolveIPv4Async(string host)
        {
            IPAddress literal;
            if (IPAddress.TryParse(host, out literal))
            {
                if (literal.AddressFamily != AddressFamily.InterNetwork)
                {
                    throw new InvalidOperationException("首版仅支持 IPv4 目标地址。");
                }

                return literal;
            }

            var addresses = await Dns.GetHostAddressesAsync(host).ConfigureAwait(false);
            foreach (var address in addresses)
            {
                if (address.AddressFamily == AddressFamily.InterNetwork)
                {
                    return address;
                }
            }

            throw new InvalidOperationException("目标主机没有可用的 IPv4 地址。");
        }

        protected void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(GetType().Name);
            }
        }

        private void RaiseSnapshotChanged()
        {
            var handler = SnapshotChanged;
            if (handler != null)
            {
                handler(this, EventArgs.Empty);
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            DisposeCore();
        }

        protected abstract void DisposeCore();
    }
}
