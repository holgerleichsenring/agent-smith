using System.Text.Json;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Services;
using AgentSmith.Server.Services.Acts;
using AgentSmith.Tests.Server.Auth;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Tests.Server.Theme;

/// <summary>
/// 2026-12-03-2ab4d: an enforcing server whose admin agent reads images — an agent and dialogue.admin_agent saved
/// through the config store once it is up — with the run entry held: a started theme read waits in <see cref="Runs"/>
/// until a case releases it, so a 202 is provably answered before the run ends.
/// </summary>
public sealed class ThemeReadAuthorityFixture : AuthorityFixture
{
    public const string AgentName = "vision-agent";

    public HeldActRun Runs { get; } = new();

    protected override bool MigratesStore => true;

    protected override Action<IServiceCollection>? Services => services => services.AddSingleton<IActRun>(Runs);

    protected override string AuthYaml(string authority) => $"""
        auth:
          authority: {authority}
          audience: {Audience}
          enforce: true
        """;

    protected override void Booted()
    {
        var store = Server.Services.GetRequiredService<IConfigStore>();
        var by = new ChangeAttribution("theme-read-tests");
        store.UpsertAgent(new AgentEntity(AgentName, "openai", null, null, null, null,
            new Dictionary<string, AgentCatalogModel> { ["gpt-4o"] = new("gpt-4o") },
            new Dictionary<string, string> { ["primary"] = "gpt-4o" }, null, null, null, null), by);
        store.SaveSetting("dialogue", JsonSerializer.SerializeToElement(new { adminAgent = AgentName }), by);
    }
}
