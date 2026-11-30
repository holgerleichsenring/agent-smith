using AgentSmith.Application.Models;
using AgentSmith.Server.Services.Webhooks;
using FluentAssertions;

namespace AgentSmith.Tests.Bootstrap;

/// <summary>
/// 2026-11-30-de1eb: a repository still on the retired methodology directory is refused as a whole — the reason
/// replaces the per-file list in every place that shows it: the preflight, the dashboard and a PR command.
/// </summary>
public sealed class RemoteBootstrapVerdictTests
{
    private const string Unmoved = "This repository still uses .agentsmith/ — re-run init to move it to .codeably/.";

    [Fact]
    public void Refused_IsIncomplete_AndItsOnlyProblemIsTheReason()
    {
        var verdict = RemoteBootstrapVerdict.Refused(Unmoved);

        verdict.State.Should().Be(RemoteBootstrapState.Incomplete);
        verdict.Problems().Should().Equal(Unmoved);
    }

    [Fact]
    public void Problems_PerFile_DescribesEachMissingFile()
    {
        var verdict = RemoteBootstrapVerdict.Of([new ContextProbeResult("api", ContextYaml: true, Principles: false, RetiredPrinciples: false)]);

        verdict.Problems().Should().Equal("'api' has no principles.md");
    }

    [Fact]
    public void PrCommand_WholeRepositoryReason_IsAnsweredWithIt()
    {
        PrCommandTexts.NotBootstrapped("feature/x", RemoteBootstrapVerdict.Refused(Unmoved))
            .Should().EndWith($"this command started nothing: {Unmoved}").And.NotContain("is not initialised");
    }
}
