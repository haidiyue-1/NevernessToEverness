using System;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Neverness.Plugin;

public static class ProviderUtil
{
    public static string Param(JsonObject p, params string[] keys)
    {
        foreach (string key in keys)
        {
            if (p[key] is JsonNode node && node.GetValueKind() == JsonValueKind.String)
            {
                string value = node.GetValue<string>()?.Trim() ?? "";
                if (value.Length > 0) return value;
            }
        }
        return "";
    }

    public static int GetInt(JsonElement obj, string name)
        => obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(name, out var v)
           && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out int n) ? n : -1;

    public static long GetLong(JsonElement obj, string name)
        => obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(name, out var v)
           && v.ValueKind == JsonValueKind.Number && v.TryGetInt64(out long n) ? n : -1;

    public static string GetString(JsonElement obj, string name)
        => obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(name, out var v)
           && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
}

public static class ProviderEnvelope
{
    public static string Success(object? result)
    {
        var node = JsonSerializer.SerializeToNode(result) ?? new JsonObject();
        var envelope = new JsonObject { ["ok"] = true, ["result"] = node };
        if (node is JsonObject objNode && objNode["toast"] is JsonObject toast)
        {
            envelope["toast"] = toast.DeepClone();
            objNode.Remove("toast");
        }
        return envelope.ToJsonString();
    }

    public static string Error(string code, string message, bool toast = false)
    {
        var envelope = new JsonObject
        {
            ["ok"] = false,
            ["error"] = new JsonObject { ["code"] = code, ["message"] = message },
        };
        if (toast)
        {
            envelope["toast"] = new JsonObject { ["message"] = message, ["severity"] = "error" };
        }
        return envelope.ToJsonString();
    }
}
