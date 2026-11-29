using System.Text.Json.Nodes;

namespace AgentSmith.Server.Mcp;

/// <summary>
/// 2026-11-29-c7c2b: a route's JSON without what carries nothing — null members, empty strings, arrays and objects
/// (an object emptied that way included) — written minified. Array elements keep their positions; nothing with a
/// value is dropped, so the result still is the route's answer.
/// </summary>
internal sealed class McpJsonCompactor
{
    public JsonNode? Compact(JsonNode? node) => node switch
    {
        JsonObject o => CompactObject(o),
        JsonArray a => new JsonArray([.. a.Select(Compact)]),
        _ => node?.DeepClone(),
    };

    private JsonObject CompactObject(JsonObject source)
    {
        var target = new JsonObject();
        foreach (var (name, value) in source)
            if (Compact(value) is { } kept && !IsEmpty(kept)) target[name] = kept;
        return target;
    }

    private static bool IsEmpty(JsonNode node) => node switch
    {
        JsonObject o => o.Count == 0,
        JsonArray a => a.Count == 0,
        JsonValue v => v.TryGetValue<string>(out var text) && text.Length == 0,
        _ => false,
    };
}
