using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MassTestTool.Services;

namespace MassTestTool.Tests;

public sealed class FakeMqttTransport : IMqttTestTransport
{
    public event Func<string, string, Task>? OnMessageReceived;
    public List<(string Topic, string Payload)> Published { get; } = new();
    public bool IsConnected { get; set; } = true;

    public Task PublishAsync(string topic, string payload, CancellationToken ct = default)
    {
        Published.Add((topic, payload));
        return Task.CompletedTask;
    }

    public async Task SimulateIncomingAsync(string topic, string payload)
    {
        if (OnMessageReceived is not null)
            await OnMessageReceived.Invoke(topic, payload);
    }
}
