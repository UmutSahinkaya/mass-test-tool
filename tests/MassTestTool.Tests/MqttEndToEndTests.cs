using System;
using System.Text.Json;
using System.Threading.Tasks;
using FluentAssertions;
using MassTestTool.Services;
using MassTestTool.Services.Models;
using Xunit;

namespace MassTestTool.Tests;

/// <summary>
/// True end-to-end tests: real MQTT broker (mosquitto on localhost:1883)
/// must be running. These simulate a MASS device responding to Head-End requests.
/// </summary>
public class MqttEndToEndTests : IAsyncDisposable
{
    private readonly MqttConnectionService _mqtt;
    private readonly TestRunnerService _runner;
    private readonly string _prefix = $"e2e-{Guid.NewGuid():N}"[..12];

    // Simulated device identity matching what our scenarios expect
    private const string DeviceFlag = "MKL";
    private const string DeviceSerial = "MODEM00000001";
    private string DeviceTopic => $"{DeviceFlag}{DeviceSerial}";

    public MqttEndToEndTests()
    {
        _mqtt = new MqttConnectionService("localhost", 1883, $"e2e-runner-{Guid.NewGuid():N}"[..16], _prefix);
        _runner = new TestRunnerService(_mqtt);
    }

    [Fact]
    public async Task Scenario_02_heartbeat_push_flows_end_to_end()
    {
        // 1) Connect Head-End
        await _mqtt.ConnectAsync();

        // 2) Simulate device sending heartbeat (push scenario)
        var heartbeatJson = JsonSerializer.Serialize(new
        {
            device = new { flag = DeviceFlag, serialNumber = DeviceSerial },
            function = "heartbeat",
            referenceId = "dev-ref-hb-001"
        });

        // 3) Run scenario-02 which waits for heartbeat then ACKs
        var scenario = new Scenario
        {
            Id = "e2e-hb",
            Name = "E2E Heartbeat",
            Description = "Real MQTT heartbeat test",
            RequiresDevice = true,
            Steps = new()
            {
                new ScenarioStep
                {
                    Order = 1,
                    Type = "wait_for_message",
                    Description = "Wait for heartbeat",
                    TimeoutSeconds = 10,
                    Expect = new StepExpect
                    {
                        TopicPattern = _prefix,
                        Function = "heartbeat"
                    }
                },
                new ScenarioStep
                {
                    Order = 2,
                    Type = "publish",
                    Description = "Send ACK",
                    Topic = $"{_prefix}/request/{DeviceTopic}",
                    WaitAfterMs = 100
                },
                new ScenarioStep
                {
                    Order = 3,
                    Type = "assert",
                    Description = "Verify ACK was function ack",
                    Validate = "$.function == \"ack\""
                }
            }
        };

        // 4) Start the test run
        var runTask = _runner.RunAsync(scenario, DeviceFlag, DeviceSerial);

        // 5) Give the test runner time to subscribe, then send heartbeat
        await Task.Delay(200);
        await _mqtt.PublishAsync($"{_prefix}/response", heartbeatJson);

        // 6) Wait for completion
        var results = await runTask;

        // 7) Assert all steps passed
        results.Should().HaveCount(3);
        results[0].Status.Should().Be("passed", "heartbeat should be received");
        results[0].ReceivedPayload.Should().Contain("heartbeat");
        results[1].Status.Should().Be("passed", "ACK should be published");
        results[2].Status.Should().Be("passed", "assert should pass");
    }

