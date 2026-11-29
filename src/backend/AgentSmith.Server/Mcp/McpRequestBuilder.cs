using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace AgentSmith.Server.Mcp;

/// <summary>
/// 2026-11-29-c7c2b: the HTTP request a resolved call makes — the template's path parameters filled and escaped, the
/// query and body fields set, fixed values included. Pure: the invoker adds the address and the caller's credential.
/// </summary>
internal sealed partial class McpRequestBuilder
{
    public HttpRequestMessage Build(McpCall call, Uri server)
    {
        var sent = call.Binding.Arguments.Where(a => a.Source is not (McpArgumentSource.Body or McpArgumentSource.WholeBody))
            .Select(a => (a.Source, a.Key, Value: ValueOf(a, call.Arguments))).Where(a => a.Value is not null).ToList();
        var path = PathParameter().Replace(call.Binding.Template, m =>
            Uri.EscapeDataString(sent.First(a => a.Source == McpArgumentSource.Path && a.Key == m.Groups["name"].Value).Value!));
        var query = string.Join("&", sent.Where(a => a.Source == McpArgumentSource.Query)
            .Select(a => $"{Uri.EscapeDataString(a.Key)}={Uri.EscapeDataString(a.Value!)}"));
        var request = new HttpRequestMessage(new HttpMethod(call.Binding.Method),
            new Uri(server, query.Length == 0 ? path : $"{path}?{query}"));
        if (BodyOf(call) is { } body) request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        return request;
    }

    private static string? ValueOf(McpArgument argument, IReadOnlyDictionary<string, JsonElement> given)
    {
        if (argument.IsFixed) return argument.FixedValue;
        if (!given.TryGetValue(argument.Name!, out var value)) return null;
        if (argument.IsFlag) return value.ValueKind == JsonValueKind.True ? argument.FixedValue : null;
        return value.ValueKind == JsonValueKind.String ? value.GetString() : value.GetRawText();
    }

    // A body field keeps the caller's JSON type; a fixed one is a string. A whole body is the caller's value as it came,
    // and none is sent when the caller passed none. A binding with no body argument sends no body.
    private static string? BodyOf(McpCall call)
    {
        if (call.Binding.Arguments.FirstOrDefault(a => a.Source == McpArgumentSource.WholeBody) is { } whole)
            return call.Arguments.TryGetValue(whole.Name!, out var value) ? value.GetRawText() : null;
        if (!call.Binding.Arguments.Any(a => a.Source == McpArgumentSource.Body)) return null;
        var body = new JsonObject();
        foreach (var field in call.Binding.Arguments.Where(a => a.Source == McpArgumentSource.Body))
        {
            if (field.IsFixed) body[field.Key] = field.FixedValue;
            else if (call.Arguments.TryGetValue(field.Name!, out var value)) body[field.Key] = JsonNode.Parse(value.GetRawText());
        }
        return body.ToJsonString();
    }

    [GeneratedRegex(@"\{(?<name>[^}:?]+)(:[^}]*)?\}")]
    private static partial Regex PathParameter();
}
