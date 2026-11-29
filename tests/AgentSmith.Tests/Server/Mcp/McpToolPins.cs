using AgentSmith.Server.Extensions;
using AgentSmith.Server.Mcp;
using AgentSmith.Tests.Architecture;

namespace AgentSmith.Tests.Server.Mcp;

/// <summary>
/// 2026-11-29-c7c2g: the pin rows of both catalogs — a row per tool (endpoint, tool, hash), then a row per binding
/// (endpoint, tool, enum value, method, route with its fixed values filled in, argument bindings) — and the committed
/// file they are pinned in.
/// </summary>
internal static class McpToolPins
{
    public const string FileName = "mcp-tool-pins.tsv";

    public const string WriteFlag = "AGENTSMITH_WRITE_MCP_PINS";

    private static readonly McpBindingText Text = new();

    private static readonly McpToolHash Hash = new(new McpToolSchema(), Text);

    public static string FilePath => Path.Combine(ArchitectureSources.TestSourceRoot, "Server", FileName);

    public static IReadOnlyList<string> Composed() =>
    [
        .. Rows(McpResourceMetadata.EndpointPath, OperatorCatalog.Composed().Tools),
        .. Rows(McpAdminHostExtensions.EndpointPath, AdminCatalog.Composed().Tools),
    ];

    public static IReadOnlyList<string> Rows(string endpoint, IEnumerable<McpTool> tools) =>
        [.. tools.SelectMany(tool => Rows(endpoint, tool))];

    public static IReadOnlyList<string> Pinned() =>
        [.. File.ReadAllLines(FilePath).Where(line => line.Length > 0 && !line.StartsWith('#'))];

    private static IEnumerable<string> Rows(string endpoint, McpTool tool) =>
    [
        $"{endpoint}\t{tool.Name}\t{Hash.Of(tool)}",
        .. tool.Bindings.Select(binding => string.Join('\t', endpoint, tool.Name, binding.Value ?? "-", binding.Method,
            Text.Route(binding), Text.Arguments(binding))),
    ];
}
