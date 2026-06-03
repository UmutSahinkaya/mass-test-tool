using System.Collections.Generic;
using System.Text.Json;

namespace MassTestTool.Services.Models;

public sealed class Scenario
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public bool RequiresDevice { get; set; }
    public List<ScenarioStep> Steps { get; set; } = new();
}

public sealed class ScenarioStep
{
    public int Order { get; set; }
    public string Type { get; set; } = "";
    public string Description { get; set; } = "";

    // wait_for_message fields
    public int? TimeoutSeconds { get; set; }
    public StepExpect? Expect { get; set; }

    // publish fields
    public string? Topic { get; set; }
    public JsonElement? Payload { get; set; }
    public int? WaitAfterMs { get; set; }

    // wait fields
    public int? DurationMs { get; set; }

    // assert / validate fields
    public string? Validate { get; set; }

    // manual fields
    public string? Prompt { get; set; }
}

public sealed class StepExpect
{
    public string? TopicPattern { get; set; }
    public string? Function { get; set; }
    public string? Validate { get; set; }
}

public sealed class StepResult
{
    public int Order { get; set; }
    public string Status { get; set; } = "pending";
    public string? Error { get; set; }
    public string? ReceivedTopic { get; set; }
    public string? ReceivedPayload { get; set; }
}
