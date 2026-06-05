using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using MassTestTool.Hubs;
using MassTestTool.Services.Models;
using Microsoft.AspNetCore.SignalR;

namespace MassTestTool.Services;

public sealed class RunOptions
{
    public bool SingleStep { get; set; }
    public bool StopOnFail { get; set; } = true;
    public int DefaultWaitMs { get; set; } = 2000;
    public IHubContext<TestHub>? HubContext { get; set; }
}

public sealed class TestRunnerService
{
    private readonly IMqttTestTransport _mqtt;
    private readonly MqttLogService? _log;

    /// <summary>Pending manual step TCS keyed by step order. Set by ResolveManualStep when hub confirmation arrives.</summary>
    private readonly ConcurrentDictionary<int, TaskCompletionSource<bool>> _pendingManualSteps = new();

    public TestRunnerService(IMqttTestTransport mqtt, MqttLogService? log = null)
    {
        _mqtt = mqtt;
        _log = log;
    }

    /// <summary>
    /// Called by TestHub when the UI sends ConfirmManualStep.
    /// Sets the TCS for the waiting manual step so RunAsync can proceed.
    /// </summary>
    public bool ResolveManualStep(int order, bool passed)
    {
        if (_pendingManualSteps.TryRemove(order, out var tcs))
        {
            tcs.TrySetResult(passed);
            return true;
        }
        return false;
    }

    public async Task<List<StepResult>> RunAsync(
        Scenario scenario,
        string deviceFlag,
        string deviceSerial,
        RunOptions? options = null,
        CancellationToken ct = default)
    {
        options ??= new RunOptions();
        var results = new List<StepResult>();
        var variables = new VariableSubstitutor(deviceFlag, deviceSerial);
        string? lastMessagePayload = null;

        foreach (var step in scenario.Steps)
        {
            var result = new StepResult { Order = step.Order, Status = "running" };
            results.Add(result);

            await BroadcastStepStarted(options.HubContext, step, result);

            try
            {
                switch (step.Type)
                {
                    case "wait_for_message":
                        await ExecuteWaitForMessage(step, result, variables, ct);
                        lastMessagePayload = result.ReceivedPayload;
                        // Extract device's referenceId from received message for {REF_N} variable resolution
                        if (result.ReceivedPayload is { } payload)
                        {
                            try
                            {
                                using var doc = JsonDocument.Parse(payload);
                                if (doc.RootElement.TryGetProperty("referenceId", out var refEl))
                                {
                                    var deviceRefId = refEl.GetString();
                                    if (!string.IsNullOrEmpty(deviceRefId))
                                        variables.SetReference(step.Order, deviceRefId);
                                }
                            }
                            catch { /* non-fatal: message may not have referenceId */ }
                        }
                        break;
                    case "publish":
                        lastMessagePayload = await ExecutePublish(step, variables, ct);
                        break;
                    case "wait":
                        await ExecuteWait(step, ct);
                        break;
                    case "assert":
                        ExecuteAssert(step, result, lastMessagePayload);
                        break;
                    case "manual":
                        await ExecuteManual(step, result, options.HubContext, ct);
                        break;
                }

                if (result.Status == "running")
                    result.Status = "passed";
            }
            catch (Exception ex)
            {
                result.Status = "failed";
                result.Error = ex.Message;

                await BroadcastStepCompleted(options.HubContext, step, result);

                if (options.StopOnFail)
                    break;

                continue;
            }

            await BroadcastStepCompleted(options.HubContext, step, result);
        }

        return results;
    }

