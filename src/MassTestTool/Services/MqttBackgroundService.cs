using System;
using System.Threading;
using System.Threading.Tasks;
using MassTestTool.Components.Shared;
using MassTestTool.Hubs;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Hosting;

namespace MassTestTool.Services;

/// <summary>
/// Background service: starts MQTT connection on app startup and pipes
/// messages to MqttLogService → SignalR TestHub.
/// </summary>
public sealed class MqttBackgroundService : IHostedService
{
    private readonly MqttConnectionService _mqtt;
    private readonly MqttLogService _log;
    private readonly IHubContext<TestHub> _hub;

    public MqttBackgroundService(
        MqttConnectionService mqtt,
        MqttLogService log,
        IHubContext<TestHub> hub)
    {
        _mqtt = mqtt;
        _log = log;
        _hub = hub;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        _mqtt.OnMessageReceived += async (topic, payload) =>
        {
            _log.Add("in", topic, payload);
            await _hub.Clients.All.SendAsync("MqttMessage",
                new MqttLogEntry { Direction = "in", Topic = topic, Payload = payload, Timestamp = DateTime.Now },
                cancellationToken);
        };

        _log.OnEntryAdded += async (entry) =>
        {
            await _hub.Clients.All.SendAsync("LogEntry",
                new LogEntry { Level = "info", Message = $"MQTT {entry.Direction}: {entry.Topic}", Timestamp = entry.Timestamp },
                cancellationToken);
        };

        try
        {
            await _mqtt.ConnectAsync(cancellationToken);
            await _hub.Clients.All.SendAsync("ConnectionChanged", true, cancellationToken);
        }
        catch
        {
            await _hub.Clients.All.SendAsync("ConnectionChanged", false, cancellationToken);
        }
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        await _hub.Clients.All.SendAsync("ConnectionChanged", false, cancellationToken);
        await _mqtt.DisposeAsync();
    }
}
