namespace AgentSmith.Server.Mcp;

/// <summary>2026-11-29-c7c2b: one tool of a catalog, registered under the catalog's key.</summary>
internal interface IMcpToolDefinition
{
    McpTool Tool { get; }
}