    [Fact]
    public async Task Scenario_03_directive_add_request_response_end_to_end()
    {
        await _mqtt.ConnectAsync();

        var scenario = new Scenario
        {
            Id = "e2e-directive",
            Name = "E2E Directive Add",
            Description = "Real MQTT directive add test",
            RequiresDevice = true,
            Steps = new()
            {
                new ScenarioStep
                {
                    Order = 1,
                    Type = "publish",
                    Description = "Add directive",
                    Topic = $"{_prefix}/request/{DeviceTopic}",
                    Payload = JsonSerializer.SerializeToElement(new
                    {
                        device = new { flag = DeviceFlag, serialNumber = DeviceSerial },
                        function = "directive",
                        referenceId = "{TIMESTAMP}",
                        requestMethod = "add",
                        directive = new { type = "shortReadout", period = 15 }
                    }),
                    WaitAfterMs = 500
                },
                new ScenarioStep
                {
                    Order = 2,
                    Type = "wait_for_message",
                    Description = "Wait for directive response",
                    TimeoutSeconds = 10,
                    Expect = new StepExpect
                    {
                        TopicPattern = _prefix,
                        Function = "directive",
                        Validate = "$.response.success == true"
                    }
                },
                new ScenarioStep
                {
                    Order = 3,
                    Type = "publish",
                    Description = "Send ACK",
                    Topic = $"{_prefix}/request/{DeviceTopic}",
                    WaitAfterMs = 100
                },
                new ScenarioStep
                {
                    Order = 4,
                    Type = "assert",
                    Description = "Verify ACK",
                    Validate = "$.function == \"ack\""
                }
            }
        };

        // Start test run — step 1 publishes, step 2 waits
        var runTask = _runner.RunAsync(scenario, DeviceFlag, DeviceSerial);

        // Wait for step 1 (publish with WaitAfterMs=500) to complete
        // and step 2 (wait_for_message) to begin listening
        await Task.Delay(800);
        var deviceResponse = JsonSerializer.Serialize(new
        {
            device = new { flag = DeviceFlag, serialNumber = DeviceSerial },
            function = "directive",
            referenceId = "dev-ref-directive-001",
            response = new { success = true, directiveId = "1" }
        });
        await _mqtt.PublishAsync($"{_prefix}/response", deviceResponse);

        var results = await runTask;

        results.Should().HaveCount(4);
        results[0].Status.Should().Be("passed", "directive request published");
        results[1].Status.Should().Be("passed", "directive response received");
        results[2].Status.Should().Be("passed", "ACK published");
        results[3].Status.Should().Be("passed", "ACK validated");
    }

    [Fact]
    public async Task Scenario_14_rescanMeters_end_to_end()
    {
        await _mqtt.ConnectAsync();

        var scenario = new Scenario
        {
            Id = "e2e-rescan",
            Name = "E2E Rescan Meters",
            Description = "Real MQTT rescanMeters test",
            RequiresDevice = true,
            Steps = new()
            {
                new ScenarioStep
                {
                    Order = 1,
                    Type = "publish",
                    Description = "Request rescan",
                    Topic = $"{_prefix}/request/{DeviceTopic}",
                    Payload = JsonSerializer.SerializeToElement(new
                    {
                        device = new { flag = DeviceFlag, serialNumber = DeviceSerial },
                        function = "rescanMeters",
                        referenceId = "{TIMESTAMP}"
                    }),
                    WaitAfterMs = 500
                },
                new ScenarioStep
                {
                    Order = 2,
                    Type = "wait_for_message",
                    Description = "Wait for rescan response",
                    TimeoutSeconds = 10,
                    Expect = new StepExpect
                    {
                        TopicPattern = _prefix,
                        Function = "rescanMeters",
                        Validate = "$.response.meters"
                    }
                },
                new ScenarioStep
                {
                    Order = 3,
                    Type = "publish",
                    Description = "Send ACK",
                    Topic = $"{_prefix}/request/{DeviceTopic}",
                    WaitAfterMs = 100
                },
                new ScenarioStep
                {
                    Order = 4,
                    Type = "assert",
                    Description = "Verify ACK",
                    Validate = "$.function == \"ack\""
                }
            }
        };

        var runTask = _runner.RunAsync(scenario, DeviceFlag, DeviceSerial);

        // Wait for step 1 to complete and step 2 to begin waiting
        await Task.Delay(800);
        var deviceResponse = JsonSerializer.Serialize(new
        {
            device = new { flag = DeviceFlag, serialNumber = DeviceSerial },
            function = "rescanMeters",
            referenceId = "dev-ref-rescan-001",
            response = new
            {
                success = true,
                executionDate = "2026-06-04T12:00:00",
                meters = new[]
                {
                    new { brand = "MAKEL", serialNumber = "23660088", protocol = "DLMS", type = "TH", serialPort = "RS485-1", initBaud = 9600, fixBaud = false }
                }
            }
        });
        await _mqtt.PublishAsync($"{_prefix}/response", deviceResponse);

        var results = await runTask;

        results.Should().HaveCount(4);
        results[0].Status.Should().Be("passed");
        results[1].Status.Should().Be("passed", "rescanMeters response received");
        results[1].ReceivedPayload.Should().Contain("rescanMeters");
        results[2].Status.Should().Be("passed");
        results[3].Status.Should().Be("passed");
    }

