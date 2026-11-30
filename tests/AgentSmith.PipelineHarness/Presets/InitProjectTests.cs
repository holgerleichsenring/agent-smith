using AgentSmith.PipelineHarness.Composition;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.PipelineHarness.Presets;

/// <summary>
/// p0199d fast-tier init-project coverage. Exercises the full preset chain
/// (PipelineNameInitializer, FetchTicket (p0322a), CheckoutSource, AnalyzeCode,
/// PublishProjectLanguage, LoadSkills, BootstrapDiscover, BootstrapDispatch,
/// BootstrapRound, WriteRunResult, InitCommit) against the SkillsBackend.
/// Fixture catalog. StubSourceProvider surfaces an existing
/// .codeably/contexts/default tree, so this is a RE-INIT — and since
/// 2026-09-23-9bb2 a re-init runs the discovery round like any other init,
/// with that tree stated to it as prior art. Its answer is the FIRST item the
/// scripted queue serves; BootstrapDispatch then matches csharp-bootstrap by
/// project_language='csharp' and fans out one BootstrapRound. The scripted
/// LLM writes principles.md so BootstrapRound's "0 changes" guard
/// stays green. StubProjectAnalyzer replaces the LLM-driven analyzer so the
/// ScriptedChatClient queue isn't consumed before BootstrapDiscover runs.
/// </summary>
[Trait("Category", "PipelineHarness")]
public sealed class InitProjectTests
{
    [Fact]
    public async Task InitProject_RealHandlerChain_PipelineGreen()
    {
        await using var harness = RealCompositionHarness.Build(
            FixturePaths.For(FixturePaths.Default),
            SandboxBackend.Stub, session: null, SkillsBackend.Fixture,
            HarnessProjectAnalyzerStub.Register);
        EnqueueBootstrapWrite(harness);

        var runner = new PipelineRunner(harness.Services);
        var result = await runner.RunAsync("init-project");

        result.IsSuccess.Should().BeTrue(
            $"init-project handler chain must complete with the fixture skill catalog: {result.Message}");
        harness.ChatClient.ToolCalls.First("write_file").StringArg("path")
            .Should().Contain("principles.md",
                "BootstrapRound's only allowed write_file surface in the fixture is the principles file");
        harness.ChatClient.ToolCalls.First("write_context_yaml").StringArg("context_name")
            .Should().Be("default",
                "context.yaml must go through the typed write_context_yaml tool (p0193)");
    }

    [Fact]
    public async Task InitProject_StartedWithATicketLikeALabel_RunsInInitModeOnAFreshInitBranch()
    {
        // 2026-11-17-713ea: the runner seeds a ticket id, which is the shape a tracker label's
        // init has. Init mode and the init branch come from the pipeline name alone.
        await using var harness = RealCompositionHarness.Build(
            FixturePaths.For(FixturePaths.Default),
            SandboxBackend.Stub, session: null, SkillsBackend.Fixture,
            HarnessProjectAnalyzerStub.Register);
        EnqueueBootstrapWrite(harness);

        var runner = new PipelineRunner(harness.Services);
        var result = await runner.RunAsync(AgentSmith.Contracts.Commands.PipelinePresets.InitProjectName);

        result.IsSuccess.Should().BeTrue(result.Message);
        var context = runner.LastContext!;
        AgentSmith.Application.Services.InitRunSeed.IsInitRun(context).Should().BeTrue();
        context.Get<string>(AgentSmith.Contracts.Commands.ContextKeys.CheckoutBranch).Should().Be("agent-smith/init");
        AgentSmith.Application.Services.RunBranchResolver.Resolve(context)!.CutFresh.Should().BeTrue(
            "every init cuts its branch fresh from the base");
    }

    [Fact]
    public async Task InitProject_RepositoryWithNoSource_FailsNamingItInsteadOfReportingSuccess()
    {
        await using var harness = RealCompositionHarness.Build(
            FixturePaths.For(FixturePaths.Default),
            SandboxBackend.Stub, session: null, SkillsBackend.Fixture,
            HarnessProjectAnalyzerStub.Register);
        // What discovery answers for a repository with no source: complete, and nothing in it.
        harness.ChatClient.EnqueueText("""{ "status": "complete", "components": [] }""");

        var runner = new PipelineRunner(harness.Services);
        var result = await runner.RunAsync("init-project");

        result.IsSuccess.Should().BeFalse(
            "a run that queued zero bootstrap rounds must not report success: {0}", result.Message);
        result.Message.Should().Contain("'primary'").And.Contain("holds no source to read");
        result.Message.Should().NotContain("already bootstrapped");
    }

    /// <summary>2026-11-30-de1eb: re-running init on a repository still carrying .agentsmith/ is the migration, and
    /// its derivation starts from the operator's own contexts — read from the retired directory before the move.</summary>
    [Fact]
    public async Task InitProject_UnmovedRepo_PriorArtIsTheRetiredContexts()
    {
        await using var harness = RealCompositionHarness.Build(
            FixturePaths.For(FixturePaths.Default),
            SandboxBackend.Stub, session: null, SkillsBackend.Fixture,
            HarnessProjectAnalyzerStub.Register);
        ((AgentSmith.Tests.TestHelpers.StubSourceProviderFactory)harness.Services
            .GetRequiredService<AgentSmith.Contracts.Providers.ISourceProviderFactory>()).RetiredContexts = ["api", "web"];
        EnqueueBootstrapWrite(harness);

        var runner = new PipelineRunner(harness.Services);
        await runner.RunAsync(AgentSmith.Contracts.Commands.PipelinePresets.InitProjectName);

        var discovery = harness.ChatClient.PromptsSeen.First(p => p.Contains("Previously derived", StringComparison.Ordinal));
        discovery.Should().Contain("- `api` —").And.Contain("- `web` —",
            "the contexts the operator declared under .agentsmith/ are the derivation's prior art, not a fresh start");
    }

    private static void EnqueueBootstrapWrite(RealCompositionHarness harness)
    {
        harness.ChatClient
            // 2026-09-23-9bb2: the discovery round is a model call on a re-init too, and it
            // runs before the bootstrap round — so its answer is queued first.
            .EnqueueText(
                """
                {
                  "status": "complete",
                  "components": [
                    { "name": "default", "workdir": ".", "language": "csharp", "evidence": "Fixture.csproj" }
                  ]
                }
                """)
            .EnqueueToolCall("write_file",
                """{"path":"primary/.codeably/contexts/default/principles.md","content":"# Harness fixture coding principles"}""")
            // p0193-fix: BootstrapRound fails loudly unless context.yaml exists on
            // the sandbox after the round — script the typed write path too.
            .EnqueueToolCall("write_context_yaml",
                """{"repo":"","context_name":"default","document":{"meta":{"workdir":"."},"stack":{"lang":"csharp","image":"mcr.microsoft.com/dotnet/sdk:8.0"}}}""")
            .EnqueueText("Bootstrap files written.");
    }
}
