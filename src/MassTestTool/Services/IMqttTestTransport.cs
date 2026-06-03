using System;
using System.Threading;
using System.Threading.Tasks;

namespace MassTestTool.Services;

public interface IMqttTestTransport
{
    Task PublishAsync(string topic, string payload, CancellationToken ct = default);
    event Func<string, string, Task>? OnMessageReceived;
}
