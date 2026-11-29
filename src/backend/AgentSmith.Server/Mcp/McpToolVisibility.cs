using System.Security.Claims;
using AgentSmith.Server.Security;

namespace AgentSmith.Server.Mcp;

/// <summary>
/// 2026-11-29-c7c2b: whether tools/list shows a tool — when the caller may use the route of at least one of its
/// bindings, asked through <see cref="ProjectAccess.Admits"/>, the rule the permission handler applies to the route
/// itself. A non-enforcing server refuses no route, so it shows every tool. The route still decides each call.
/// </summary>
internal sealed class McpToolVisibility(ProjectAccess access, McpRouteMetadata routes)
{
    public bool Shows(ClaimsPrincipal user, McpTool tool) =>
        !access.Enforcing || tool.Bindings.Any(binding => Admits(user, binding));

    private bool Admits(ClaimsPrincipal user, McpBinding binding) =>
        routes.Of(binding) is { } metadata
        && (metadata.GetMetadata<RequiresPermission>() is not { } required
            || access.Admits(user, required.Names, namesProject: metadata.GetMetadata<ProjectFrom>() is not null));
}
