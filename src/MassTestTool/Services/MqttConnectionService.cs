using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using MQTTnet;
using MQTTnet.Client;
using MQTTnet.Protocol;

namespace MassTestTool.Services;

/// <summary>
/// Manages MQTT connection to the broker. Publishes and subscribes to MASS topics.
/// Follows the Voltaris MqttMassTransport pattern for MQTTnet 4.x.
/// </summary>
public sealed class MqttConnectionService : IMqttTestTransport, IAsyncDisposable
{
    private readonly string _host;
    private readonly int _port;
    private readonly string _clientId;
    private readonly string _prefix;
    private IMqttClient? _client;

    /// <summary>Fires for every incoming message on subscribed topics.</summary>
    public event Func<string, string, Task>? OnMessageReceived;

    public bool IsConnected => _client?.IsConnected ?? false;

    public MqttConnectionService(string host, int port, string clientId, string prefix = "mass")
    {
        if (string.IsNullOrWhiteSpace(host))
            throw new ArgumentException("Host is required.", nameof(host));
        if (string.IsNullOrWhiteSpace(clientId))
            throw new ArgumentException("ClientId is required.", nameof(clientId));

        _host = host;
        _port = port;
        _clientId = clientId;
        _prefix = prefix;
    }

    public string GetRequestTopic(string flag, string serialNumber)
        => $"{_prefix}/request/{flag}{serialNumber}";

    public string GetResponseTopic() => $"{_prefix}/response";
    public string GetAlarmTopic() => $"{_prefix}/alarm";

    public async Task ConnectAsync(CancellationToken ct = default)
    {
        _client = new MqttFactory().CreateMqttClient();

        _client.ApplicationMessageReceivedAsync += e =>
        {
            if (OnMessageReceived is null) return Task.CompletedTask;

            var topic = e.ApplicationMessage.Topic;
            var payload = Encoding.UTF8.GetString(e.ApplicationMessage.PayloadSegment);

            // Offload to thread pool: MQTTnet v4 event pump deadlocks if we await
            // PublishAsync from inside this handler.
            _ = Task.Run(() => OnMessageReceived.Invoke(topic, payload));
            return Task.CompletedTask;
        };

        var options = new MqttClientOptionsBuilder()
            .WithTcpServer(_host, _port)
            .WithClientId(_clientId)
            .WithProtocolVersion(MQTTnet.Formatter.MqttProtocolVersion.V500)
            .Build();

        await _client.ConnectAsync(options, ct);

        await _client.SubscribeAsync(new MqttTopicFilterBuilder()
            .WithTopic(GetResponseTopic()).WithAtMostOnceQoS().Build(), ct);

        await _client.SubscribeAsync(new MqttTopicFilterBuilder()
            .WithTopic(GetAlarmTopic()).WithAtMostOnceQoS().Build(), ct);
    }

    public async Task PublishAsync(string topic, string payload, CancellationToken ct = default)
    {
        if (_client is null || !_client.IsConnected)
            throw new InvalidOperationException("Not connected to MQTT broker.");

        var message = new MqttApplicationMessageBuilder()
            .WithTopic(topic)
            .WithPayload(payload)
            .WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtMostOnce)
            .Build();

        await _client.PublishAsync(message, ct);
    }

    public async ValueTask DisposeAsync()
    {
        if (_client is not null)
        {
            if (_client.IsConnected)
                await _client.DisconnectAsync();
            _client.Dispose();
            _client = null;
        }
    }
}
