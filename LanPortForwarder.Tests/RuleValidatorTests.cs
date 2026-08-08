using System;
using System.Collections.Generic;
using LanPortForwarder.Infrastructure;
using LanPortForwarder.Models;

namespace LanPortForwarder.Tests
{
    public sealed class RuleValidatorTests
    {
        public void Validate_RejectsDuplicatePortForSameProtocol()
        {
            var existing = CreateRule(ForwardProtocol.Tcp, 8080);
            var candidate = CreateRule(ForwardProtocol.Tcp, 8080);

            var result = RuleValidator.Validate(candidate, new[] { existing });

            Assert.Equal("相同协议下不能重复监听同一个本地端口。", result);
        }

        public void Validate_AllowsTcpAndUdpOnSamePort()
        {
            var existing = CreateRule(ForwardProtocol.Tcp, 8080);
            var candidate = CreateRule(ForwardProtocol.Udp, 8080);

            var result = RuleValidator.Validate(candidate, new[] { existing });

            Assert.Null(result);
        }

        public void Validate_RejectsPortsOutsideValidRange()
        {
            AssertInvalidPort(0);
            AssertInvalidPort(65536);
        }

        private static void AssertInvalidPort(int port)
        {
            var candidate = CreateRule(ForwardProtocol.Tcp, port);

            var result = RuleValidator.Validate(candidate, new List<ForwardRule>());

            Assert.Equal("端口必须在 1 到 65535 之间。", result);
        }

        private static ForwardRule CreateRule(ForwardProtocol protocol, int localPort)
        {
            return new ForwardRule
            {
                Id = Guid.NewGuid(),
                Name = "测试规则",
                Protocol = protocol,
                LocalPort = localPort,
                TargetHost = "127.0.0.1",
                TargetPort = 9000
            };
        }
    }
}
