using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace AgentSmith.Tests.Server.Mcp;

/// <summary>
/// 2026-11-29-c7c2b: one JSON-RPC request to an MCP endpoint over Streamable HTTP, as a client sends it with no
/// session, and the result read back out of the event stream (or the JSON body) it answers with.
/// </summary>
internal static class McpWire
{
    public static HttpRequestMessage Request(string method, object? parameters, string? bearer, string path = "/api/mcp")
    {
        var body = new JsonObject { ["jsonrpc"] = "2.0", ["id"] = 1, ["method"] = method,
            ["params"] = JsonSerializer.SerializeToNode(parameters ?? new { }) };
        var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"),
        };
        request.Headers.Accept.ParseAdd("application/json");
        request.Headers.Accept.ParseAdd("text/event-stream");
        if (bearer is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        return request;
    }

    public static HttpRequestMessage ListTools(string? bearer) => Request("tools/list", null, bearer);

    public static HttpRequestMessage CallTool(string? bearer, string name, object arguments) =>
        Request("tools/call", new { name, arguments }, bearer);

    /// <summary>The JSON-RPC result of the answer; throws naming the answer when it carries none.</summary>
    public static async Task<JsonElement> ResultAsync(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        var json = response.Content.Headers.ContentType?.MediaType == "text/event-stream"
            ? string.Join("", text.Split('\n').Where(l => l.StartsWith("data:", StringComparison.Ordinal)).Select(l => l[5..].Trim()))
            : text;
        using var document = JsonDocument.Parse(json);
        return document.RootElement.TryGetProperty("result", out var result)
            ? result.Clone()
            : throw new InvalidOperationException($"{(int)response.StatusCode}: {text}");
    }

    public static async Task<IReadOnlyList<string>> ToolNamesAsync(HttpResponseMessage response) =>
        [.. (await ResultAsync(response)).GetProperty("tools").EnumerateArray().Select(t => t.GetProperty("name").GetString()!)];

    /// <summary>The text of a tools/call result and whether it is an error.</summary>
    public static async Task<(string Text, bool IsError)> CallResultAsync(HttpResponseMessage response)
    {
        var result = await ResultAsync(response);
        var text = string.Join("", result.GetProperty("content").EnumerateArray().Select(c => c.GetProperty("text").GetString()));
        return (text, result.TryGetProperty("isError", out var error) && error.GetBoolean());
    }

    /// <summary>
    /// 2026-11-29-c7c2g: the characters of tools/list a client hands its model — each tool without its _meta, which
    /// carries the published hash for the client and is not tool text.
    /// </summary>
    public static int ModelFacingLength(JsonElement tools) =>
        new JsonArray([.. tools.EnumerateArray().Select(tool =>
        {
            var copy = JsonNode.Parse(tool.GetRawText())!.AsObject();
            copy.Remove("_meta");
            return (JsonNode)copy;
        })]).ToJsonString().Length;
}
