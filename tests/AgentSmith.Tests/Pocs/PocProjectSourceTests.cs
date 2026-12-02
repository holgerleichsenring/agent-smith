using AgentSmith.Infrastructure.Persistence;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Security;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;

namespace AgentSmith.Tests.Pocs;

/// <summary>
/// 2026-11-23-933da: a PoC-keyed route is keyed by {pocId}. 2026-12-01-9351b: it is decided on the PoC itself
/// (PocRouteAccess), so the project resolver names no project for it — a binding of the PoC's project admits nothing.
/// </summary>
public sealed class PocProjectSourceTests : IDisposable
{
    private readonly SqliteConnection _connection = MigratedStoreTemplate.OpenCopy();
    private readonly AgentSmithDbContext _db;

    public PocProjectSourceTests() => _db = MigratedStoreTemplate.Context(_connection);

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    [Fact]
    public async Task ResolveAsync_APocId_NamesNoProject()
    {
        var poc = await PocRows.AddAsync(_db, PocRows.Poc("todo", "poc-ann"));
        var resolver = new ProjectSourceResolver(new ResourceProjectReader(_db));

        (await resolver.ResolveAsync(ProjectFrom.Poc, Request(poc.Id.ToString()))).Exists.Should().BeFalse();
        ProjectFrom.Poc.Wire.Should().Be("poc");
        ProjectFrom.Poc.IsCheckedAtTheRoute.Should().BeTrue("ProjectScopeMiddleware hands it to PocRouteAccess");
    }

    private static HttpContext Request(string pocId)
    {
        var http = new DefaultHttpContext();
        http.Request.RouteValues["pocId"] = pocId;
        return http;
    }
}
