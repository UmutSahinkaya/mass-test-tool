using System.Text.Json;
using FluentAssertions;
using MassTestTool.Services;
using Xunit;

namespace MassTestTool.Tests;

public class JsonPathEvaluatorTests
{
    private const string SampleJson = """
    {
      "device": { "flag": "MKL", "serialNumber": "MODEM00000001" },
      "function": "identification",
      "response": {
        "registered": false,
        "success": true,
        "count": 5,
        "version": "1.2.3"
      }
    }
    """;

    [Fact]
    public void Equality_check_passes()
    {
        JsonPathEvaluator.Evaluate(SampleJson, "$.response.registered == false")
            .Should().BeTrue();
    }

    [Fact]
    public void Equality_check_fails()
    {
        JsonPathEvaluator.Evaluate(SampleJson, "$.response.registered == true")
            .Should().BeFalse();
    }

    [Fact]
    public void Not_equal_check_passes()
    {
        JsonPathEvaluator.Evaluate(SampleJson, "$.response.version != \"1.0.0\"")
            .Should().BeTrue();
    }

    [Fact]
    public void Greater_than_check()
    {
        JsonPathEvaluator.Evaluate(SampleJson, "$.response.count > 3")
            .Should().BeTrue();
    }

    [Fact]
    public void Truthy_check_true_value()
    {
        JsonPathEvaluator.Evaluate(SampleJson, "$.response.success")
            .Should().BeTrue();
    }

    [Fact]
    public void Truthy_check_false_value()
    {
        JsonPathEvaluator.Evaluate(SampleJson, "$.response.registered")
            .Should().BeFalse();
    }

    [Fact]
    public void Non_existent_path_returns_false()
    {
        JsonPathEvaluator.Evaluate(SampleJson, "$.response.nonexistent")
            .Should().BeFalse();
    }

    [Fact]
    public void String_equality_check()
    {
        JsonPathEvaluator.Evaluate(SampleJson, "$.function == \"identification\"")
            .Should().BeTrue();
    }
}
