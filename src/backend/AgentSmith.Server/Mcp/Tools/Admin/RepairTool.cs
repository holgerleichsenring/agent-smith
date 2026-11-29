using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Repairs;

namespace AgentSmith.Server.Mcp.Tools.Admin;

/// <summary>
/// 2026-11-29-c7c2f: the admin's repairs and configuration changes, one action per route. The route answers the preview
/// and its digest first; the same call carrying the digest starts the run that acts and records who, what and why.
/// </summary>
internal sealed class RepairTool : IMcpToolDefinition
{
    private const string Repairs = "/api/admin/repairs/{kind}";

    // The shape the admin assistant drafts and the config run takes, so the schema is that record's, not a second copy —
    // without Before, which the preview reads from the store.
    private static readonly string ChangesSchema = JsonSerializerOptions.Web.GetJsonSchemaAsNode(
        typeof(IReadOnlyList<ConfigChangeItem>), new JsonSchemaExporterOptions
        {
            TreatNullObliviousAsNonNullable = true,
            TransformSchemaNode = (context, node) => context.TypeInfo.Type == typeof(ConfigChangeItem) ? WithoutBefore(node) : node,
        }).ToJsonString();

    public McpTool Tool { get; } = new(
        "repair",
        "Repairs the installation as a recorded run: drops or requeues a queue entry, stops or deletes a series, removes "
        + "transcript entries, changes configuration. The first call answers a preview and digest; the same call with the digest acts.",
        "action",
        [
            new("action", McpParameterType.String, "The repair."),
            new("reason", McpParameterType.String, "Why; the run records it."),
            new("digest", McpParameterType.String, "The preview's digest, to act; omit it to preview."),
            new("project", McpParameterType.String, "queue_*: the entry's project."),
            new("ticket_id", McpParameterType.String, "queue_*: the entry's ticket id."),
            new("series_id", McpParameterType.String, "series_*, transcript_clean: the series."),
            new("session_id", McpParameterType.String, "transcript_clean: a conversation instead."),
            new("entries", McpParameterType.Integer, "transcript_clean: entry numbers from the preview.",
                Schema: """{"type":"array","items":{"type":"integer"}}"""),
            new("changes", McpParameterType.String, "change_config: the changes.", Schema: ChangesSchema),
        ],
        [
            Repair("queue_drop", RepairKinds.QueueDrop, Queue),
            Repair("queue_requeue", RepairKinds.QueueRequeue, Queue),
            Repair("series_stop", RepairKinds.SeriesStop, Series),
            Repair("series_delete", RepairKinds.SeriesDelete, Series),
            Repair("transcript_clean", RepairKinds.TranscriptClean,
                [.. Series, McpArgument.Body("session_id", "sessionId"), McpArgument.Body("entries")]),
            new McpBinding("change_config", HttpMethods.Post, "/api/admin/config-changes",
                [McpArgument.Body("changes"), McpArgument.Body("digest")]),
        ],
        McpToolEffect.Act);

    private static JsonNode WithoutBefore(JsonNode node)
    {
        if (node is not JsonObject item) return node;
        (item["properties"] as JsonObject)?.Remove("before");
        if (item["required"] is JsonArray required && required.FirstOrDefault(r => r?.GetValue<string>() == "before") is { } listed)
            required.Remove(listed);
        return item;
    }

    private static readonly McpArgument[] Queue = [McpArgument.Body("project"), McpArgument.Body("ticket_id", "ticketId")];

    private static readonly McpArgument[] Series = [McpArgument.Body("series_id", "seriesId")];

    private static McpBinding Repair(string action, string kind, IReadOnlyList<McpArgument> target) =>
        new(action, HttpMethods.Post, Repairs,
            [McpArgument.Fixed(McpArgumentSource.Path, "kind", kind), .. target, McpArgument.Body("reason"), McpArgument.Body("digest")]);
}
