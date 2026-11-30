using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Persistence;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Services.Secrets;
using AgentSmith.Server.Contracts;
using AgentSmith.Server.Security;
using AgentSmith.Tests.Server.Auth;
using AgentSmith.Tests.TestSupport;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Tests.Secrets;

/// <summary>
/// 2026-11-30-9f35a: an enforcing server over a migrated store with a master key, whose configuration names alpha and
/// beta (each with a config row). alpha-owners hold the admin role through a binding of alpha, beta-owners through one
/// of beta, alpha-operators the operator role through one of alpha; nobody holds secrets.* globally. Every log line is
/// recorded.
/// </summary>
public sealed class ProjectSecretsFixture : AuthorityFixture
{
    public const string AlphaOwners = "alpha-owners";
    public const string BetaOwners = "beta-owners";
    public const string AlphaOperators = "alpha-operators";
    private static readonly string Key = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    internal RecordingLoggerProvider Logs { get; } = new();

    protected override bool MigratesStore => true;

    protected override Action<IServiceCollection>? Services => services =>
    {
        services.RemoveAll<IStoredRoleMapping>();
        services.AddSingleton<IStoredRoleMapping>(new StoredMappingStub(Mapping()));
        services.RemoveAll<IConfigurationLoader>();
        services.AddSingleton<IConfigurationLoader>(new ProjectScopeUnderTest.FixedLoader(new AgentSmithConfig
        {
            Projects = new[] { "alpha", "beta" }.ToDictionary(name => name, name => new ResolvedProject
            {
                Name = name, Repos = [new RepoConnection { Name = "src" }],
            }, StringComparer.OrdinalIgnoreCase),
        }));
        services.RemoveAll<MasterKeyRing>();
        services.AddSingleton(new MasterKeyRing(name => name == MasterKeyRing.Variable ? Key : null));
        services.AddSingleton<ILoggerProvider>(Logs);
        services.RemoveAll<ISkillsCatalogResolver>();
        services.AddSingleton<ISkillsCatalogResolver>(new StubSkillsCatalogResolver());
    };

    protected override string AuthYaml(string authority) => $"""
        auth:
          authority: {authority}
          audience: {Audience}
          enforce: true
          role_claim: roles
          group_claim: groups
          name_claim: sub
        """;

    public Task<HttpResponseMessage> CallAsync(string group, HttpMethod method, string path, object? body = null)
    {
        var request = new HttpRequestMessage(method, path) { Content = body is null ? null : JsonContent.Create(body) };
        request.Headers.Authorization = new AuthenticationHeaderValue(
            "Bearer", Issuer.Token(Audience, extra: [new Claim("groups", group)], subject: $"{group}-person"));
        return Server.Client.SendAsync(request);
    }

    public async Task<T> ReadAsync<T>(Func<AgentSmithDbContext, Task<T>> read)
    {
        await using var scope = Server.Services.CreateAsyncScope();
        return await read(scope.ServiceProvider.GetRequiredService<AgentSmithDbContext>());
    }

    /// <summary>The project's config row, written once; its id.</summary>
    public Task<long> ProjectRowAsync(string name) => ReadAsync(async db =>
    {
        if (await db.Set<ConfigEntity>().FirstOrDefaultAsync(e => e.EntityType == "project" && e.EntityId == name) is { } found)
            return found.Id;
        var row = new ConfigEntity { EntityType = "project", EntityId = name, Doc = "{}", UpdatedBy = "operator" };
        db.Add(row);
        await db.SaveChangesAsync();
        return row.Id;
    });

    private static RoleMappingConfig Mapping() => new()
    {
        RoleClaim = "roles", GroupClaim = "groups",
        ProjectBindings =
        [
            new() { Project = "alpha", Groups = [AlphaOwners], Roles = [BuiltInRoles.Admin] },
            new() { Project = "beta", Groups = [BetaOwners], Roles = [BuiltInRoles.Admin] },
            new() { Project = "alpha", Groups = [AlphaOperators], Roles = [BuiltInRoles.Operator] },
        ],
    };
}
