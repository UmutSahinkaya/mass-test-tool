using System;
using System.Text.Json;
using System.Threading.Tasks;
using FluentAssertions;
using MassTestTool.Services;
using Xunit;

namespace MassTestTool.Tests;

public class MqttConnectionServiceTests
{
    [Fact]
    public void Constructor_requires_host()
    {
        var act = () => new MqttConnectionService("", 1883, "test-client");
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Constructor_accepts_valid_config()
    {
        var act = () => new MqttConnectionService("localhost", 1883, "test-client");
        act.Should().NotThrow();
    }

    [Fact]
    public void Topic_for_request_is_well_formed()
    {
        var svc = new MqttConnectionService("localhost", 1883, "test-client");
        var topic = svc.GetRequestTopic("MKL", "MODEM00000001");
        topic.Should().Be("mass/request/MKLMODEM00000001");
    }
}