    private async Task ExecuteWaitForMessage(
        ScenarioStep step, StepResult result, VariableSubstitutor vars, CancellationToken ct)
    {
        var timeout = TimeSpan.FromSeconds(step.TimeoutSeconds ?? 30);
        var tcs = new TaskCompletionSource<(string Topic, string Payload)>(TaskCreationOptions.RunContinuationsAsynchronously);

        Task Handler(string topic, string payload)
        {
            if (step.Expect?.TopicPattern is { } pattern &&
                !topic.Contains(pattern, StringComparison.OrdinalIgnoreCase))
                return Task.CompletedTask;

            if (step.Expect?.Function is { } func)
            {
                try
                {
                    using var doc = JsonDocument.Parse(payload);
                    var actualFunc = doc.RootElement.GetProperty("function").GetString();
                    if (!string.Equals(actualFunc, func, StringComparison.OrdinalIgnoreCase))
                        return Task.CompletedTask;
                }
                catch { return Task.CompletedTask; }
            }

            if (step.Expect?.Validate is { } validate)
            {
                if (!JsonPathEvaluator.Evaluate(payload, validate))
                    return Task.CompletedTask;
            }

            tcs.TrySetResult((topic, payload));
            return Task.CompletedTask;
        }

        _mqtt.OnMessageReceived += Handler;
        try
        {
            var timeoutTask = Task.Delay(timeout, ct);
            var completedTask = await Task.WhenAny(tcs.Task, timeoutTask);
            if (completedTask != tcs.Task)
                throw new TimeoutException($"Step {step.Order}: timeout after {timeout.TotalSeconds}s waiting for '{step.Description}'");

            var (topic, payload) = tcs.Task.Result;
            result.ReceivedTopic = topic;
            result.ReceivedPayload = payload;
        }
        finally
        {
            _mqtt.OnMessageReceived -= Handler;
        }
    }

    private async Task<string?> ExecutePublish(ScenarioStep step, VariableSubstitutor vars, CancellationToken ct)
    {
        var referenceId = Guid.NewGuid().ToString();
        vars.SetReference(step.Order, referenceId);

        var topic = vars.Replace(step.Topic ?? "mass/request/{DEVICE_TOPIC}");

        var payload = step.Payload?.ValueKind == JsonValueKind.Object
            ? vars.Replace(step.Payload.Value.GetRawText())
            : """{"function":"ack"}""";

        await _mqtt.PublishAsync(topic, payload, ct);
        _log?.Add("out", topic, payload);

        if (step.WaitAfterMs > 0)
            await Task.Delay(step.WaitAfterMs.Value, ct);

        return payload;
    }

    private static async Task ExecuteWait(ScenarioStep step, CancellationToken ct)
    {
        await Task.Delay(step.DurationMs ?? 1000, ct);
    }

    private static void ExecuteAssert(ScenarioStep step, StepResult result, string? lastPayload)
    {
        if (step.Validate is null) { result.Status = "passed"; return; }
        if (lastPayload is null)
            throw new InvalidOperationException($"Step {step.Order}: assert has no message to validate.");
        if (!JsonPathEvaluator.Evaluate(lastPayload, step.Validate))
            throw new InvalidOperationException($"Step {step.Order}: validation failed ({step.Validate})");
    }

    private async Task ExecuteManual(ScenarioStep step, StepResult result, IHubContext<TestHub>? hub, CancellationToken ct)
    {
        // No hub present (e.g. unit tests): preserve legacy "pending" behaviour.
        if (hub is null)
        {
            result.Status = "pending";
            return;
        }

        // Hub available: wait up to 5 minutes for UI confirmation.
        var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pendingManualSteps[step.Order] = tcs;

        IDisposable? ctRegistration = null;
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromMinutes(5));
            ctRegistration = cts.Token.Register(() => tcs.TrySetCanceled());

            bool passed = await tcs.Task;
            result.Status = passed ? "passed" : "failed";
        }
        catch (OperationCanceledException)
        {
            // Timeout or external cancellation — fall back to pending.
            result.Status = "pending";
        }
        finally
        {
            ctRegistration?.Dispose();
            _pendingManualSteps.TryRemove(step.Order, out _);
        }
    }

    private static async Task BroadcastStepStarted(IHubContext<TestHub>? hub, ScenarioStep step, StepResult result)
    {
        if (hub is null) return;
        await hub.Clients.All.SendAsync("OnStepStarted", new { step.Order, step.Description, Status = "running" });
    }

    private static async Task BroadcastStepCompleted(IHubContext<TestHub>? hub, ScenarioStep step, StepResult result)
    {
        if (hub is null) return;
        await hub.Clients.All.SendAsync("OnStepCompleted", new { result.Order, Status = result.Status, result.Error, result.ReceivedTopic, result.ReceivedPayload });
    }
}