    [Fact]
    public async Task Scenario_16_relay_two_phase_end_to_end()
    {
        await _mqtt.ConnectAsync();

        var scenario = new Scenario
        {
            Id = "e2e-relay",
            Name = "E2E Relay Two-Phase",
            Description = "Real MQTT relay open+close test",
            RequiresDevice = true,
            Steps = new()
            {
                // Phase 1: Open
                new ScenarioStep { Order = 1, Type = "publish", Description = "Open relay", Topic = $"{_prefix}/request/{DeviceTopic}", Payload = JsonSerializer.SerializeToElement(new { device = new { flag = DeviceFlag, serialNumber = DeviceSerial }, function = "relay", referenceId = "{TIMESTAMP}", requestMethod = "open" }), WaitAfterMs = 500 },
                new ScenarioStep { Order = 2, Type = "wait_for_message", Description = "Wait open response", TimeoutSeconds = 10, Expect = new StepExpect { TopicPattern = _prefix, Function = "relay", Validate = "$.response.success == true" } },
                new ScenarioStep { Order = 3, Type = "publish", Description = "ACK open", Topic = $"{_prefix}/request/{DeviceTopic}", WaitAfterMs = 100 },
                // Phase 2: Close
                new ScenarioStep { Order = 4, Type = "publish", Description = "Close relay", Topic = $"{_prefix}/request/{DeviceTopic}", Payload = JsonSerializer.SerializeToElement(new { device = new { flag = DeviceFlag, serialNumber = DeviceSerial }, function = "relay", referenceId = "{TIMESTAMP}", requestMethod = "close" }), WaitAfterMs = 500 },
                new ScenarioStep { Order = 5, Type = "wait_for_message", Description = "Wait close response", TimeoutSeconds = 10, Expect = new StepExpect { TopicPattern = _prefix, Function = "relay", Validate = "$.response.success == true" } },
                new ScenarioStep { Order = 6, Type = "publish", Description = "ACK close", Topic = $"{_prefix}/request/{DeviceTopic}", WaitAfterMs = 100 },
                new ScenarioStep { Order = 7, Type = "assert", Description = "Verify ACK", Validate = "$.function == \"ack\"" }
            }
        };

        // Start test — step 1 publishes relay open, step 2 waits
        var runTask = _runner.RunAsync(scenario, DeviceFlag, DeviceSerial);

        // Wait for step 1 to complete and step 2 to begin waiting
        await Task.Delay(800);
        await _mqtt.PublishAsync($"{_prefix}/response", JsonSerializer.Serialize(new
        {
            device = new { flag = DeviceFlag, serialNumber = DeviceSerial },
            function = "relay",
            referenceId = "dev-ref-relay-open",
            response = new { success = true, action = "open", newState = "open" }
        }));

        // Wait for phase 1 to complete, then phase 2 publish happens
        await Task.Delay(800);

        // Simulate device: relay close response
        await _mqtt.PublishAsync($"{_prefix}/response", JsonSerializer.Serialize(new
        {
            device = new { flag = DeviceFlag, serialNumber = DeviceSerial },
            function = "relay",
            referenceId = "dev-ref-relay-close",
            response = new { success = true, action = "close", newState = "close" }
        }));

        var results = await runTask;

        results.Should().HaveCount(7);
        results[0].Status.Should().Be("passed");
        results[1].Status.Should().Be("passed", "relay open response");
        results[2].Status.Should().Be("passed");
        results[3].Status.Should().Be("passed");
        results[4].Status.Should().Be("passed", "relay close response");
        results[5].Status.Should().Be("passed");
        results[6].Status.Should().Be("passed");
    }

