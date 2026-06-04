using Bunit;
using FluentAssertions;
using MassTestTool.Components.Shared;

namespace MassTestTool.Tests;

/// <summary>bUnit component tests for the StepList Blazor component.</summary>
public class StepListTests : Bunit.TestContext
{
    [Fact]
    public void Passed_step_renders_step_passed_css_class()
    {
        // Arrange: a single step with "passed" status
        var steps = new List<StepDisplay>
        {
            new() { Order = 1, Description = "Power on device", Status = "passed" }
        };

        // Act: render the StepList component
        var cut = RenderComponent<StepList>(parameters => parameters
            .Add(p => p.Steps, steps));

        // Assert: the DOM contains an element with the step-passed CSS class
        var row = cut.Find(".step-passed");
        row.Should().NotBeNull();
    }

    [Fact]
    public void Failed_step_with_error_renders_error_message()
    {
        // Arrange: a failed step that carries an error message
        var steps = new List<StepDisplay>
        {
            new() { Order = 1, Description = "Check LED", Status = "failed", Error = "LED not lit" }
        };

        // Act: render the StepList component
        var cut = RenderComponent<StepList>(parameters => parameters
            .Add(p => p.Steps, steps));

        // Assert: the error message is visible in the DOM
        cut.Find(".step-error-msg").TextContent.Should().Contain("LED not lit");
    }

    [Fact]
    public void Three_steps_render_three_rows()
    {
        // Arrange: three steps of varying statuses
        var steps = new List<StepDisplay>
        {
            new() { Order = 1, Description = "Step one",   Status = "passed"  },
            new() { Order = 2, Description = "Step two",   Status = "failed"  },
            new() { Order = 3, Description = "Step three", Status = "pending" }
        };

        // Act: render the StepList component
        var cut = RenderComponent<StepList>(parameters => parameters
            .Add(p => p.Steps, steps));

        // Assert: exactly three step-row elements are rendered
        cut.FindAll(".step-row").Count.Should().Be(3);
    }
}
