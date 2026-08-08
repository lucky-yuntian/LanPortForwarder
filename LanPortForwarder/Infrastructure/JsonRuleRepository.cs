using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using LanPortForwarder.Models;

namespace LanPortForwarder.Infrastructure
{
    public sealed class JsonRuleRepository : IRuleRepository
    {
        private readonly string _filePath;

        public JsonRuleRepository()
            : this(Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "LanPortForwarder",
                "rules.json"))
        {
        }

        public JsonRuleRepository(string filePath)
        {
            _filePath = filePath;
        }

        public IList<ForwardRule> Load()
        {
            if (!File.Exists(_filePath))
            {
                return new List<ForwardRule>();
            }

            var serializer = CreateSerializer();
            using (var stream = new FileStream(_filePath, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                var document = serializer.ReadObject(stream) as RuleDocument;
                return document == null || document.Rules == null
                    ? new List<ForwardRule>()
                    : document.Rules;
            }
        }

        public void Save(IEnumerable<ForwardRule> rules)
        {
            var directory = Path.GetDirectoryName(_filePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var temporaryPath = _filePath + ".tmp";
            var backupPath = _filePath + ".bak";
            var serializer = CreateSerializer();
            var document = new RuleDocument
            {
                Rules = rules.Select(item => item.Clone()).ToList()
            };

            // 先写入同目录临时文件，再替换正式文件，避免异常退出留下半份 JSON。
            using (var stream = new FileStream(temporaryPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                serializer.WriteObject(stream, document);
                stream.Flush(true);
            }

            if (File.Exists(_filePath))
            {
                File.Replace(temporaryPath, _filePath, backupPath, true);
                TryDelete(backupPath);
            }
            else
            {
                File.Move(temporaryPath, _filePath);
            }
        }

        private static DataContractJsonSerializer CreateSerializer()
        {
            return new DataContractJsonSerializer(typeof(RuleDocument));
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (IOException)
            {
                // 备份文件删除失败不影响已完成的配置保存。
            }
            catch (UnauthorizedAccessException)
            {
                // 保留备份文件，下一次保存仍可覆盖它。
            }
        }

        [DataContract]
        private sealed class RuleDocument
        {
            [DataMember(Name = "rules", Order = 1)]
            public List<ForwardRule> Rules { get; set; }
        }
    }
}
