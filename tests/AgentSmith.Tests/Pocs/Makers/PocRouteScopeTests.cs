using System.Security.Claims;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Infrastructure.Persistence;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Security;
using AgentSmith.Tests.Server.Auth;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using static AgentSmith.Tests.Server.Auth.ProjectBindingTests;

namespace AgentSmith.Tests.Pocs.Makers;

/// <summary>
/// 2026-12-01-9351b: ProjectScopeMiddleware hands a PoC route to PocRouteAccess before its global-holder early return — a
/// caller holding pocs.read and admin.assistant globally but making no PoC is refused, a co-maker is let through, a PoC that
/// does not exist is refused, and a route keyed by something else keeps the project check.
/// </summary>
public sealed class PocRouteScopeTests : IDisposable
{
    private static readonly TokenAuthorityConfig Auth = new() { Enforce = true, NameClaim = "preferred_username" };

    private readonly SqliteConnection _connection = MigratedStoreTemplate.OpenCopy();
    private readonly AgentSmithDbContext _db;

    public PocRouteScopeTests() => _db = MigratedStoreTemplate.Context(_connection);

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    [Theory]
    [InlineData("assistants", false)]
    [InlineData("bob", true)]
    [InlineData("cid", false)]
    [InlineData("readers", true)]
    public async Task Middleware_APocRoute_IsDecidedOnThePoc(string group, bool admitted)
    {
        var poc = PocRows.Poc("todo", "poc-ann");
        poc.Makers = [new PocMaker { Principal = "bob-sub", Name = "bob" }];
        await PocRows.AddAsync(_db, poc);

        (await RunAsync(Caller(group), poc.Id.ToString())).Should().Be(admitted ? 200 : 404, group);
    }

    [Fact]
    public async Task Middleware_AnUnknownPoc_IsTheEmpty404() =>
        (await RunAsync(Caller("readers"), "424242")).Should().Be(404);

    private async Task<int> RunAsync(ClaimsPrincipal user, string pocId)
    {
        var access = ProjectScopeUnderTest.Access(Auth, ResolverUnderTest.Over(Auth, new StoredMappingStub(Makers())), "poc-ann");
        var http = new DefaultHttpContext { User = user };
        http.Request.RouteValues["pocId"] = pocId;
        http.SetEndpoint(new Endpoint(null, new EndpointMetadataCollection(ProjectFrom.Poc, new RequiresPermission(Permissions.PocsRead)), "poc"));
        http.Response.StatusCode = 200;
        var middleware = new ProjectScopeMiddleware(_ => Task.CompletedTask);
        await middleware.InvokeAsync(http, access, new ProjectSourceResolver(new ResourceProjectReader(_db)),
            new PocRouteAccess(new PocRepository(_db), new PocActAccess(access), access));
        return http.Response.StatusCode;
    }

    private static RoleMappingConfig Makers()
    {
        var mapping = ProjectBindingTests.Mapping(Binding("poc-ann", groups: ["cid"]));
        mapping.Roles["assistant"] = [Permissions.AdminAssistant, Permissions.PocsRead];
        (mapping.GroupRoles["assistants"], mapping.GroupRoles["readers"]) = (["assistant"], [BuiltInRoles.Reader, BuiltInRoles.Poc]);
        (mapping.GroupRoles["bob"], mapping.GroupRoles["cid"]) = ([BuiltInRoles.Poc], [BuiltInRoles.Poc]);
        return mapping;
    }

    private static ClaimsPrincipal Caller(string group) => ResolverUnderTest.Caller(Auth, ("groups", group), ("sub", $"{group}-sub"));
}
