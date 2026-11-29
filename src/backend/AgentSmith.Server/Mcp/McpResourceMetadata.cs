using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;

namespace AgentSmith.Server.Mcp;

/// <summary>
/// 2026-11-29-c7c2b: the protected-resource document and where it is served, from the configured authority and
/// <c>dialogue.dashboard_url</c> (the public address the ingress routes /api through). Without either there is no
/// document, and a challenge names none. The configuration is read on every call, so a live change reaches the next one.
/// </summary>
internal sealed class McpResourceMetadata(TokenAuthorityConfig auth, IConfigurationLoader loader, ServerContext server)
{
    internal const string DocumentPath = "/api/mcp/oauth-protected-resource";
    internal const string EndpointPath = "/api/mcp";

    public McpProtectedResource? Document() =>
        PublicAddress() is { } address && auth.IsUsable
            ? new McpProtectedResource($"{address}{EndpointPath}", [auth.Authority!])
            : null;

    public string? DocumentUrl() => Document() is null ? null : $"{PublicAddress()}{DocumentPath}";

    private string? PublicAddress() =>
        loader.LoadConfig(server.ConfigPath).Dialogue.DashboardUrl is { Length: > 0 } url ? url.TrimEnd('/') : null;
}
