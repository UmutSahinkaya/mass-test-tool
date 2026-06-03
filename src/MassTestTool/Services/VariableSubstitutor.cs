using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace MassTestTool.Services;

public sealed class VariableSubstitutor
{
    private readonly string _deviceFlag;
    private readonly string _deviceSerial;
    private readonly string _deviceTopic;
    private readonly Dictionary<int, string> _references = new();
    private int _lastRefIndex;

    private static readonly Regex VarPattern = new(@"\{(\w+)\}", RegexOptions.Compiled);

    public VariableSubstitutor(string deviceFlag, string deviceSerial)
    {
        _deviceFlag = deviceFlag;
        _deviceSerial = deviceSerial;
        _deviceTopic = $"{deviceFlag}{deviceSerial}";
    }

    public void SetReference(int index, string referenceId)
    {
        _references[index] = referenceId;
        _lastRefIndex = Math.Max(_lastRefIndex, index);
    }

    public string Replace(string input)
    {
        return VarPattern.Replace(input, match =>
        {
            var name = match.Groups[1].Value;
            return name switch
            {
                "DEVICE_FLAG" => _deviceFlag,
                "DEVICE_SERIAL" => _deviceSerial,
                "DEVICE_TOPIC" => _deviceTopic,
                "LAST_REF" => _lastRefIndex > 0
                    ? _references[_lastRefIndex]
                    : throw new ArgumentException("LAST_REF requested but no references set."),
                "TIMESTAMP" => DateTime.UtcNow.ToString("o"),
                _ when name.StartsWith("REF_") && int.TryParse(name[4..], out var idx) =>
                    _references.TryGetValue(idx, out var val)
                        ? val
                        : throw new ArgumentException($"Variable {{{name}}} has no value set."),
                _ => throw new ArgumentException($"Unknown variable: {{{name}}}")
            };
        });
    }
}
