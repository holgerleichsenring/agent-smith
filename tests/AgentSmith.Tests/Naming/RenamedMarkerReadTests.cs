using System.Text.Json.Nodes;
using AgentSmith.Application.Services.Handlers;
using AgentSmith.Application.Services.Pocs.Pipeline;
using AgentSmith.Application.Services.SpecDialog;
using AgentSmith.Application.Services.Specs;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Reviews;
using AgentSmith.Contracts.Tickets;
using AgentSmith.Infrastructure.Services.Providers.Argo;
using AgentSmith.Server.Services.Webhooks;
using FluentAssertions;

namespace AgentSmith.Tests.Naming;

/// <summary>
/// 2026-12-02-ab71a: every marker written before the rename into a ticket, a pull request, a repository file or a
/// manifest is still read; the new form is what is written.
/// </summary>
public sealed class RenamedMarkerReadTests
{
    [Fact]
    public void SpecRegion_RetiredPair_Replaced()
    {
        const string body = "Intro.\n\n<!-- agentsmith:spec:begin - old -->\n\nold spec\n\n<!-- agentsmith:spec:end -->\n";

        var rewritten = FramedTicketRegion.Replace(body, FramedTicketRegion.Wrap("new spec"));

        rewritten.Should().StartWith("Intro.").And.Contain("new spec").And.Contain("codeably:spec:begin")
            .And.NotContain("old spec").And.NotContain("agentsmith:spec");
    }

    [Fact]
    public void SpecRegion_Wrap_WritesCodeably() =>
        FramedTicketRegion.Wrap("x").Should().Contain("<!-- codeably:spec:begin").And.Contain("<!-- codeably:spec:end -->");

    [Fact]
    public void LabelNote_RetiredPair_Stripped()
    {
        const string body = "## Goal\nOne.\n<!-- agentsmith:note:begin - bookkeeping -->\n## What these labels bind\nx\n<!-- agentsmith:note:end -->\n";

        TicketLabelNoteStripper.Strip(body).Should().Be("## Goal\nOne.");
    }

    [Fact]
    public void OpenQuestions_RetiredHtml_Recognised()
    {
        OpenQuestionsCommentMarkers.IsOpenQuestionsComment("<!--agent-smith:open-questions-->\n<!--Q1-->").Should().BeTrue();
        OpenQuestionsCommentMarkers.MarkdownLeadingMarker.Should().Be("<!--codeably:open-questions-->");
    }

    [Theory]
    [InlineData("<!-- codeably:rework -->\ncodeably — x")]
    [InlineData("<!-- agentsmith:rework -->\nAgent Smith — x")]
    public void OwnPrNote_BothPrefixes_Ours(string body)
    {
        OwnPrNoteMarker.IsOurs(body, writtenByToken: true).Should().BeTrue();
        OwnPrNoteMarker.IsOurs(body, writtenByToken: false).Should().BeFalse();
    }

    [Fact]
    public void BaseRefresh_NewNote_Ours_OldOneStillResolvable()
    {
        OwnPrNoteMarker.StartsWithOurs(RefreshBranchBaseHandler.Marker).Should().BeTrue();
        RefreshBranchBaseHandler.Markers.Forms.Should().Contain("<!-- agent-smith:base-refresh -->");
    }

    [Fact]
    public void Principles_RetiredMarker_Read()
    {
        const string body = "# Coding Principles\n\n<!-- agentsmith:principles composed=core+go status=ratified -->\n";

        DesignPrinciplesDigest.Render([new ContextDocument("svc", null, null, ".codeably/principles.md", body)])
            .Should().Contain("Composed from core+go, status ratified.");
    }

    [Fact]
    public void PocPipeline_RetiredMarker_Ours()
    {
        PocPipelineTemplate.IsOurs("# agent-smith: poc-build — written by poc-target-install\n").Should().BeTrue();
        PocPipelineTemplate.IsOurs(PocPipelineTemplate.Marker + "\n").Should().BeTrue();
        PocPipelineTemplate.IsOurs("# someone's pipeline\n").Should().BeFalse();
    }

    [Fact]
    public void Argo_RetiredAnnotation_Read() =>
        ArgoDeploymentRead.From(Answer(("agent-smith.io/variables-checksum", "old")))!.VariablesChecksum.Should().Be("old");

    [Fact]
    public void Argo_NewWins() =>
        ArgoDeploymentRead.From(Answer(("agent-smith.io/variables-checksum", "old"), ("codeably.ai/variables-checksum", "new")))!
            .VariablesChecksum.Should().Be("new");

    /// <summary>2026-12-02-01f0b: the old header is configuration an operator changes once, not data; it is refused.</summary>
    [Theory]
    [InlineData("X-Codeably-Change", true)]
    [InlineData("X-AgentSmith-Change", false)]
    public void VoteHeader_OnlyNew(string header, bool vote) =>
        AzureDevOpsPrReviewVoteWebhookHandler.IsVoteDelivery(
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { [header] = "review-vote" }).Should().Be(vote);

    [Fact]
    public void SiblingMarker_EitherForm_Known() =>
        SpecPrBody.SiblingMarkers.In("body\n<!-- agentsmith:sibling-prs -->").Should().BeTrue();

    private static JsonObject Answer(params (string Key, string Value)[] annotations)
    {
        var map = new JsonObject();
        foreach (var (key, value) in annotations) map[key] = value;
        var deployment = new JsonObject
        {
            ["metadata"] = new JsonObject { ["name"] = "app", ["generation"] = 1 },
            ["spec"] = new JsonObject
            {
                ["replicas"] = 1,
                ["template"] = new JsonObject { ["metadata"] = new JsonObject { ["annotations"] = map } },
            },
        };
        return new JsonObject { ["manifest"] = deployment.ToJsonString() };
    }
}
