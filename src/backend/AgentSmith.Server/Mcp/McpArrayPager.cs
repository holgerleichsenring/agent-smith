using System.Text.Json;
using System.Text.Json.Nodes;

namespace AgentSmith.Server.Mcp;

/// <summary>
/// 2026-11-29-c7c2b: one page of a route's one-array answer — the rows from offset, page_size of them, with the total
/// and the next page's offset while rows remain. Paging, not filtering: every row is reachable, and no other appears.
/// </summary>
internal sealed class McpArrayPager
{
    public JsonNode Page(JsonArray rows, IReadOnlyDictionary<string, JsonElement> arguments)
    {
        var offset = Math.Clamp(Number(arguments, McpOffsetPaging.Offset) ?? 0, 0, rows.Count);
        var size = Math.Max(1, Number(arguments, McpOffsetPaging.PageSize) ?? McpOffsetPaging.DefaultPageSize);
        var page = new JsonObject
        {
            ["items"] = new JsonArray([.. rows.Skip(offset).Take(size).Select(r => r?.DeepClone())]),
            ["total"] = rows.Count,
        };
        if ((long)offset + size < rows.Count) page["next_offset"] = offset + size;
        return page;
    }

    private static int? Number(IReadOnlyDictionary<string, JsonElement> arguments, string name) =>
        arguments.TryGetValue(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number)
            ? number : null;
}
