using System.Security.Claims;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Server.Mcp;
using AgentSmith.Server.Security;
using AgentSmith.Tests.Server.Auth;
using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using static AgentSmith.Tests.Server.Auth.ProjectBindingTests;

namespace AgentSmith.Tests.Server.Mcp;

/// <summary>
/// 2026-11-29-c7c2b: tools/list shows a tool when its route opens for the caller — asked through the predicate the
/// permission handler asks, so the list and the route cannot disagree.
/// </summary>
public sealed class McpToolVisibilityTests
{
    private static readonly TokenAuthorityConfig Enforcing = new() { Enforce = true, NameClaim = "sub" };

    private static readonly (string Template, string[] Needs, ProjectFrom? Source)[] Routes =
    [
        ("/api/runs/{runId}", [Permissions.RunsRead], ProjectFrom.Run),
        ("/api/runs", [Permissions.RunsRead], ProjectFrom.AcrossProjects),
        ("/api/config", [Permissions.ConfigRead], null),
        ("/api/catalog", [Permissions.RunsRead], null),
        ("/api/spec-dialog/{dialogId}/series", [Permissions.DialogWrite, Permissions.RunsRead], ProjectFrom.Dialog),
    ];

    [Fact]
    public void McpToolsList_ANonEnforcingServer_ListsEveryTool()
    {
        var visibility = Visibility(new TokenAuthorityConfig { Enforce = false, NameClaim = "sub" });

        Routes.Select(r => Tool(r.Template)).Should().OnlyContain(tool => visibility.Shows(new ClaimsPrincipal(), tool));
    }

    [Fact]
    public void Shows_AProjectBoundOperator_SeesProjectSourcedRoutesOnly()
    {
        var visibility = Visibility(Enforcing);
        var caller = ResolverUnderTest.Caller(Enforcing, ("groups", "alpha-team"));

        visibility.Shows(caller, Tool("/api/runs/{runId}")).Should().BeTrue("runs.read held in alpha opens a run-scoped route");
        visibility.Shows(caller, Tool("/api/catalog")).Should().BeFalse("a route naming no project needs a global hold");
        visibility.Shows(caller, Tool("/api/config")).Should().BeFalse();
    }

    [Fact]
    public void Shows_ATool_WhenAnyOfItsBindingsOpens()
    {
        var caller = ResolverUnderTest.Caller(Enforcing, ("groups", "alpha-team"));
        var tool = new McpTool("t", "d", "aspect", [],
            [McpBinding.Get("a", "/api/config"), McpBinding.Get("b", "/api/runs/{runId}", McpArgument.Path("run_id", "runId"))]);

        Visibility(Enforcing).Shows(caller, tool).Should().BeTrue();
    }

    [Fact]
    public void Shows_ABindingToNoMappedRoute_IsNotShown()
    {
        Visibility(Enforcing).Shows(ResolverUnderTest.Caller(Enforcing, ("groups", "admins")), Tool("/api/nowhere"))
            .Should().BeFalse();
    }

    [Fact]
    public async Task PermissionRequirementHandler_AndMcpVisibility_AskTheSamePredicate()
    {
        var access = Access(Enforcing);
        var visibility = new McpToolVisibility(access, Metadata());
        var handler = new PermissionRequirementHandler(access);
        var callers = new[] { "alpha-team", "admins", "readers", "nobody" }
            .Select(group => ResolverUnderTest.Caller(Enforcing, ("groups", group)));

        foreach (var caller in callers)
            foreach (var route in Routes)
                (await HandlerAdmitsAsync(handler, caller, route)).Should().Be(visibility.Shows(caller, Tool(route.Template)),
                    $"{caller.FindFirst("groups")!.Value} on {route.Template}");
    }

    private static async Task<bool> HandlerAdmitsAsync(
        PermissionRequirementHandler handler, ClaimsPrincipal caller, (string Template, string[] Needs, ProjectFrom? Source) route)
    {
        var http = new DefaultHttpContext();
        http.SetEndpoint(Endpoint(route));
        var requirements = Permissions.All.Select(p => new PermissionRequirement(p)).ToList();
        var context = new AuthorizationHandlerContext(requirements, caller, http);
        await handler.HandleAsync(context);
        return !context.PendingRequirements.Any();
    }

    private static McpTool Tool(string template) => new("t", "d", null, [], [McpBinding.Get(null, template)]);

    private static McpToolVisibility Visibility(TokenAuthorityConfig auth) => new(Access(auth), Metadata());

    private static ProjectAccess Access(TokenAuthorityConfig auth)
    {
        var mapping = Mapping(Binding("alpha", groups: ["alpha-team"], roles: [BuiltInRoles.Operator]));
        mapping.GroupRoles["admins"] = [BuiltInRoles.Admin];
        mapping.GroupRoles["readers"] = [BuiltInRoles.Reader];
        return ProjectScopeUnderTest.Access(auth, ResolverUnderTest.Over(auth, new StoredMappingStub(mapping)), "alpha", "beta");
    }

    private static McpRouteMetadata Metadata() => new(new DefaultEndpointDataSource(Routes.Select(Endpoint)));

    private static RouteEndpoint Endpoint((string Template, string[] Needs, ProjectFrom? Source) route)
    {
        var metadata = new List<object> { new HttpMethodMetadata(["GET"]), new RequiresPermission(route.Needs) };
        if (route.Source is { } source) metadata.Add(source);
        return new RouteEndpoint(_ => Task.CompletedTask, RoutePatternFactory.Parse(route.Template), 0,
            new EndpointMetadataCollection(metadata), route.Template);
    }
}
