namespace AgentSmith.Server.Mcp;

/// <summary>2026-11-29-c7c2b: the tools one MCP endpoint offers, in registration order.</summary>
internal sealed class McpToolCatalog(IEnumerable<IMcpToolDefinition> definitions)
{
    public IReadOnlyList<McpTool> Tools { get; } = [.. definitions.Select(d => d.Tool)];

    public McpTool? Find(string name) => Tools.FirstOrDefault(t => string.Equals(t.Name, name, StringComparison.Ordinal));
}
