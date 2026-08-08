using System;
using System.IO;
using System.Text;
using LanPortForwarder.Infrastructure;
using LanPortForwarder.Models;

namespace LanPortForwarder.Tests
{
    public sealed class JsonRuleRepositoryTests
    {
        public void SaveAndLoad_PreservesChineseRuleAndReplacesExistingFile()
        {
            var directory = Path.Combine(Path.GetTempPath(), "LanPortForwarder.Tests", Guid.NewGuid().ToString("N"));
            var filePath = Path.Combine(directory, "rules.json");
            try
            {
                var repository = new JsonRuleRepository(filePath);
                var rule = new ForwardRule
                {
                    Id = Guid.NewGuid(),
                    Name = "车间摄像头",
                    Protocol = ForwardProtocol.Tcp,
                    LocalPort = 18080,
                    TargetHost = "192.168.1.20",
                    TargetPort = 80,
                    IsEnabled = true
                };

                repository.Save(new[] { rule });
                rule.Name = "更新后的规则";
                repository.Save(new[] { rule });
                var loaded = repository.Load();

                Assert.Single(loaded);
                Assert.Equal("更新后的规则", loaded[0].Name);
                Assert.True(loaded[0].IsEnabled);
                Assert.Contains("更新后的规则", File.ReadAllText(filePath, Encoding.UTF8));
                Assert.False(File.Exists(filePath + ".tmp"));
            }
            finally
            {
                if (Directory.Exists(directory))
                {
                    Directory.Delete(directory, true);
                }
            }
        }
    }
}
