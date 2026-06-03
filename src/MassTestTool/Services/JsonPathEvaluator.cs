using System;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace MassTestTool.Services;

public static class JsonPathEvaluator
{
    private static readonly Regex ExprPattern = new(
        @"^(\$\.\S+?)\s*(==|!=|>=|<=|>|<)\s*(.+)$",
        RegexOptions.Compiled);

    public static bool Evaluate(string json, string expression)
    {
        var match = ExprPattern.Match(expression);
        if (match.Success)
        {
            var path = match.Groups[1].Value;
            var op = match.Groups[2].Value;
            var rawExpected = match.Groups[3].Value;

            var actualNode = Navigate(json, path);
            if (actualNode is null) return false;

            var expected = ParseValue(rawExpected);
            return Compare(actualNode, expected, op);
        }

        var node = Navigate(json, expression.Trim());
        if (node is null) return false;

        return node.GetValueKind() switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Null => false,
            JsonValueKind.Number => node.GetValue<double>() != 0,
            JsonValueKind.String => node.GetValue<string>()?.Length > 0,
            _ => true
        };
    }

    private static JsonNode? Navigate(string json, string jsonPath)
    {
        var segments = jsonPath.TrimStart('$').TrimStart('.').Split('.');
        var root = JsonNode.Parse(json);
        JsonNode? current = root;
        foreach (var seg in segments)
        {
            if (current is JsonObject obj && obj.TryGetPropertyValue(seg, out var next))
                current = next;
            else
                return null;
        }
        return current;
    }

    private static object? ParseValue(string raw)
    {
        raw = raw.Trim();
        if (raw == "true") return true;
        if (raw == "false") return false;
        if (raw == "null") return null;
        if ((raw.StartsWith('"') && raw.EndsWith('"')) ||
            (raw.StartsWith('\'') && raw.EndsWith('\'')))
            return raw[1..^1];
        if (double.TryParse(raw, NumberStyles.Any, CultureInfo.InvariantCulture, out var num))
            return num;
        return raw;
    }

    private static bool Compare(JsonNode? node, object? expected, string op)
    {
        if (node is null) return op == "==" && expected is null;

        var kind = node.GetValueKind();
        object? actual = kind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Null => null,
            JsonValueKind.Number => node.GetValue<double>(),
            JsonValueKind.String => node.GetValue<string>(),
            _ => node.ToJsonString()
        };

        if (actual is null && expected is null) return op is "==" or ">=" or "<=";

        return op switch
        {
            "==" => Equals(actual, expected),
            "!=" => !Equals(actual, expected),
            ">" => CompareNumeric(actual, expected) > 0,
            "<" => CompareNumeric(actual, expected) < 0,
            ">=" => CompareNumeric(actual, expected) >= 0,
            "<=" => CompareNumeric(actual, expected) <= 0,
            _ => false
        };
    }

    private static int CompareNumeric(object? a, object? b)
    {
        var da = Convert.ToDouble(a, CultureInfo.InvariantCulture);
        var db = Convert.ToDouble(b, CultureInfo.InvariantCulture);
        return da.CompareTo(db);
    }
}
