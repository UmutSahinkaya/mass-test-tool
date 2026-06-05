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

    [Theory]
    [InlineData("scenario-01", "Cihaz Tanıma", 5, "wait_for_message")]
    [InlineData("scenario-02", "Nabız", 4, "wait_for_message")]
    [InlineData("scenario-03", "Readout", 4, "publish")]
    [InlineData("scenario-04", "OBIS", 4, "publish")]
    [InlineData("scenario-05", "Listele", 4, "publish")]
    [InlineData("scenario-06", "Çalıştır", 4, "publish")]
    [InlineData("scenario-07", "Takvim Ekle", 4, "publish")]
    [InlineData("scenario-08", "Takvimsel", 4, "publish")]
    [InlineData("scenario-09", "Listele", 4, "publish")]
    [InlineData("scenario-10", "Takvim Sil", 4, "publish")]
    [InlineData("scenario-11", "Yönerge Sil", 4, "publish")]
    [InlineData("scenario-12", "Alarm", 5, "wait_for_message")]
    [InlineData("scenario-13", "Log", 4, "publish")]
    [InlineData("scenario-14", "Tekrar Tara", 4, "publish")]
    [InlineData("scenario-15", "Geçiş", 4, "publish")]
    [InlineData("scenario-16", "Röle", 8, "publish")]
    [InlineData("scenario-17", "Reset", 8, "publish")]
    [InlineData("scenario-18", "Bildirim", 4, "publish")]
    [InlineData("scenario-19", "Script", 4, "publish")]
    public async Task Loads_and_validates_all_scenarios(
        string id, string nameContains, int expectedSteps, string firstStepType)
    {
        var scenario = await _service.LoadAsync(id);

        scenario.Id.Should().Be(id);
        scenario.Name.Should().Contain(nameContains);
        scenario.RequiresDevice.Should().BeTrue();
        scenario.Steps.Should().HaveCount(expectedSteps);

        // First step type must match expected pattern
        scenario.Steps[0].Type.Should().Be(firstStepType);

        // Every step must have order, type, description
        for (int i = 0; i < scenario.Steps.Count; i++)
        {
            var step = scenario.Steps[i];
            step.Order.Should().Be(i + 1);
            step.Type.Should().NotBeNullOrEmpty();
            step.Description.Should().NotBeNullOrEmpty();
        }

        // Verify every ACK publish has {LAST_REF} and function "ack"
        var ackSteps = scenario.Steps.Where(s =>
            s.Type == "publish" && s.Payload?.ValueKind == System.Text.Json.JsonValueKind.Object);
        foreach (var ack in ackSteps)
        {
            var raw = ack.Payload!.Value.GetRawText();
            if (raw.Contains("\"ack\""))
            {
                raw.Should().Contain("{LAST_REF}");
            }
        }

        // Every wait_for_message must have expect criteria
        foreach (var wfm in scenario.Steps.Where(s => s.Type == "wait_for_message"))
        {
            wfm.Expect.Should().NotBeNull();
            wfm.Expect!.Function.Should().NotBeNullOrEmpty();
        }
    }
}
