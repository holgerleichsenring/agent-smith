using AgentSmith.Application.Services.Pocs.GitOps;
using AgentSmith.Contracts.Models.Configuration;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.GitOps;

/// <summary>2026-12-01-2e9e: the template folder in the deploy root's subtree is a warning naming recurse and exclude.</summary>
public sealed class PocTemplateSyncScopeTests
{
    [Theory]
    [InlineData("", "poc-template", "the repository root")]
    [InlineData("/", "poc-template", "the repository root")]
    [InlineData("deploy", "deploy/poc-template", "'deploy'")]
    [InlineData("deploy/", "deploy", "'deploy'")]
    public void Warning_ATemplateInTheDeployRoot_NamesRecurseAndExclude(string root, string template, string where)
    {
        var warning = PocTemplateSyncScope.Warning(new PocTargetConfig { DeployRoot = root, TemplatePath = template });

        warning.Should().Contain($"below the deploy root {where}").And.Contain("directory.recurse: false")
            .And.Contain($"exclude '{template.Trim('/')}/**'");
    }

    [Theory]
    [InlineData("deploy", "poc-template")]
    [InlineData("deploy", "deployments/poc-template")]
    public void Warning_ATemplateOutsideTheDeployRoot_IsNull(string root, string template) =>
        PocTemplateSyncScope.Warning(new PocTargetConfig { DeployRoot = root, TemplatePath = template }).Should().BeNull();
}
