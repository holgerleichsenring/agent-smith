using System.Security.Claims;
using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Server.Mcp;

/// <summary>
/// 2026-11-29-c7c2g: an MCP endpoint's manifest — its path and permission, this server's build identity, and the
/// tools the caller sees with the hashes tools/list publishes, read from the same list, so the two never disagree.
/// </summary>
internal sealed class McpManifest(McpToolLister lister, BuildIdentity build)
{
    public McpManifestDocument Of(ClaimsPrincipal user, McpToolCatalog catalog, string endpoint, string permission) =>
        new(endpoint, permission, build.Revision, build.Version,
        [
            .. lister.List(user, catalog).Tools.Select(tool =>
                new McpManifestTool(tool.Name, tool.Meta![McpToolHash.MetaKey]!.GetValue<string>())),
        ]);
}
