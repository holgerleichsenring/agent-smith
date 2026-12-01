using AgentSmith.Application.Services.Pocs.Pipeline;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Infrastructure.Core.Services.Configuration;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs;

/// <summary>
/// 2026-12-01-b518a: a PoC repo never carries a configured default_branch — a catalog entry and a connection ref alike,
/// source and GitOps — so every PoC step works on the repo's own default branch; the pocs.machine stamp is kept. A Local
/// repo, which has no host to ask, keeps its configured branch.
/// </summary>
public sealed class PocTargetReposTests
{
    private static readonly PocsConfig Pocs = new()
    {
        Machine = new MachineIdentityConfig { Name = "poc-bot", Email = "poc@example.com", AzureDevops = new() { Auth = "poc_key" } },
    };

    [Fact]
    public void Resolve_ACatalogRepoAndAConnectionRef_ConfiguredDevelop_CarryNoDefaultBranch()
    {
        var config = new AgentSmithConfig
        {
            Pocs = Pocs,
            Repos = new Dictionary<string, RepoConnection>
            {
                ["poc-src"] = new() { Name = "poc-src", Type = RepoType.AzureDevOps, Url = "https://dev.azure.com/o/p/_git/poc-src", DefaultBranch = "develop" },
            },
            Connections = new Dictionary<string, ResolvedConnection>
            {
                ["ado"] = new() { Name = "ado", Type = RepoType.AzureDevOps, Organization = "o", Project = "p", Auth = "ado_key", DefaultBranch = "develop" },
            },
        };
        var repos = new PocTargetRepos(new ConnectionRepoUrlBuilder());
        var target = new PocTargetConfig { Name = "main", SourceRepo = "poc-src", GitopsRepo = "ado/poc-gitops" };

        var source = repos.Source(config, target).Repo!;
        var gitops = repos.GitOps(config, target).Repo!;

        (source.DefaultBranch, gitops.DefaultBranch).Should().Be((null, null));
        gitops.Url.Should().Contain("poc-gitops");
        source.Machine!.Name.Should().Be("poc-bot");
    }

    [Fact]
    public void Resolve_ALocalRepo_KeepsItsConfiguredBranch()
    {
        var config = new AgentSmithConfig
        {
            Repos = new Dictionary<string, RepoConnection> { ["local"] = new() { Name = "local", Type = RepoType.Local, Path = "/tmp/x", DefaultBranch = "master" } },
        };

        new PocTargetRepos(new ConnectionRepoUrlBuilder()).Source(config, new PocTargetConfig { Name = "main", SourceRepo = "local" })
            .Repo!.DefaultBranch.Should().Be("master");
    }
}