    /// <summary>
    /// Helper: runs a standard Req-Res scenario (publish request → wait response → ack → assert).
    /// </summary>
    private async Task RunReqResE2E(
        string id, string function, object requestPayload, object responseBody,
        string? validateExpr = "$.response.success == true",
        int timeoutSeconds = 10)
    {
        await _mqtt.ConnectAsync();

        var scenario = new Scenario
        {
            Id = $"e2e-{id}",
            Name = $"E2E {function}",
            Description = $"Real MQTT {function} test",
            RequiresDevice = true,
            Steps = new()
            {
                new ScenarioStep { Order = 1, Type = "publish", Description = $"Request {function}", Topic = $"{_prefix}/request/{DeviceTopic}", Payload = JsonSerializer.SerializeToElement(requestPayload), WaitAfterMs = 500 },
                new ScenarioStep { Order = 2, Type = "wait_for_message", Description = $"Wait {function} response", TimeoutSeconds = timeoutSeconds, Expect = new StepExpect { TopicPattern = _prefix, Function = function, Validate = validateExpr } },
                new ScenarioStep { Order = 3, Type = "publish", Description = "Send ACK", Topic = $"{_prefix}/request/{DeviceTopic}", WaitAfterMs = 100 },
                new ScenarioStep { Order = 4, Type = "assert", Description = "Verify ACK", Validate = "$.function == \"ack\"" }
            }
        };

        var runTask = _runner.RunAsync(scenario, DeviceFlag, DeviceSerial);
        await Task.Delay(800);

        await _mqtt.PublishAsync($"{_prefix}/response", JsonSerializer.Serialize(new
        {
            device = new { flag = DeviceFlag, serialNumber = DeviceSerial },
            function,
            referenceId = $"dev-ref-{id}",
            response = responseBody
        }));

        var results = await runTask;
        results.Should().HaveCount(4);
        results[0].Status.Should().Be("passed", $"{function} request published");
        results[1].Status.Should().Be("passed", $"{function} response received");
        results[2].Status.Should().Be("passed", "ACK published");
        results[3].Status.Should().Be("passed", "ACK validated");
    }

    // ═══════════════════════════════════════════════════════════════
    // Push Scenarios
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public async Task Scenario_01_identification_push_e2e()
    {
        await _mqtt.ConnectAsync();

        var scenario = new Scenario
        {
            Id = "e2e-ident",
            Name = "E2E Identification",
            Description = "Real MQTT identification test",
            RequiresDevice = true,
            Steps = new()
            {
                new ScenarioStep { Order = 1, Type = "wait_for_message", Description = "Wait identification", TimeoutSeconds = 10,
                    Expect = new StepExpect { TopicPattern = _prefix, Function = "identification", Validate = "$.response.registered == false" } },
                new ScenarioStep { Order = 2, Type = "publish", Description = "ACK", Topic = $"{_prefix}/request/{DeviceTopic}", WaitAfterMs = 100 },
                new ScenarioStep { Order = 3, Type = "assert", Description = "Verify ACK", Validate = "$.function == \"ack\"" }
            }
        };

        var runTask = _runner.RunAsync(scenario, DeviceFlag, DeviceSerial);
        await Task.Delay(200);
        await _mqtt.PublishAsync($"{_prefix}/response", JsonSerializer.Serialize(new
        {
            device = new { flag = DeviceFlag, serialNumber = DeviceSerial },
            function = "identification",
            referenceId = "dev-ref-ident-001",
            response = new { registered = false, brand = "MAKEL", model = "M100", firmware = "1.0", signal = 21 }
        }));

        var results = await runTask;
        results.Should().HaveCount(3);
        results[0].Status.Should().Be("passed", "identification received");
        results[0].ReceivedPayload.Should().Contain("identification");
        results[1].Status.Should().Be("passed");
        results[2].Status.Should().Be("passed");
    }

    [Fact]
    public async Task Scenario_12_alarm_push_e2e()
    {
        await _mqtt.ConnectAsync();

        var scenario = new Scenario
        {
            Id = "e2e-alarm",
            Name = "E2E Alarm",
            Description = "Real MQTT alarm test on mass/alarm topic",
            RequiresDevice = true,
            Steps = new()
            {
                new ScenarioStep { Order = 1, Type = "wait_for_message", Description = "Wait alarm", TimeoutSeconds = 10,
                    Expect = new StepExpect { TopicPattern = _prefix, Function = "alarm" } },
                new ScenarioStep { Order = 2, Type = "publish", Description = "ACK", Topic = $"{_prefix}/request/{DeviceTopic}", WaitAfterMs = 100 },
                new ScenarioStep { Order = 3, Type = "assert", Description = "Verify ACK", Validate = "$.function == \"ack\"" }
            }
        };

        var runTask = _runner.RunAsync(scenario, DeviceFlag, DeviceSerial);
        await Task.Delay(200);

        // Alarm comes on mass/alarm topic (not mass/response!)
        await _mqtt.PublishAsync($"{_prefix}/alarm", JsonSerializer.Serialize(new
        {
            device = new { flag = DeviceFlag, serialNumber = DeviceSerial },
            function = "alarm",
            referenceId = "dev-ref-alarm-001",
            response = new { alarmCode = "POWER_OUTAGE", description = "Power lost", timestamp = "2026-06-04T12:00:00Z" }
        }));

        var results = await runTask;
        results.Should().HaveCount(3);
        results[0].Status.Should().Be("passed", "alarm received on mass/alarm");
        results[0].ReceivedPayload.Should().Contain("alarm");
        results[1].Status.Should().Be("passed");
        results[2].Status.Should().Be("passed");
    }

