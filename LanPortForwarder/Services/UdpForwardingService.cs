using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using LanPortForwarder.Models;

namespace LanPortForwarder.Services
{
    public sealed class UdpForwardingService : ForwardingServiceBase
    {
        private static readonly TimeSpan SessionTimeout = TimeSpan.FromSeconds(60);
        private readonly SemaphoreSlim _lifecycleGate = new SemaphoreSlim(1, 1);
        private readonly SemaphoreSlim _listenerSendGate = new SemaphoreSlim(1, 1);
        private readonly object _sessionLock = new object();
        private readonly Dictionary<string, UdpSession> _sessions = new Dictionary<string, UdpSession>();
        private CancellationTokenSource _cancellation;
        private UdpClient _listener;
        private Task _receiveTask;
        private Task _cleanupTask;
        private IPAddress _targetAddress;

        public UdpForwardingService(ForwardRule rule)
            : base(rule)
        {
        }

        public override async Task StartAsync()
        {
            await _lifecycleGate.WaitAsync().ConfigureAwait(false);
            try
            {
                ThrowIfDisposed();
                if (Snapshot.Status == RuleRuntimeStatus.Running || Snapshot.Status == RuleRuntimeStatus.Starting)
                {
                    return;
                }

                ResetStatistics();
                SetStatus(RuleRuntimeStatus.Starting);
                try
                {
                    _targetAddress = await ResolveIPv4Async(Rule.TargetHost).ConfigureAwait(false);
                    _cancellation = new CancellationTokenSource();
                    _listener = new UdpClient(new IPEndPoint(IPAddress.Any, Rule.LocalPort));
                    SetStatus(RuleRuntimeStatus.Running);
                    WriteLog("信息", "UDP 监听已启动，目标 " + _targetAddress + ":" + Rule.TargetPort + "。");
                    _receiveTask = ReceiveLoopAsync(_cancellation.Token);
                    _cleanupTask = CleanupLoopAsync(_cancellation.Token);
                }
                catch (Exception ex)
                {
                    CloseListener();
                    SetStatus(RuleRuntimeStatus.Failed, ex.Message);
                    WriteLog("错误", "UDP 规则启动失败：" + ex.Message);
                }
            }
            finally
            {
                _lifecycleGate.Release();
            }
        }

        public override async Task StopAsync()
        {
            await _lifecycleGate.WaitAsync().ConfigureAwait(false);
            try
            {
                if (Snapshot.Status == RuleRuntimeStatus.Stopped)
                {
                    return;
                }

                SetStatus(RuleRuntimeStatus.Stopping);
                if (_cancellation != null)
                {
                    _cancellation.Cancel();
                }

                CloseListener();
                UdpSession[] sessions;
                lock (_sessionLock)
                {
                    sessions = _sessions.Values.ToArray();
                    _sessions.Clear();
                }

                foreach (var session in sessions)
                {
                    session.Close();
                    DecrementSessions();
                }

                await IgnoreFailuresAsync(_receiveTask).ConfigureAwait(false);
                await IgnoreFailuresAsync(_cleanupTask).ConfigureAwait(false);
                await IgnoreFailuresAsync(Task.WhenAll(sessions.Select(item => item.ResponseTask).Where(item => item != null))).ConfigureAwait(false);

                if (_cancellation != null)
                {
                    _cancellation.Dispose();
                    _cancellation = null;
                }

                SetStatus(RuleRuntimeStatus.Stopped);
                WriteLog("信息", "UDP 监听已停止。");
            }
            finally
            {
                _lifecycleGate.Release();
            }
        }

        private async Task ReceiveLoopAsync(CancellationToken cancellationToken)
        {
            try
            {
                while (!cancellationToken.IsCancellationRequested)
                {
                    var datagram = await _listener.ReceiveAsync().ConfigureAwait(false);
                    var session = GetOrCreateSession(datagram.RemoteEndPoint, cancellationToken);
                    session.Touch();
                    await session.Target.SendAsync(datagram.Buffer, datagram.Buffer.Length).ConfigureAwait(false);
                    AddSentBytes(datagram.Buffer.Length);
                }
            }
            catch (ObjectDisposedException)
            {
                // 停止服务时关闭监听套接字，用于解除 ReceiveAsync 阻塞。
            }
            catch (SocketException ex)
            {
                if (!cancellationToken.IsCancellationRequested)
                {
                    SetStatus(RuleRuntimeStatus.Failed, ex.Message);
                    WriteLog("错误", "UDP 接收失败：" + ex.Message);
                }
            }
        }

