using System.Text.Json;
using System.Text.Json.Nodes;
using ModelContextProtocol.Protocol;

namespace AgentSmith.Server.Mcp;

/// <summary>
/// 2026-11-29-c7c2b: a catalog tool as tools/list offers it — the input schema of its parameters (the selector as a
/// required enum of its bound values; offset and page_size where a binding pages by offset) and its annotations.
/// </summary>
internal sealed class McpToolSchema
{
    public Tool Describe(McpTool tool) => new()
    {
        Name = tool.Name,
        Description = tool.Description,
        InputSchema = JsonSerializer.SerializeToElement(InputOf(tool)),
        Annotations = tool.Effect == McpToolEffect.Read
            ? new ToolAnnotations { ReadOnlyHint = true, IdempotentHint = true, DestructiveHint = false }
            : new ToolAnnotations { ReadOnlyHint = false, DestructiveHint = true },
    };

    private static JsonObject InputOf(McpTool tool)
    {
        var properties = new JsonObject();
        foreach (var parameter in ParametersOf(tool))
            properties[parameter.Name] = PropertyOf(parameter, parameter.Name == tool.Selector ? tool.Values : null);
        var schema = new JsonObject { ["type"] = "object", ["properties"] = properties };
        if (tool.Selector is { } selector) schema["required"] = new JsonArray(selector);
        return schema;
    }

    private static IEnumerable<McpParameter> ParametersOf(McpTool tool) =>
        tool.Bindings.Any(b => b.Paging == McpPaging.Offset) ? tool.Parameters.Concat(McpOffsetPaging.Parameters) : tool.Parameters;

    private static JsonObject PropertyOf(McpParameter parameter, IReadOnlyList<string>? values)
    {
        var property = parameter.Schema is { } schema
            ? JsonNode.Parse(schema)!.AsObject()
            : new JsonObject { ["type"] = parameter.Type.ToString().ToLowerInvariant() };
        if (parameter.Description.Length > 0) property["description"] = parameter.Description; // c7c2c: a selector has none
        if (parameter.Schema is null && parameter.Type == McpParameterType.Array) property["items"] = new JsonObject { ["type"] = "object" };
        if (values is not null) property["enum"] = new JsonArray([.. values.Select(v => (JsonNode)v)]);
        if (parameter.Default is { } fallback) property["default"] = fallback;
        return property;
    }
}
