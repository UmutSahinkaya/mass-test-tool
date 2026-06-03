using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace MassTestTool.Services;

/// <summary>
/// Buffers MQTT messages and provides them for display. Thread-safe.
/// </summary>
public sealed class MqttLogService
{
    private readonly ConcurrentQueue<MqttLogEntry> _entries = new();
    private const int MaxEntries = 500;

    public event Func<MqttLogEntry, Task>? OnEntryAdded;

    public void Add(string direction, string topic, string payload)
    {
        var entry = new MqttLogEntry
        {
            Direction = direction, // "in" or "out"
            Topic = topic,
            Payload = payload,
            Timestamp = DateTime.Now
        };

        _entries.Enqueue(entry);

        // Trim if over limit
        while (_entries.Count > MaxEntries && _entries.TryDequeue(out _)) { }

        OnEntryAdded?.Invoke(entry);
    }

    public IReadOnlyList<MqttLogEntry> GetRecent(int count = 100)
    {
        return _entries.Reverse().Take(count).Reverse().ToList();
    }

    public void Clear() => _entries.Clear();
}

public sealed class MqttLogEntry
{
    public string Direction { get; set; } = "";
    public string Topic { get; set; } = "";
    public string Payload { get; set; } = "";
    public DateTime Timestamp { get; set; }
}