        private UdpSession GetOrCreateSession(IPEndPoint clientEndPoint, CancellationToken cancellationToken)
        {
            var key = clientEndPoint.Address + ":" + clientEndPoint.Port;
            lock (_sessionLock)
            {
                UdpSession existing;
                if (_sessions.TryGetValue(key, out existing))
                {
                    return existing;
                }

                var target = new UdpClient(AddressFamily.InterNetwork);
                target.Connect(_targetAddress, Rule.TargetPort);
                var session = new UdpSession(key, clientEndPoint, target);
                _sessions.Add(key, session);
                IncrementSessions();
                session.ResponseTask = ResponseLoopAsync(session, cancellationToken);
                return session;
            }
        }

        private async Task ResponseLoopAsync(UdpSession session, CancellationToken cancellationToken)
        {
            try
            {
                while (!cancellationToken.IsCancellationRequested)
                {
                    var datagram = await session.Target.ReceiveAsync().ConfigureAwait(false);
                    session.Touch();
                    await _listenerSendGate.WaitAsync(cancellationToken).ConfigureAwait(false);
                    try
                    {
                        if (_listener != null)
                        {
                            await _listener.SendAsync(datagram.Buffer, datagram.Buffer.Length, session.ClientEndPoint).ConfigureAwait(false);
                            AddReceivedBytes(datagram.Buffer.Length);
                        }
                    }
                    finally
                    {
                        _listenerSendGate.Release();
                    }
                }
            }
            catch (Exception ex)
            {
                if (!cancellationToken.IsCancellationRequested && !(ex is ObjectDisposedException))
                {
                    WriteLog("警告", "UDP 会话已断开：" + ex.Message);
                }
            }
            finally
            {
                RemoveSession(session);
            }
        }

        private async Task CleanupLoopAsync(CancellationToken cancellationToken)
        {
            try
            {
                while (!cancellationToken.IsCancellationRequested)
                {
                    await Task.Delay(TimeSpan.FromSeconds(10), cancellationToken).ConfigureAwait(false);
                    UdpSession[] expired;
                    lock (_sessionLock)
                    {
                        var threshold = DateTime.UtcNow - SessionTimeout;
                        expired = _sessions.Values.Where(item => item.LastActivityUtc < threshold).ToArray();
                    }

                    foreach (var session in expired)
                    {
                        RemoveSession(session);
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // 服务停止时取消定时清理任务。
            }
        }

        private void RemoveSession(UdpSession session)
        {
            var removed = false;
            lock (_sessionLock)
            {
                UdpSession current;
                if (_sessions.TryGetValue(session.Key, out current) && ReferenceEquals(current, session))
                {
                    _sessions.Remove(session.Key);
                    removed = true;
                }
            }

            if (removed)
            {
                session.Close();
                DecrementSessions();
            }
        }

        private void CloseListener()
        {
            if (_listener != null)
            {
                _listener.Close();
                _listener = null;
            }
        }

        private static async Task IgnoreFailuresAsync(Task task)
        {
            if (task == null)
            {
                return;
            }

            try
            {
                await task.ConfigureAwait(false);
            }
            catch (Exception)
            {
                // 停止过程中关闭 UDP 套接字产生的异常无需继续传播。
            }
        }

        protected override void DisposeCore()
        {
            if (_cancellation != null)
            {
                _cancellation.Cancel();
            }

            CloseListener();
            lock (_sessionLock)
            {
                foreach (var session in _sessions.Values)
                {
                    session.Close();
                }

                _sessions.Clear();
            }

            _lifecycleGate.Dispose();
            _listenerSendGate.Dispose();
        }

        private sealed class UdpSession
        {
            private long _lastActivityTicks;

            public UdpSession(string key, IPEndPoint clientEndPoint, UdpClient target)
            {
                Key = key;
                ClientEndPoint = clientEndPoint;
                Target = target;
                Touch();
            }

            public string Key { get; private set; }

            public IPEndPoint ClientEndPoint { get; private set; }

            public UdpClient Target { get; private set; }

            public Task ResponseTask { get; set; }

            public DateTime LastActivityUtc
            {
                get { return new DateTime(Interlocked.Read(ref _lastActivityTicks), DateTimeKind.Utc); }
            }

            public void Touch()
            {
                Interlocked.Exchange(ref _lastActivityTicks, DateTime.UtcNow.Ticks);
            }

            public void Close()
            {
                try
                {
                    Target.Close();
                }
                catch (ObjectDisposedException)
                {
                }
            }
        }
    }
}
