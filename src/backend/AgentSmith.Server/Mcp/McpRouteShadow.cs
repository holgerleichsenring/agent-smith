using System.Text.Json;

namespace AgentSmith.Server.Mcp;

/// <summary>
/// 2026-11-29-c7c2b: whether a call's path values would land on another route than the one bound. Routing ranks a
/// literal segment above a parameter, so read_run run_id=spend would reach GET /api/runs/spend; a mapped template of
/// the same method that matches the filled path and has a literal where the bound template has a parameter wins, and
/// the call is refused naming it.
/// </summary>
internal sealed class McpRouteShadow(McpRouteMetadata routes)
{
    public string? Shadowing(McpCall call)
    {
        var bound = Segments(call.Binding.Template);
        var filled = bound.Select(segment => IsParameter(segment) ? ValueOf(call, Name(segment)) : segment).ToList();
        return routes.Templates(call.Binding.Method)
            .Where(template => template != call.Binding.Template)
            .FirstOrDefault(template => Outranks(Segments(template), bound, filled));
    }

    private static bool Outranks(IReadOnlyList<string> other, IReadOnlyList<string> bound, IReadOnlyList<string?> filled) =>
        other.Count == bound.Count
        && other.Select((segment, i) => IsParameter(segment) || string.Equals(segment, filled[i], StringComparison.OrdinalIgnoreCase)).All(m => m)
        && other.Select((segment, i) => !IsParameter(segment) && IsParameter(bound[i])).Any(l => l);

    private static string? ValueOf(McpCall call, string key)
    {
        var argument = call.Binding.Arguments.FirstOrDefault(a => a.Source == McpArgumentSource.Path && a.Key == key);
        if (argument is null) return null;
        if (argument.IsFixed) return argument.FixedValue;
        return call.Arguments.TryGetValue(argument.Name!, out var value)
            ? value.ValueKind == JsonValueKind.String ? value.GetString() : value.GetRawText()
            : null;
    }

    private static IReadOnlyList<string> Segments(string template) => template.Trim('/').Split('/');

    private static bool IsParameter(string segment) => segment.StartsWith('{');

    private static string Name(string segment) => segment.Trim('{', '}').Split(':', '?')[0];
}
