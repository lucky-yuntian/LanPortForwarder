using System.Collections.Generic;
using System.Linq;
using LanPortForwarder.Models;

namespace LanPortForwarder.Infrastructure
{
    public static class RuleValidator
    {
        public static string Validate(ForwardRule rule, IEnumerable<ForwardRule> existingRules)
        {
            if (rule == null)
            {
                return "规则不能为空。";
            }

            if (string.IsNullOrWhiteSpace(rule.Name))
            {
                return "规则名称不能为空。";
            }

            if (string.IsNullOrWhiteSpace(rule.TargetHost))
            {
                return "目标地址不能为空。";
            }

            if (!IsValidPort(rule.LocalPort) || !IsValidPort(rule.TargetPort))
            {
                return "端口必须在 1 到 65535 之间。";
            }

            var duplicate = existingRules != null && existingRules.Any(item =>
                item.Id != rule.Id &&
                item.Protocol == rule.Protocol &&
                item.LocalPort == rule.LocalPort);

            return duplicate ? "相同协议下不能重复监听同一个本地端口。" : null;
        }

        private static bool IsValidPort(int port)
        {
            return port >= 1 && port <= 65535;
        }
    }
}
