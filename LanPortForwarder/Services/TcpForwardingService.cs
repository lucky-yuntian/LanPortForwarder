using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using LanPortForwarder.Models;

namespace LanPortForwarder.Services
{
    public sealed class TcpForwardingService : ForwardingServiceBase
    {
        private readonly SemaphoreSlim _lifecycleGate = new SemaphoreSlim(1, 1);
        private readonly ConcurrentDictionary<int, TcpSession> _sessions = new ConcurrentDictionary<int, TcpSession>();
        private CancellationTokenSource _cancellation;
        private TcpListener _listener;
        private Task _acceptTask;
        private IPAddress _targetAddress;
        private int _nextSessionId;

        public TcpForwardingService(ForwardRule rule)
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
                    _listener = new TcpListener(IPAddress.Any, Rule.LocalPort);
                    _listener.Start();
                    SetStatus(RuleRuntimeStatus.Running);
                    WriteLog("信息", "TCP 监听已启动，目标 " + _targetAddress + ":" + Rule.TargetPort + "。");
                    _acceptTask = AcceptLoopAsync(_cancellation.Token);
                }
                catch (Exception ex)
                {
                    CloseListener();
                    SetStatus(RuleRuntimeStatus.Failed, ex.Message);
                    WriteLog("错误", "TCP 规则启动失败：" + ex.Message);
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
                var status = Snapshot.Status;
                if (status == RuleRuntimeStatus.Stopped)
                {
                    return;
                }

                SetStatus(RuleRuntimeStatus.Stopping);
                if (_cancellation != null)
                {
                    _cancellation.Cancel();
                }

                CloseListener();
                foreach (var session in _sessions.Values)
                {
                    session.Close();
                }

                var pendingTasks = _sessions.Values
                    .Select(item => item.Completion)
                    .Where(item => item != null)
                    .ToArray();
                await IgnoreFailuresAsync(_acceptTask).ConfigureAwait(false);
                await IgnoreFailuresAsync(Task.WhenAll(pendingTasks)).ConfigureAwait(false);
                _sessions.Clear();

                if (_cancellation != null)
                {
                    _cancellation.Dispose();
                    _cancellation = null;
                }

                SetStatus(RuleRuntimeStatus.Stopped);
                WriteLog("信息", "TCP 监听已停止。");
            }
            finally
            {
                _lifecycleGate.Release();
            }
        }

        private async Task AcceptLoopAsync(CancellationToken cancellationToken)
        {
            try
            {
                while (!cancellationToken.IsCancellationRequested)
                {
                    var client = await _listener.AcceptTcpClientAsync().ConfigureAwait(false);
                    client.NoDelay = true;
                    var sessionId = Interlocked.Increment(ref _nextSessionId);
                    var session = new TcpSession(client);
                    _sessions[sessionId] = session;
                    IncrementSessions();
                    session.Completion = HandleSessionAsync(sessionId, session, cancellationToken);
                }
            }
            catch (ObjectDisposedException)
            {
                // 停止监听时关闭套接字会结束 Accept，这是正常退出路径。
            }
            catch (SocketException ex)
            {
                if (!cancellationToken.IsCancellationRequested)
                {
                    SetStatus(RuleRuntimeStatus.Failed, ex.Message);
                    WriteLog("错误", "TCP 接收连接失败：" + ex.Message);
                }
            }
        }

        private async Task HandleSessionAsync(int sessionId, TcpSession session, CancellationToken cancellationToken)
        {
            try
            {
                session.Target = new TcpClient(AddressFamily.InterNetwork) { NoDelay = true };
                await session.Target.ConnectAsync(_targetAddress, Rule.TargetPort).ConfigureAwait(false);

                var clientStream = session.Client.GetStream();
                var targetStream = session.Target.GetStream();
                var sendTask = CopyStreamAsync(clientStream, targetStream, true, cancellationToken);
                var receiveTask = CopyStreamAsync(targetStream, clientStream, false, cancellationToken);

                // 任意方向结束后关闭两端，避免半开连接长期占用会话。
                await Task.WhenAny(sendTask, receiveTask).ConfigureAwait(false);
                session.Close();
                await IgnoreFailuresAsync(Task.WhenAll(sendTask, receiveTask)).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                if (!cancellationToken.IsCancellationRequested)
                {
                    WriteLog("警告", "TCP 会话已断开：" + ex.Message);
                }
            }
            finally
            {
                session.Close();
                TcpSession removed;
                if (_sessions.TryRemove(sessionId, out removed))
                {
                    DecrementSessions();
                }
            }
        }

        private async Task CopyStreamAsync(Stream source, Stream destination, bool isSending, CancellationToken cancellationToken)
        {
            var buffer = new byte[32 * 1024];
            while (!cancellationToken.IsCancellationRequested)
            {
                var count = await source.ReadAsync(buffer, 0, buffer.Length, cancellationToken).ConfigureAwait(false);
                if (count == 0)
                {
                    return;
                }

                await destination.WriteAsync(buffer, 0, count, cancellationToken).ConfigureAwait(false);
                if (isSending)
                {
                    AddSentBytes(count);
                }
                else
                {
                    AddReceivedBytes(count);
                }
            }
        }

        private void CloseListener()
        {
            if (_listener != null)
            {
                _listener.Stop();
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
                // 停止过程中关闭套接字产生的异常无需继续传播。
            }
        }

        protected override void DisposeCore()
        {
            if (_cancellation != null)
            {
                _cancellation.Cancel();
            }

            CloseListener();
            foreach (var session in _sessions.Values)
            {
                session.Close();
            }

            _lifecycleGate.Dispose();
        }

        private sealed class TcpSession
        {
            public TcpSession(TcpClient client)
            {
                Client = client;
            }

            public TcpClient Client { get; private set; }

            public TcpClient Target { get; set; }

            public Task Completion { get; set; }

            public void Close()
            {
                try
                {
                    Client.Close();
                }
                catch (ObjectDisposedException)
                {
                }

                if (Target != null)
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
}