    // ═══════════════════════════════════════════════════════════════
    // Request-Response Scenarios (simple)
    // ═══════════════════════════════════════════════════════════════

    // Helper: builds a request payload with device, function, referenceId + extras
    private static object Req(string function, object extras, string deviceFlag, string deviceSerial)
    {
        var node = System.Text.Json.Nodes.JsonObject.Create(
            System.Text.Json.JsonSerializer.SerializeToElement(new
            {
                device = new { flag = deviceFlag, serialNumber = deviceSerial },
                function,
                referenceId = "{TIMESTAMP}"
            }));
        var extraNode = System.Text.Json.Nodes.JsonObject.Create(
            System.Text.Json.JsonSerializer.SerializeToElement(extras));
        foreach (var (key, value) in extraNode!) node![key] = value?.DeepClone();
        return node!;
    }

    private object R(string function, object extras) => Req(function, extras, DeviceFlag, DeviceSerial);

    [Fact]
    public async Task Scenario_04_obis_list_e2e()
    {
        await RunReqResE2E("obis", "obis",
            R("obis", new { requestMethod = "get" }),
            new { success = true, obisList = new[] { "1.8.0", "1.8.1", "2.8.0" } },
            "$.response.obisList");
    }

    [Fact]
    public async Task Scenario_05_directive_list_e2e()
    {
        await RunReqResE2E("dir-list", "directive",
            R("directive", new { requestMethod = "list" }),
            new { success = true, directives = new[] { new { id = "1", type = "shortReadout", period = 15 } } },
            "$.response.directives");
    }

    [Fact]
    public async Task Scenario_06_execute_directive_e2e()
    {
        await RunReqResE2E("dir-exec", "directive",
            R("directive", new { requestMethod = "execute", directiveId = "1" }),
            new { success = true, directive = "1", executionDate = "2026-06-04T12:00:00Z" });
    }

    [Fact]
    public async Task Scenario_07_schedule_add_e2e()
    {
        await RunReqResE2E("sch-add", "schedule",
            R("schedule", new { requestMethod = "add", schedule = new { type = "periodic", interval = "daily", time = "00:00", obis = new[] { "1.8.0" } } }),
            new { success = true, scheduleId = "1" });
    }

    [Fact]
    public async Task Scenario_08_schedule_read_e2e()
    {
        await RunReqResE2E("sch-read", "schedule",
            R("schedule", new { requestMethod = "read", scheduleId = "1" }),
            new { success = true, data = new[] { new { timestamp = "2026-06-04T00:00:00Z" } } },
            "$.response.data");
    }

    [Fact]
    public async Task Scenario_09_schedule_list_e2e()
    {
        await RunReqResE2E("sch-list", "schedule",
            R("schedule", new { requestMethod = "list" }),
            new { success = true, schedules = new[] { new { id = "1", type = "periodic", interval = "daily" } } },
            "$.response.schedules");
    }

    [Fact]
    public async Task Scenario_10_schedule_delete_e2e()
    {
        await RunReqResE2E("sch-del", "schedule",
            R("schedule", new { requestMethod = "delete", scheduleId = "1" }),
            new { success = true });
    }

    [Fact]
    public async Task Scenario_11_directive_delete_e2e()
    {
        await RunReqResE2E("dir-del", "directive",
            R("directive", new { requestMethod = "delete", directiveId = "1" }),
            new { success = true });
    }

    [Fact]
    public async Task Scenario_13_log_e2e()
    {
        await RunReqResE2E("log", "log",
            R("log", new { requestMethod = "get", logType = "system", count = 100 }),
            new { success = true, logs = new[] { new { timestamp = "2026-06-04T12:00:00Z", level = "INFO", message = "System OK" } } },
            "$.response.logs");
    }

