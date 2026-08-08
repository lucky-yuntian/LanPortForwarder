using System;
using System.Threading.Tasks;
using LanPortForwarder.Models;

namespace LanPortForwarder.Services
{
    public interface IForwardingService : IDisposable
    {
        ForwardRule Rule { get; }

        RuleRuntimeSnapshot Snapshot { get; }

        event EventHandler SnapshotChanged;

        event EventHandler<ForwardingLogEventArgs> LogCreated;

        Task StartAsync();

        Task StopAsync();
    }
}
