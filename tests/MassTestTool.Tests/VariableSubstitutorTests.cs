using System;
using System.Text.Json;
using FluentAssertions;
using MassTestTool.Services;
using Xunit;

namespace MassTestTool.Tests;

public class VariableSubstitutorTests
{
    [Fact]
    public void Replaces_device_flag()
    {
        var vs = new VariableSubstitutor("MKL", "MODEM00000001");
        vs.Replace("{DEVICE_FLAG}_test").Should().Be("MKL_test");
    }

    [Fact]
    public void Replaces_device_serial()
    {
        var vs = new VariableSubstitutor("MKL", "MODEM00000001");
        vs.Replace("device/{DEVICE_SERIAL}").Should().Be("device/MODEM00000001");
    }

    [Fact]
    public void Replaces_device_topic()
    {
        var vs = new VariableSubstitutor("MKL", "MODEM00000001");
        vs.Replace("mass/request/{DEVICE_TOPIC}").Should().Be("mass/request/MKLMODEM00000001");
    }

    [Fact]
    public void Replaces_reference_variables()
    {
        var vs = new VariableSubstitutor("MKL", "MODEM00000001");
        vs.SetReference(1, "ref-aaa");
        vs.SetReference(2, "ref-bbb");
        vs.Replace("{REF_1}").Should().Be("ref-aaa");
        vs.Replace("{REF_2}").Should().Be("ref-bbb");
    }

    [Fact]
    public void Replaces_last_ref()
    {
        var vs = new VariableSubstitutor("MKL", "MODEM00000001");
        vs.SetReference(3, "ref-zzz");
        vs.Replace("{LAST_REF}").Should().Be("ref-zzz");
    }

    [Fact]
    public void Replaces_timestamp()
    {
        var vs = new VariableSubstitutor("MKL", "MODEM00000001");
        var result = vs.Replace("ts={TIMESTAMP}");
        result.Should().Match("ts=????-??-??T*");
    }

    [Fact]
    public void Replaces_variables_in_json_payload()
    {
        var vs = new VariableSubstitutor("MKL", "MODEM00000001");
        var json = """{"device":{"flag":"{DEVICE_FLAG}","serial":"{DEVICE_SERIAL}"}}""";
        var result = vs.Replace(json);
        using var doc = JsonDocument.Parse(result);
        doc.RootElement.GetProperty("device").GetProperty("flag").GetString().Should().Be("MKL");
        doc.RootElement.GetProperty("device").GetProperty("serial").GetString().Should().Be("MODEM00000001");
    }

    [Fact]
    public void Throws_on_unknown_variable()
    {
        var vs = new VariableSubstitutor("MKL", "MODEM00000001");
        var act = () => vs.Replace("prefix/{UNKNOWN_VAR}/suffix");
        act.Should().Throw<ArgumentException>().WithMessage("*UNKNOWN_VAR*");
    }
}
