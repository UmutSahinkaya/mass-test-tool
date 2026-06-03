using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using MassTestTool.Services.Models;

namespace MassTestTool.Services;

public sealed class ScenarioService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public Task<Scenario> LoadAsync(string scenarioId)
    {
        var filePath = FindScenarioFile(scenarioId);

        if (filePath is null)
            throw new FileNotFoundException($"Scenario not found: {scenarioId}", $"{scenarioId}.json");

        var raw = File.ReadAllText(filePath);
        var scenario = JsonSerializer.Deserialize<Scenario>(raw, JsonOptions)
            ?? throw new InvalidOperationException("Deserialization returned null.");

        foreach (var step in scenario.Steps)
        {
            if (step.Type is not ("wait_for_message" or "publish" or "wait" or "assert" or "manual"))
                throw new InvalidOperationException($"Unknown step type '{step.Type}' at order {step.Order}");
        }

        return Task.FromResult(scenario);
    }

    private static string? FindScenarioFile(string scenarioId)
    {
        var fileName = $"{scenarioId}.json";
        var baseDir = AppContext.BaseDirectory;

        // Try up to 6 parent levels from AppContext.BaseDirectory to reach repo root
        var current = baseDir;
        for (var i = 0; i <= 6; i++)
        {
            var candidate = Path.Combine(current, "Data", "scenarios", fileName);
            if (File.Exists(candidate))
                return candidate;

            var parent = Directory.GetParent(current);
            if (parent is null) break;
            current = parent.FullName;
        }

        return null;
    }
}
