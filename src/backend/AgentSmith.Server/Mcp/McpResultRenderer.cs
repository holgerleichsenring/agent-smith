using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using ModelContextProtocol.Protocol;

namespace AgentSmith.Server.Mcp;

/// <summary>
/// 2026-11-29-c7c2b: a route's answer as a tool result. JSON is compacted and, where the binding pages by offset, the
/// one array paged; any other text (a markdown document) travels as it came. A non-2xx answer is an error result
/// carrying the route's status and text.
/// </summary>
internal sealed class McpResultRenderer(McpJsonCompactor compactor, McpArrayPager pager)
{
    // Readable text for a model: no escaping of non-ASCII or markup characters a JSON string may carry as they are.
    private static readonly JsonSerializerOptions Written = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public CallToolResult Render(McpRouteAnswer answer, McpCall call)
    {
        if (!answer.IsSuccess)
            return Text($"The route answered {answer.Status}{(answer.Body.Length == 0 ? "." : $": {answer.Body}")}", isError: true);
        if (answer.Body.Length == 0) return Text($"The route answered {answer.Status}."); // c7c2c: an act's 202/204 says so
        if (!IsJson(answer)) return Text(answer.Body);
        var compacted = compactor.Compact(JsonNode.Parse(answer.Body));
        var shown = call.Binding.Paging == McpPaging.Offset && compacted is JsonArray rows ? pager.Page(rows, call.Arguments) : compacted;
        return Text(shown?.ToJsonString(Written) ?? "null");
    }

    public CallToolResult Refusal(string reason) => Text(reason, isError: true);

    private static bool IsJson(McpRouteAnswer answer) =>
        answer.MediaType?.EndsWith("json", StringComparison.OrdinalIgnoreCase) == true;

    private static CallToolResult Text(string text, bool isError = false) =>
        new() { Content = [new TextContentBlock { Text = text }], IsError = isError };
}
