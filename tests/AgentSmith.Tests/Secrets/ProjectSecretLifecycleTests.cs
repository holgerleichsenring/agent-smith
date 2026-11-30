using AgentSmith.Contracts.Models;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Services;
using AgentSmith.Tests.Pocs.Variables;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Tests.Secrets;

/// <summary>
/// 2026-11-30-9f35a: a project's values leave with its config row on the config store's delete, are not inherited by a
/// project re-created under the same name, and travel in a data archive still openable.
/// </summary>
public sealed class ProjectSecretLifecycleTests : IDisposable
{
    private const string Value = "project-value-9f35a";
    private readonly SecretStoreRig _rig = new();

    [Fact]
    public async Task ProjectDelete_TakesItsStoredSecrets()
    {
        var alpha = await _rig.ProjectAsync("alpha");
        await _rig.SetAsync(SecretScope.Project(alpha), "DB_URL", Value);

        await _rig.DeleteProjectAsync(alpha);

        await using var db = _rig.Db();
        (await db.Set<StoredSecret>().AsNoTracking().CountAsync(s => s.Scope.StartsWith("project:"))).Should().Be(0);
    }

    [Fact]
    public async Task ProjectRecreatedWithTheSameName_HasNoSecrets()
    {
        var first = await _rig.ProjectAsync("alpha");
        await _rig.SetAsync(SecretScope.Project(first), "DB_URL", Value);
        await _rig.DeleteProjectAsync(first);

        var second = await _rig.ProjectAsync("alpha");

        second.Should().NotBe(first);
        (await _rig.Vault().StatesAsync(SecretScope.Project(second), default)).Should().BeEmpty();
        _rig.Load().Load().ProjectValues.Should().BeEmpty();
    }

    [Fact]
    public async Task ProjectDelete_ThroughTheConfigStore_TakesItsStoredSecrets()
    {
        var alpha = await _rig.ProjectAsync("alpha");
        await _rig.SetAsync(SecretScope.Project(alpha), "DB_URL", Value);

        await using (var db = _rig.Db()) new ConfigDocumentRepository(db).Delete("project", "alpha", "operator");

        await using var read = _rig.Db();
        (await read.Set<StoredSecret>().AsNoTracking().CountAsync(s => s.ProjectEntityId == alpha)).Should().Be(0);
    }

    [Fact]
    public async Task DataArchive_RoundTrip_KeepsAProjectSecretOpenable()
    {
        var alpha = await _rig.ProjectAsync("alpha");
        await _rig.SetAsync(SecretScope.Project(alpha), "DB_URL", Value);
        using var harness = new DataArchiveHarness();
        using var target = new SecretStoreRig(_rig.Key);
        using (var archive = await ExportAsync(harness))
        {
            await using var db = target.Db();
            await harness.Reader.ReadAsync(db, archive);
        }

        target.Load().Load().ProjectValues["alpha"]["DB_URL"].Should().Be(Value);
    }

    private async Task<MemoryStream> ExportAsync(DataArchiveHarness harness)
    {
        await using var db = _rig.Db();
        return await harness.ExportAsync(db);
    }

    public void Dispose() => _rig.Dispose();
}
