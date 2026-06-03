using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR;

namespace MassTestTool.Hubs;

/// <summary>
/// SignalR hub for pushing real-time test events to the Blazor UI.
/// Methods are called by services, received by UI components.
/// </summary>
public sealed class TestHub : Hub
{
    // No server-side methods needed — this is a push-only hub.
    // Services use IHubContext<TestHub> to send to clients.
}
