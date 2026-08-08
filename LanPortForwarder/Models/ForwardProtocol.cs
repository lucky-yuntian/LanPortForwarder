using System.Runtime.Serialization;

namespace LanPortForwarder.Models
{
    [DataContract]
    public enum ForwardProtocol
    {
        [EnumMember]
        Tcp = 0,

        [EnumMember]
        Udp = 1
    }
}
