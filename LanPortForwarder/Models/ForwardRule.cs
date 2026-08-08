using System;
using System.Runtime.Serialization;

namespace LanPortForwarder.Models
{
    [DataContract]
    public sealed class ForwardRule
    {
        [DataMember(Order = 1)]
        public Guid Id { get; set; }

        [DataMember(Order = 2)]
        public string Name { get; set; }

        [DataMember(Order = 3)]
        public ForwardProtocol Protocol { get; set; }

        [DataMember(Order = 4)]
        public int LocalPort { get; set; }

        [DataMember(Order = 5)]
        public string TargetHost { get; set; }

        [DataMember(Order = 6)]
        public int TargetPort { get; set; }

        [DataMember(Order = 7)]
        public bool IsEnabled { get; set; }

        public ForwardRule Clone()
        {
            return new ForwardRule
            {
                Id = Id,
                Name = Name,
                Protocol = Protocol,
                LocalPort = LocalPort,
                TargetHost = TargetHost,
                TargetPort = TargetPort,
                IsEnabled = IsEnabled
            };
        }
    }
}
