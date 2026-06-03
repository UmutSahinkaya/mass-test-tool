using System;
using System.IO;
using System.Threading.Tasks;
using FluentAssertions;
using MassTestTool.Services;
using Xunit;

namespace MassTestTool.Tests;

public class ScenarioServiceTests
{
    private readonly ScenarioService _service = new();

    [Fact]
    public async Task Loads_valid_scenario()
    {
        var scenario = await _service.LoadAsync("scenario-01");

        scenario.Id.Should().Be("scenario-01");
        scenario.Name.Should().Contain("identification");
        scenario.RequiresDevice.Should().BeTrue();
        scenario.Steps.Should().HaveCount(5);

        scenario.Steps[0].Type.Should().Be("wait_for_message");
        scenario.Steps[0].Expect.Should().NotBeNull();
        scenario.Steps[0].Expect!.TopicPattern.Should().Be("mass/response");
        scenario.Steps[0].Expect!.Function.Should().Be("identification");

        scenario.Steps[1].Type.Should().Be("publish");
        scenario.Steps[1].Topic.Should().Contain("{DEVICE_FLAG}");

        scenario.Steps[2].Type.Should().Be("wait");
        scenario.Steps[2].DurationMs.Should().Be(1000);

        scenario.Steps[3].Type.Should().Be("assert");

        scenario.Steps[4].Type.Should().Be("manual");
        scenario.Steps[4].Prompt.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task Throws_on_missing_file()
    {
        var act = () => _service.LoadAsync("nonexistent-scenario");
        await act.Should().ThrowAsync<FileNotFoundException>();
    }
}
