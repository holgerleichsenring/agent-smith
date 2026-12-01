using AgentSmith.Application.Services.Configuration;
using AgentSmith.Contracts.Models.Configuration;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs;

/// <summary>2026-12-01-ebf3b: an Azure DevOps target needs the registry's push_user and push_password (a catalog secret);
/// blocking while PoCs are on. GitHub and GitLab keep the push secret in the host.</summary>
public sealed class PocPushCredentialFindingsTests
{
    [Fact]
    public void Findings_AnAzureTargetWithoutPushKeys_IsBlockingNamingBoth()
    {
        var findings = PocPushCredentialFindings.Findings(Config(RepoType.AzureDevOps, null, null)).ToList();

        findings.Should().HaveCount(2).And.OnlyContain(f => f.IsBlocking && f.Field == "pocs");
        findings.Select(f => f.Reason).Should().Contain(r => r.Contains("push_user of target 'main' is empty"))
            .And.Contain(r => r.Contains("push_password of target 'main' is empty"));
    }

    [Fact]
    public void Findings_APasswordNamingNoCatalogSecret_IsNamed() =>
        PocPushCredentialFindings.Findings(Config(RepoType.AzureDevOps, "pusher", "ghost")).Should().ContainSingle()
            .Which.Reason.Should().Contain("names 'ghost', which is not a secret of the secrets catalog");

    [Fact]
    public void Findings_ASoundAzureTargetOrAGitHubTarget_None()
    {
        PocPushCredentialFindings.Findings(Config(RepoType.AzureDevOps, "pusher", "poc_push")).Should().BeEmpty();
        PocPushCredentialFindings.Findings(Config(RepoType.GitHub, null, null)).Should().BeEmpty();
    }

    private static AgentSmithConfig Config(RepoType host, string? user, string? password)
    {
        var pocs = PocsConfigTests.Sound();
        pocs.Targets[0].SourceRepo = "poc-src";
        (pocs.Targets[0].Registry!.PushUser, pocs.Targets[0].Registry!.PushPassword) = (user, password);
        return new AgentSmithConfig
        {
            Pocs = pocs, Repos = new() { ["poc-src"] = new RepoConnection { Name = "poc-src", Type = host } },
            Secrets = new Dictionary<string, string> { ["poc_push"] = "value" },
        };
    }
}
