using System.Text.Json;

namespace AgentSmith.Server.Mcp;

/// <summary>
/// 2026-11-29-c7c2b: turns a tool call's arguments into one binding's call. The selector picks the binding; an
/// argument that binding does not take is refused naming the ones it takes, and a path parameter left out is refused
/// naming it — so nothing the caller passed is silently dropped.
/// </summary>
internal sealed class McpCallResolver
{
    public McpCallResolution Resolve(McpTool tool, IReadOnlyDictionary<string, JsonElement>? arguments)
    {
        var given = arguments ?? new Dictionary<string, JsonElement>();
        var value = tool.Selector is { } selector && given.TryGetValue(selector, out var chosen) ? Text(chosen) : null;
        if (tool.BindingFor(value) is not { } binding)
            return Refused($"{tool.Name} takes {tool.Selector} as one of: {string.Join(", ", tool.Values)}.");
        var passed = given.Where(a => a.Key != tool.Selector && a.Value.ValueKind != JsonValueKind.Null)
            .ToDictionary(a => a.Key, a => a.Value, StringComparer.Ordinal);
        var unknown = passed.Keys.Where(name => !binding.Takes.Contains(name, StringComparer.Ordinal)).ToList();
        if (unknown.Count > 0) return Refused($"{Named(tool, binding)} takes no {string.Join(", ", unknown)}; {Offers(binding)}");
        var missing = binding.Arguments.Where(a => a is { IsFixed: false, Source: McpArgumentSource.Path })
            .Select(a => a.Name!).Where(name => !passed.TryGetValue(name, out var v) || !IsSegment(Text(v))).ToList();
        return missing.Count > 0
            ? Refused($"{Named(tool, binding)} needs {string.Join(", ", missing)} as a non-empty value.")
            : new McpCallResolution(new McpCall(binding, passed), null);
    }

    private static string Named(McpTool tool, McpBinding binding) =>
        binding.Value is null ? tool.Name : $"{tool.Name} {tool.Selector}={binding.Value}";

    private static string Offers(McpBinding binding) =>
        binding.Takes.Count == 0 ? "it takes no other argument." : $"it takes {string.Join(", ", binding.Takes)}.";

    // A dot segment would resolve to another route than the one bound, so it is not a value.
    private static bool IsSegment(string? value) => !string.IsNullOrWhiteSpace(value) && value is not ("." or "..");

    private static string? Text(JsonElement value) =>
        value.ValueKind == JsonValueKind.String ? value.GetString() : value.GetRawText();

    private static McpCallResolution Refused(string reason) => new(null, reason);
}
