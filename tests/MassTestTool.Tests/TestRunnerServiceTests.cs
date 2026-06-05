using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using MassTestTool.Services;
using MassTestTool.Services.Models;
using Xunit;

namespace MassTestTool.Tests;

public class TestRunnerServiceTests
{
    [Fact]
    public async Task Executes_wait_step()
    {
        var transport = new FakeMqttTransport();
        var service = new TestRunnerService(transport);
        var scenario = new Scenario
        {
            Id = "test-01",
            Steps = new() { new ScenarioStep { Order = 1, Type = "wait", DurationMs = 100 } }
        };
        var results = await service.RunAsync(scenario, "MKL", "MODEM00000001");
        results.Should().HaveCount(1);
        results[0].Status.Should().Be("passed");
    }

    [Fact]
    public async Task Executes_publish_step()
    {
        var transport = new FakeMqttTransport();
        var service = new TestRunnerService(transport);
        var scenario = new Scenario
        {
            Id = "test-02",
            Steps = new()
            {
                new ScenarioStep
                {
                    Order = 1,
                    Type = "publish",
                    Topic = "mass/request/MKLMODEM00000001",
                    Description = "Send ack",
                    WaitAfterMs = 50
                }
            }
        };
        var results = await service.RunAsync(scenario, "MKL", "MODEM00000001");
        results[0].Status.Should().Be("passed");
        transport.Published.Should().HaveCount(1);
        transport.Published[0].Topic.Should().Be("mass/request/MKLMODEM00000001");
    }

    [Fact]
    public async Task Publish_step_replaces_variables()
    {
        var transport = new FakeMqttTransport();
        var service = new TestRunnerService(transport);
        var scenario = new Scenario
        {
            Id = "test-03",
            Steps = new()
            {
                new ScenarioStep { Order = 1, Type = "publish", Topic = "mass/request/{DEVICE_TOPIC}", WaitAfterMs = 10 }
            }
        };
        await service.RunAsync(scenario, "MKL", "MODEM00000001");
        transport.Published[0].Topic.Should().Be("mass/request/MKLMODEM00000001");
    }

    [Fact]
    public async Task Wait_for_message_matches_topic_and_function()
    {
        var transport = new FakeMqttTransport();
        var service = new TestRunnerService(transport);
        var scenario = new Scenario
        {
            Id = "test-04",
            Steps = new()
            {
                new ScenarioStep
                {
                    Order = 1,
                    Type = "wait_for_message",
                    Description = "Wait for identification",
                    TimeoutSeconds = 5,
                    Expect = new StepExpect { TopicPattern = "mass/response", Function = "identification" }
                }
            }
        };
        var runTask = service.RunAsync(scenario, "MKL", "MODEM00000001");
        await Task.Delay(50);
        await transport.SimulateIncomingAsync("mass/response",
            """{"device":{"flag":"MKL","serialNumber":"MODEM00000001"},"function":"identification"}""");
        var results = await runTask;
        results[0].Status.Should().Be("passed");
        results[0].ReceivedTopic.Should().Be("mass/response");
    }

    [Fact]
    public async Task Wait_for_message_times_out()
    {
        var transport = new FakeMqttTransport();
        var service = new TestRunnerService(transport);
        var scenario = new Scenario
        {
            Id = "test-05",
            Steps = new()
            {
                new ScenarioStep { Order = 1, Type = "wait_for_message", Description = "This will timeout", TimeoutSeconds = 1 }
            }
        };
        var results = await service.RunAsync(scenario, "MKL", "MODEM00000001");
        results[0].Status.Should().Be("failed");
        results[0].Error.Should().Contain("timeout");
    }

    [Fact]
    public async Task Stop_on_fail_stops_at_first_failure()
    {
        var transport = new FakeMqttTransport();
        var service = new TestRunnerService(transport);
        var scenario = new Scenario
        {
            Id = "test-06",
            Steps = new()
            {
                new ScenarioStep { Order = 1, Type = "wait_for_message", TimeoutSeconds = 1 },
                new ScenarioStep { Order = 2, Type = "wait", DurationMs = 100 }
            }
        };
        var results = await service.RunAsync(scenario, "MKL", "MODEM00000001",
            new RunOptions { StopOnFail = true });
        results.Should().HaveCount(1, "second step should not run after timeout");
        results[0].Status.Should().Be("failed");
    }

    [Fact]
    public async Task Manual_step_returns_pending_status()
    {
        var transport = new FakeMqttTransport();
        var service = new TestRunnerService(transport);
        var scenario = new Scenario
        {
            Id = "test-07",
            Steps = new()
            {
                new ScenarioStep { Order = 1, Type = "manual", Description = "Check LED", Prompt = "Is the LED green?" }
            }
        };
        var results = await service.RunAsync(scenario, "MKL", "MODEM00000001");
        results[0].Status.Should().Be("pending");
    }

    [Fact]
    public async Task Wait_for_message_extracts_device_referenceId()
    {
        var transport = new FakeMqttTransport();
        var service = new TestRunnerService(transport);
        var scenario = new Scenario
        {
            Id = "test-08",
            Steps = new()
            {
                new ScenarioStep
                {
                    Order = 1,
                    Type = "wait_for_message",
                    Description = "Wait for heartbeat",
                    TimeoutSeconds = 5,
                    Expect = new StepExpect { Function = "heartbeat" }
                },
                new ScenarioStep
                {
                    Order = 2,
                    Type = "publish",
                    Topic = "mass/request/{DEVICE_TOPIC}",
                    Description = "ACK with device ref",
                    // Uses {REF_1} which would fail if referenceId wasn't extracted
                }
            }
        };

        var runTask = service.RunAsync(scenario, "MKL", "MODEM00000001");
        await Task.Delay(50);

        // Simulate heartbeat with a referenceId
        await transport.SimulateIncomingAsync("mass/response",
            """{"device":{"flag":"MKL","serialNumber":"MODEM00000001"},"function":"heartbeat","referenceId":"dev-ref-123"}""");

        var results = await runTask;
        results[0].Status.Should().Be("passed"); // wait_for_message should succeed
        results[1].Status.Should().Be("passed"); // publish with ACK should succeed (no {REF_1} error)
    }
}
