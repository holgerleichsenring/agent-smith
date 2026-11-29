using System.Net.Http.Headers;
using System.Security.Claims;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Infrastructure.Persistence;
using AgentSmith.Server.Contracts;
using AgentSmith.Server.Security;
using AgentSmith.Tests.Server.Auth;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AgentSmith.Tests.Server.Repairs;

/// <summary>
/// 2026-11-29-c7c2f: an enforcing server over a migrated store and its own configuration file, where admins hold the
/// admin role and diagnosticians a custom role that reads the installation (admin.assistant) and may not repair it; repairers hold admin.repair
/// alone, config-repairers admin.repair and config.write without secrets.write.
/// </summary>
public sealed class RepairAuthorityFixture : AuthorityFixture
{
    public const string Admins = "admins";
    public const string Diagnosticians = "diagnosticians";
    public const string Repairers = "repairers";
    public const string ConfigRepairers = "config-repairers";

    private readonly StoredMappingStub _stored = new(new RoleMappingConfig
    {
        RoleClaim = "roles", GroupClaim = "groups",
        GroupRoles = new()
        {
            [Admins] = [BuiltInRoles.Admin], [Diagnosticians] = ["diagnostician"],
            [Repairers] = ["repairer"], [ConfigRepairers] = ["config-repairer"],
        },
        Roles = new()
        {
            ["diagnostician"] = [Permissions.AdminAssistant, Permissions.IdentityRead],
            ["repairer"] = [Permissions.AdminRepair, Permissions.IdentityRead],
            ["config-repairer"] = [Permissions.AdminRepair, Permissions.ConfigWrite, Permissions.IdentityRead],
        },
    });

    protected override bool MigratesStore => true;

    protected override Action<IServiceCollection>? Services => services =>
    {
        services.RemoveAll<IStoredRoleMapping>();
        services.AddSingleton<IStoredRoleMapping>(_stored);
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

    /// <summary>A request carrying a token for a caller in this group, named {group}-person.</summary>
    internal HttpRequestMessage As(string group, HttpMethod method, string path, HttpContent? body = null)
    {
        var request = new HttpRequestMessage(method, path) { Content = body };
        request.Headers.Authorization = new AuthenticationHeaderValue(
            "Bearer", Issuer.Token(Audience, extra: [new Claim("groups", group)], subject: $"{group}-person"));
        return request;
    }

    internal async Task SeedAsync(Func<AgentSmithDbContext, Task> seed)
    {
        await using var scope = Server.Services.CreateAsyncScope();
        await seed(scope.ServiceProvider.GetRequiredService<AgentSmithDbContext>());
    }
}