    [Fact]
    public async Task Scenario_15_transport_switch_e2e()
    {
        await RunReqResE2E("transport", "transport",
            R("transport", new { requestMethod = "switch", protocol = "tcp", host = "192.168.1.100", port = 5000 }),
            new { success = true, newProtocol = "tcp" });
    }

    [Fact]
    public async Task Scenario_18_notification_period_e2e()
    {
        await RunReqResE2E("notif", "notification",
            R("notification", new { requestMethod = "set", period = 60 }),
            new { success = true, period = 60 });
    }

    [Fact]
    public async Task Scenario_19_custom_script_e2e()
    {
        await RunReqResE2E("script", "script",
            R("script", new { requestMethod = "execute", scriptName = "test_script", parameters = new { } }),
            new { success = true, output = "executed" });
    }

    // ═══════════════════════════════════════════════════════════════
    // Complex Multi-Step
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public async Task Scenario_17_hard_reset_e2e()
    {
        await _mqtt.ConnectAsync();

        var scenario = new Scenario
        {
            Id = "e2e-reset",
            Name = "E2E Hard Reset",
            Description = "Real MQTT hard reset + re-identification test",
            RequiresDevice = true,
            Steps = new()
            {
                new ScenarioStep { Order = 1, Type = "publish", Description = "Hard reset", Topic = $"{_prefix}/request/{DeviceTopic}",
                    Payload = JsonSerializer.SerializeToElement(new { device = new { flag = DeviceFlag, serialNumber = DeviceSerial }, function = "reset", referenceId = "{TIMESTAMP}", requestMethod = "hardReset" }), WaitAfterMs = 500 },
                new ScenarioStep { Order = 2, Type = "wait_for_message", Description = "Reset ACK", TimeoutSeconds = 5,
                    Expect = new StepExpect { TopicPattern = _prefix, Function = "reset" } },
                new ScenarioStep { Order = 3, Type = "publish", Description = "ACK reset", Topic = $"{_prefix}/request/{DeviceTopic}", WaitAfterMs = 100 },
                new ScenarioStep { Order = 4, Type = "wait", Description = "Reboot wait (short for test)", DurationMs = 500 },
                new ScenarioStep { Order = 5, Type = "wait_for_message", Description = "Re-identification", TimeoutSeconds = 10,
                    Expect = new StepExpect { TopicPattern = _prefix, Function = "identification", Validate = "$.response.registered == false" } },
                new ScenarioStep { Order = 6, Type = "publish", Description = "ACK ident", Topic = $"{_prefix}/request/{DeviceTopic}", WaitAfterMs = 100 },
                new ScenarioStep { Order = 7, Type = "assert", Description = "Verify ACK", Validate = "$.function == \"ack\"" }
            }
        };

        var runTask = _runner.RunAsync(scenario, DeviceFlag, DeviceSerial);

        // Phase 1: Respond to reset
        await Task.Delay(800);
        await _mqtt.PublishAsync($"{_prefix}/response", JsonSerializer.Serialize(new
        {
            device = new { flag = DeviceFlag, serialNumber = DeviceSerial },
            function = "reset",
            referenceId = "dev-ref-reset-001",
            response = new { success = true, executionDate = "2026-06-04T12:00:00Z" }
        }));

        // Wait for reset ack + short reboot wait
        await Task.Delay(1200);

        // Phase 2: Send re-identification (device "rebooted")
        await _mqtt.PublishAsync($"{_prefix}/response", JsonSerializer.Serialize(new
        {
            device = new { flag = DeviceFlag, serialNumber = DeviceSerial },
            function = "identification",
            referenceId = "dev-ref-ident-post-reset",
            response = new { registered = false, brand = "MAKEL", model = "M100", firmware = "1.0", signal = 18 }
        }));

        var results = await runTask;
        results.Should().HaveCount(7);
        results[0].Status.Should().Be("passed", "reset request");
        results[1].Status.Should().Be("passed", "reset response");
        results[2].Status.Should().Be("passed", "reset ACK");
        results[3].Status.Should().Be("passed", "reboot wait");
        results[4].Status.Should().Be("passed", "re-identification");
        results[5].Status.Should().Be("passed", "ident ACK");
        results[6].Status.Should().Be("passed", "final assert");
    }

    public async ValueTask DisposeAsync()
    {
        await _mqtt.DisposeAsync();
    }
}
