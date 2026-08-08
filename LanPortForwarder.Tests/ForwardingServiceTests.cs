using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using LanPortForwarder.Models;
using LanPortForwarder.Services;

namespace LanPortForwarder.Tests
{
    public sealed class ForwardingServiceTests
    {
        public async Task TcpService_ForwardsDataInBothDirections()
        {
            using (var echoServer = new TcpEchoServer())
            {
                var localPort = GetFreeTcpPort();
                var rule = CreateRule(ForwardProtocol.Tcp, localPort, echoServer.Port);
                using (var service = new TcpForwardingService(rule))
                {
                    await service.StartAsync();
                    Assert.Equal(RuleRuntimeStatus.Running, service.Snapshot.Status);

                    var payload = Enumerable.Range(0, 128 * 1024).Select(index => (byte)(index % 251)).ToArray();
                    using (var client = new TcpClient(AddressFamily.InterNetwork))
                    {
                        await client.ConnectAsync(IPAddress.Loopback, localPort);
                        var stream = client.GetStream();
                        await stream.WriteAsync(payload, 0, payload.Length);
                        var response = await ReadExactlyAsync(stream, payload.Length, TimeSpan.FromSeconds(10));
                        Assert.Equal(payload, response);
                    }

                    await WaitUntilAsync(() => service.Snapshot.BytesReceived == payload.Length, TimeSpan.FromSeconds(3));
                    Assert.Equal(payload.Length, service.Snapshot.BytesSent);
                    Assert.Equal(payload.Length, service.Snapshot.BytesReceived);

                    await service.StopAsync();
                    Assert.Equal(RuleRuntimeStatus.Stopped, service.Snapshot.Status);
                }
            }
        }

        public async Task UdpService_ForwardsRequestAndResponse()
        {
            using (var echoServer = new UdpEchoServer())
            {
                var localPort = GetFreeUdpPort();
                var rule = CreateRule(ForwardProtocol.Udp, localPort, echoServer.Port);
                using (var service = new UdpForwardingService(rule))
                {
                    await service.StartAsync();
                    Assert.Equal(RuleRuntimeStatus.Running, service.Snapshot.Status);

                    using (var client = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0)))
                    {
                        var payload = new byte[] { 1, 3, 5, 7, 9, 11 };
                        await client.SendAsync(payload, payload.Length, new IPEndPoint(IPAddress.Loopback, localPort));
                        var receiveTask = client.ReceiveAsync();
                        var completed = await Task.WhenAny(receiveTask, Task.Delay(TimeSpan.FromSeconds(5)));
                        Assert.Same(receiveTask, completed);
                        Assert.Equal(payload, receiveTask.Result.Buffer);
                    }

                    await WaitUntilAsync(() => service.Snapshot.BytesReceived == 6, TimeSpan.FromSeconds(3));
                    Assert.Equal(6, service.Snapshot.BytesSent);
                    Assert.Equal(6, service.Snapshot.BytesReceived);
                    Assert.Equal(1, service.Snapshot.ActiveSessions);

                    await service.StopAsync();
                    Assert.Equal(0, service.Snapshot.ActiveSessions);
                    Assert.Equal(RuleRuntimeStatus.Stopped, service.Snapshot.Status);
                }
            }
        }

        private static ForwardRule CreateRule(ForwardProtocol protocol, int localPort, int targetPort)
        {
            return new ForwardRule
            {
                Id = Guid.NewGuid(),
                Name = "集成测试",
                Protocol = protocol,
                LocalPort = localPort,
                TargetHost = "127.0.0.1",
                TargetPort = targetPort,
                IsEnabled = true
            };
        }

        private static int GetFreeTcpPort()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            var port = ((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();
            return port;
        }

        private static int GetFreeUdpPort()
        {
            using (var client = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0)))
            {
                return ((IPEndPoint)client.Client.LocalEndPoint).Port;
            }
        }

        private static async Task<byte[]> ReadExactlyAsync(Stream stream, int length, TimeSpan timeout)
        {
            var buffer = new byte[length];
            var offset = 0;
            var readTask = Task.Run(async () =>
            {
                while (offset < length)
                {
                    var count = await stream.ReadAsync(buffer, offset, length - offset);
                    if (count == 0)
                    {
                        throw new EndOfStreamException();
                    }

                    offset += count;
                }
            });
            var completed = await Task.WhenAny(readTask, Task.Delay(timeout));
            if (completed != readTask)
            {
                throw new TimeoutException("等待 TCP 响应超时。");
            }

            await readTask;
            return buffer;
        }

        private static async Task WaitUntilAsync(Func<bool> condition, TimeSpan timeout)
        {
            var deadline = DateTime.UtcNow + timeout;
            while (!condition())
            {
                if (DateTime.UtcNow >= deadline)
                {
                    throw new TimeoutException("等待状态更新超时。");
                }

                await Task.Delay(20);
            }
        }

        private sealed class TcpEchoServer : IDisposable
        {
            private readonly TcpListener _listener;
            private readonly CancellationTokenSource _cancellation = new CancellationTokenSource();

            public TcpEchoServer()
            {
                _listener = new TcpListener(IPAddress.Loopback, 0);
                _listener.Start();
                Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
                AcceptLoopAsync();
            }

            public int Port { get; private set; }

            private async void AcceptLoopAsync()
            {
                try
                {
                    while (!_cancellation.IsCancellationRequested)
                    {
                        var client = await _listener.AcceptTcpClientAsync();
                        EchoAsync(client);
                    }
                }
                catch (ObjectDisposedException)
                {
                }
                catch (SocketException)
                {
                }
            }

            private static async void EchoAsync(TcpClient client)
            {
                using (client)
                {
                    var stream = client.GetStream();
                    var buffer = new byte[16 * 1024];
                    try
                    {
                        while (true)
                        {
                            var count = await stream.ReadAsync(buffer, 0, buffer.Length);
                            if (count == 0)
                            {
                                return;
                            }

                            await stream.WriteAsync(buffer, 0, count);
                        }
                    }
                    catch (IOException)
                    {
                    }
                }
            }

            public void Dispose()
            {
                _cancellation.Cancel();
                _listener.Stop();
                _cancellation.Dispose();
            }
        }

        private sealed class UdpEchoServer : IDisposable
        {
            private readonly UdpClient _client;
            private readonly CancellationTokenSource _cancellation = new CancellationTokenSource();

            public UdpEchoServer()
            {
                _client = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
                Port = ((IPEndPoint)_client.Client.LocalEndPoint).Port;
                EchoLoopAsync();
            }

            public int Port { get; private set; }

            private async void EchoLoopAsync()
            {
                try
                {
                    while (!_cancellation.IsCancellationRequested)
                    {
                        var datagram = await _client.ReceiveAsync();
                        await _client.SendAsync(datagram.Buffer, datagram.Buffer.Length, datagram.RemoteEndPoint);
                    }
                }
                catch (ObjectDisposedException)
                {
                }
                catch (SocketException)
                {
                }
            }

            public void Dispose()
            {
                _cancellation.Cancel();
                _client.Close();
                _cancellation.Dispose();
            }
        }
    }
}
