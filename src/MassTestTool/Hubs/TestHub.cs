using System.Threading.Tasks;
using MassTestTool.Services;
using Microsoft.AspNetCore.SignalR;

namespace MassTestTool.Hubs;

/// <summary>
/// SignalR hub for pushing real-time test events to the Blazor UI.
/// Also receives manual step confirmations from the UI.
/// </summary>
public sealed class TestHub : Hub
{
    private readonly TestRunnerService _runner;

    public TestHub(TestRunnerService runner)
    {
        _runner = runner;
    }

    /// <summary>
    /// Called by the UI to confirm or reject a manual step.
    /// Resolves the waiting TCS in TestRunnerService and broadcasts the result to all clients.
    /// </summary>
    public async Task ConfirmManualStep(int order, bool passed)
    {
        // Only broadcast if the TCS was still present — prevents stale UI update after timeout.
        if (_runner.ResolveManualStep(order, passed))
            await Clients.All.SendAsync("ManualStepResolved", order, passed);
    }
}
