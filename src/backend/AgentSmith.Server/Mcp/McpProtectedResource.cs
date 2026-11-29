using System.Text.Json.Serialization;

namespace AgentSmith.Server.Mcp;

/// <summary>
/// 2026-11-29-c7c2b: the OAuth protected-resource metadata (RFC 9728) of /api/mcp — the resource a token is for and
/// the authority that issues it, so a client signing in over MCP OAuth reaches the dashboard's identity provider.
/// </summary>
internal sealed record McpProtectedResource(
    [property: JsonPropertyName("resource")] string Resource,
    [property: JsonPropertyName("authorization_servers")] IReadOnlyList<string> AuthorizationServers);
