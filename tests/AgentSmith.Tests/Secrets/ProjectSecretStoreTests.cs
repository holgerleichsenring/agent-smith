using AgentSmith.Contracts.Models;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Server.Services.ProjectSecrets;
using AgentSmith.Tests.Pocs.Variables;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Tests.Secrets;

/// <summary>
/// 2026-11-30-9f35a, over a migrated SQLite store with one master key: a project's values are stored under
/// 'project:&lt;config row id&gt;', open for their project only, and are loaded beside the installation's but apart from them.
/// </summary>
public sealed class ProjectSecretStoreTests : IDisposable
{
    private const string Value = "project-value-9f35a";
    private readonly SecretStoreRig _rig = new();

    [Fact]
    public async Task StoredSecret_ProjectRowCopiedToAnotherProject_DoesNotOpen()
    {
        var alpha = await _rig.ProjectAsync("alpha");
        var beta = await _rig.ProjectAsync("beta");
        await _rig.SetAsync(SecretScope.Project(alpha), "API_TOKEN", Value);
        await using (var db = _rig.Db())
        {
            var row = await db.Set<StoredSecret>().AsNoTracking().SingleAsync(s => s.Scope == SecretScope.Project(alpha).Text);
            row.ProjectEntityId.Should().Be(alpha);
            db.Add(new StoredSecret
            {
                Scope = SecretScope.Project(beta).Text, ProjectEntityId = beta, Name = row.Name, Version = row.Version,
                Ciphertext = row.Ciphertext, Nonce = row.Nonce, WrappedKey = row.WrappedKey, WrapNonce = row.WrapNonce,
                KeyId = row.KeyId, SetBy = row.SetBy, SetAt = row.SetAt,
            });
            await db.SaveChangesAsync();
        }

        var load = _rig.Load().Load();

        load.ProjectValues["alpha"]["API_TOKEN"].Should().Be(Value);
        load.ProjectValues.Should().NotContainKey("beta");
        load.ProjectUnreadable["beta"]["API_TOKEN"].Should().Contain("did not open").And.NotContain(Value);
        _rig.Findings.All.Should().ContainSingle(f => f.Project == "beta").Which.Reason.Should().Contain("API_TOKEN").And.NotContain(Value);
    }

    [Fact]
    public async Task StoredSecretValues_Load_OpensProjectRowsByProjectAndSkipsPocRows()
    {
        var alpha = await _rig.ProjectAsync("alpha");
        var poc = await _rig.PocAsync("app", "poc-ann");
        await _rig.SetAsync(SecretScope.Project(alpha), "DB_URL", Value);
        await _rig.SetAsync(SecretScope.Poc(poc.Id), "POC_KEY", "poc-value-123456");
        await _rig.SetAsync(SecretScope.Installation, "github_token", "installation-value-1");

        var load = _rig.Load().Load();

        load.Values.Keys.Should().Equal("github_token");
        load.ProjectValues.Keys.Should().Equal("alpha");
        load.ProjectValues["ALPHA"]["DB_URL"].Should().Be(Value, "a project is found under the configuration's name rule");
        load.ToString().Should().NotContain(Value);
    }

    [Fact]
    public async Task StoredSecretValues_ARowWhoseScopeAndProjectKeyDisagree_OpensForNoProject()
    {
        var alpha = await _rig.ProjectAsync("alpha");
        var beta = await _rig.ProjectAsync("beta");
        await _rig.SetAsync(SecretScope.Project(alpha), "DB_URL", Value);
        await using (var db = _rig.Db())
            await db.Set<StoredSecret>().Where(s => s.ProjectEntityId == alpha).ExecuteUpdateAsync(u => u.SetProperty(s => s.ProjectEntityId, beta));

        var load = _rig.Load().Load();

        load.ProjectValues.Should().BeEmpty();
        load.ProjectUnreadable["beta"]["DB_URL"].Should().Contain("another project");
    }

    [Fact]
    public async Task ProjectSecretStates_State_NamesTheProjectsOwnValueOnly()
    {
        var alpha = await _rig.ProjectAsync("alpha");
        await _rig.SetAsync(SecretScope.Project(alpha), "DB_URL", Value);
        await _rig.SetAsync(SecretScope.Installation, "OTHER", "installation-value-1");
        using var services = new ServiceCollection().AddScoped<AgentSmith.Contracts.Services.ISecretVault>(_ => _rig.Vault()).BuildServiceProvider();
        var states = new AgentSmith.Infrastructure.Persistence.Repositories.ProjectSecretStates(
            services.GetRequiredService<IServiceScopeFactory>(), _rig.ProjectRows());

        (await states.StateAsync("alpha", "db_url", default))!.Should().Match<StoredSecretState>(s => s.Name == "DB_URL" && s.Readable);
        (await states.StateAsync("alpha", "OTHER", default)).Should().BeNull();
        (await states.StateAsync("nope", "DB_URL", default)).Should().BeNull();
    }

    [Fact]
    public async Task ProjectConfigRows_IdOf_IsTheProjectsConfigRowOrNull()
    {
        var alpha = await _rig.ProjectAsync("alpha");

        (await _rig.ProjectRows().IdOfAsync("alpha", default)).Should().Be(alpha);
        (await _rig.ProjectRows().IdOfAsync("nope", default)).Should().BeNull();
    }

    [Fact]
    public async Task ProjectSecretReader_ListsNamesSettersAndTimes_NeverAValue()
    {
        var alpha = await _rig.ProjectAsync("alpha");
        await _rig.SetAsync(SecretScope.Project(alpha), "DB_URL", Value);
        var reader = new ProjectSecretReader(_rig.ProjectRows(), _rig.Vault(), ProjectSecretLauncherTests.Spelling("alpha"),
            new AgentSmith.Application.Services.Secrets.ProjectSecretReferences(
                Moq.Mock.Of<AgentSmith.Contracts.Services.IConfigStore>(s => s.GetProjects() == Array.Empty<AgentSmith.Contracts.Models.ConfigStudio.ProjectEntity>()),
                new AgentSmith.Contracts.Services.LoadedSecretValues(new AgentSmith.Contracts.Models.Configuration.AgentSmithConfig())));

        var view = await reader.ReadAsync("alpha", default);

        view!.Secrets.Should().ContainSingle().Which.Should().Match<ProjectSecretStateView>(s => s.Name == "DB_URL" && s.SetBy == "ann-sub");
        view.ToString().Should().NotContain(Value);
        (await reader.ReadAsync("ALPHA", default))!.Secrets.Should().ContainSingle("a route name in another case reads the configured project");
        (await reader.ReadAsync("nope", default)).Should().BeNull();
    }

    public void Dispose() => _rig.Dispose();
}
