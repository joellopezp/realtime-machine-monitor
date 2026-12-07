using MachineMonitor.Core;
using Microsoft.AspNetCore.SignalR;

namespace MachineMonitor.Web;

/// <summary>Mensajes que el servidor envía al navegador.</summary>
public interface IMachineHubClient
{
    Task Snapshots(IReadOnlyList<MachineSnapshot> snapshots);
}

/// <summary>Hub de SignalR (WebSockets). Al conectarse, el cliente recibe el estado actual sin esperar al siguiente ciclo.</summary>
public sealed class MachineHub(MachineStateTracker tracker) : Hub<IMachineHubClient>
{
    public override async Task OnConnectedAsync()
    {
        await Clients.Caller.Snapshots(tracker.GetSnapshots());
        await base.OnConnectedAsync();
    }
}
