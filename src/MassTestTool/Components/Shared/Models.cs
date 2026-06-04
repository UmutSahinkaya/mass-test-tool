using System;

namespace MassTestTool.Components.Shared;

/// <summary>Log entry for the LogPanel component.</summary>
public sealed class LogEntry
{
    public string Level { get; set; } = "info";
    public string Message { get; set; } = "";
    public DateTime Timestamp { get; set; } = DateTime.Now;
}

/// <summary>Step display model for the StepList component.</summary>
public sealed class StepDisplay
{
    public int Order { get; set; }
    public string Description { get; set; } = "";
    public string Status { get; set; } = "pending";
    public string? Error { get; set; }
    /// <summary>Step type as defined in the scenario (e.g. "manual", "publish", "wait_for_message").</summary>
    public string Type { get; set; } = "";
}
