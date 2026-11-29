namespace AgentSmith.Server.Mcp;

/// <summary>2026-11-29-c7c2g: the manifest as GET {endpoint}/manifest answers it.</summary>
internal sealed record McpManifestDocument(
    string Endpoint, string Permission, string? Revision, string? Version, IReadOnlyList<McpManifestTool> Tools);
