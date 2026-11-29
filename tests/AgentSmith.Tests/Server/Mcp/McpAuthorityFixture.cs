using System.Security.Cryptography;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Persistence.Services.Secrets;
using AgentSmith.Tests.Server.Auth;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AgentSmith.Tests.Server.Mcp;

/// <summary>
/// 2026-11-29-c7c2b: the project-scope authority (alpha bound to one group, admin to another) with a public dashboard
/// address configured and a master key, so a case can list and call tools as a bearer or a personal access token.
/// </summary>
public sealed class McpAuthorityFixture : ProjectScopeAuthorityFixture
{
    public const string DashboardUrl = "https://dashboard.example.test";

    private static readonly string Key = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    protected override Action<IServiceCollection>? Services => services =>
    {
        base.Services!(services);
        var config = ProjectScopeUnderTest.Configured("alpha", "beta", "team/alpha");
        config.Dialogue.DashboardUrl = DashboardUrl;
        services.RemoveAll<IConfigurationLoader>();
        services.AddSingleton<IConfigurationLoader>(new ProjectScopeUnderTest.FixedLoader(config));
        services.RemoveAll<MasterKeyRing>();
        services.AddSingleton(new MasterKeyRing(name => name == MasterKeyRing.Variable ? Key : null));
    };

    /// <summary>The configuration this boot substitutes, for a second replica booted beside it.</summary>
    internal Action<IServiceCollection> Substitutions => Services!;
}
