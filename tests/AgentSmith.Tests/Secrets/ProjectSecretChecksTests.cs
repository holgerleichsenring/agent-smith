using AgentSmith.Application.Services.Events;
using AgentSmith.Application.Services.Preflight.Run;
using AgentSmith.Application.Services.Sandbox;
using AgentSmith.Application.Services.Secrets;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Events;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Models.Preflight;
using AgentSmith.Contracts.Runs;
using AgentSmith.Contracts.Sandbox;
using AgentSmith.Contracts.Services;
using AgentSmith.Sandbox.Wire;
using AgentSmith.Tests.TestHelpers;
using FluentAssertions;
using Moq;

namespace AgentSmith.Tests.Secrets;

/// <summary>
/// 2026-11-30-9f35b: a failing command that prints a stored value leaves it masked in the drawer's lines and the result's
/// tail (its trail row); the preflight checks know a '${NAME}' reference; the secrets route's references name field, name,
/// source and shadowing, read from the raw project.
/// </summary>
public sealed class ProjectSecretChecksTests
{
    private const string Value = "disposable-sql-connection-9f35b";

    private static LoadedSecretValues Values() => new(new AgentSmithConfig
    {
        Secrets = new Dictionary<string, string> { ["FEED_TOKEN"] = "installation-feed-1" },
        ProjectSecrets = new Dictionary<string, IReadOnlyDictionary<string, string>>
        {
            ["alpha"] = new Dictionary<string, string> { ["DB_URL"] = Value, ["FEED_TOKEN"] = "alpha-feed-1" },
        },
    });

    [Fact]
    public async Task SandboxEventProjector_FailingCommandEchoingTheValue_TrailRowAndEventsAreMasked()
    {
        var recorder = new AgentSmith.Tests.Events.RecordingEventPublisher();
        var inner = new Printing($"connecting with {Value}");
        var projector = new SandboxEventProjector(inner, recorder, EventTestStubs.RunContext, "api", masker: new SecretMasker(Values()));

        using (EventTestStubs.RunContext.BeginScope("run-1"))
            await projector.RunStepAsync(new Step(Step.CurrentSchemaVersion, Guid.NewGuid(), StepKind.Run, Command: "sh"), null, default);

        recorder.Events.OfType<SandboxOutputEvent>().Single().Line.Should().Be("connecting with ***");
        recorder.Events.OfType<SandboxResultEvent>().Single().OutputTail.Should().Contain("***").And.NotContain(Value);
    }

    [Fact]
    public async Task SandboxEventProjector_AMultiLineValue_IsMaskedLineByLine_AndTheCountIsWhatWasPrinted()
    {
        var recorder = new AgentSmith.Tests.Events.RecordingEventPublisher();
        var key = "-----BEGIN KEY-----\nMIIEvQIBADANBgkqhkiG9w0BAQEFAASC\n-----END KEY-----";
        var masker = new SecretMasker(new LoadedSecretValues(new AgentSmithConfig { Secrets = new Dictionary<string, string> { ["K"] = key } }));
        var projector = new SandboxEventProjector(new Printing("MIIEvQIBADANBgkqhkiG9w0BAQEFAASC"), recorder, EventTestStubs.RunContext, "api", masker: masker);

        using (EventTestStubs.RunContext.BeginScope("run-1"))
            await projector.RunStepAsync(new Step(Step.CurrentSchemaVersion, Guid.NewGuid(), StepKind.Run, Command: "sh"), null, default);

        recorder.Events.OfType<SandboxOutputEvent>().Single().Line.Should().Be("***");
        recorder.Events.OfType<SandboxResultEvent>().Single().OutputChars.Should().Be(33, "the count is what the command printed");
    }

    [Fact]
    public void ProjectSecretReferenceView_NamesTheSourceInCamelCase()
    {
        var view = AgentSmith.Server.Services.ProjectSecrets.ProjectSecretReferenceView.Of(
            new ProjectSecretReference("sandbox.secrets.env.DB_URL", "DB_URL", SecretSource.Installation, false));

        (view.Field, view.Name, view.Source, view.Shadows).Should().Be(("sandbox.secrets.env.DB_URL", "DB_URL", "installation", false));
    }

    [Fact]
    public async Task InjectedSecretCheck_StoredReferencesOnly_DoesNotWarnNotInjected()
    {
        var pipeline = new PipelineContext();
        pipeline.Set<IReadOnlyDictionary<string, ISandbox>>(ContextKeys.Sandboxes, new Dictionary<string, ISandbox>());
        pipeline.Set(ContextKeys.ProjectConfig, Project(new SandboxSecrets { Env = new() { ["DB_URL"] = "${DB_URL}" } }));

        var finding = await new InjectedSecretCheck(new SandboxSecretPresenceProbe()).RunAsync(pipeline, default);

        finding.Verdict.Should().Be(RunPreflightVerdict.Pass);
        SandboxSecretPresenceProbe.Script(new ResolvedSandboxSecrets([], []) { Stored = [new StoredSecretBinding("DB_URL", "DB_URL")] })
            .Should().Contain("${DB_URL:-}", "the probe tests the stamped variable by name, never its value");
    }

    [Fact]
    public async Task DeclaredSecretCheck_UnresolvedStoredReference_NamesFieldNotValue()
    {
        var pipeline = new PipelineContext();
        pipeline.Set(ContextKeys.ProjectConfig, Project(new SandboxSecrets
        {
            Env = new() { ["DB_URL"] = "${DB_URL}", ["MISSING_ONE"] = "${MISSING_ONE}" },
        }));

        var finding = await new DeclaredSecretCheck(Values()).RunAsync(pipeline, default);

        finding.Verdict.Should().Be(RunPreflightVerdict.Warn);
        finding.Message.Should().Contain("sandbox.secrets.env['MISSING_ONE'] references ${MISSING_ONE}").And.NotContain("DB_URL").And.NotContain(Value);
    }

    [Fact]
    public void ProjectSecretsRoute_References_NameSourceAndShadowingFromTheRawProject()
    {
        var raw = new ProjectEntity("alpha", "a", "t", [], null, [],
            Sandbox: new ProjectSandbox(Structured: new ProjectSandboxStructured(Secrets: new SandboxSecrets
            {
                Env = new() { ["DB_URL"] = "${DB_URL}", ["SF_ID"] = "sf-creds:id" },
                RepoEnv = new() { ["api"] = new() { ["NOPE"] = "${NOPE}" } },
            })),
            Registries: [new RegistryConfig("feed.example.test", "ci", "${FEED_TOKEN}")],
            Machine: new ProjectMachine("bot", "bot@example.com", Github: new ProjectMachineHoster("BOT_KEY")));
        var store = Mock.Of<IConfigStore>(s => s.GetProjects() == new[] { raw });

        var references = new ProjectSecretReferences(store, Values()).Of("ALPHA");

        references.Should().Equal(
            new ProjectSecretReference("registries[0].token", "FEED_TOKEN", SecretSource.Project, Shadows: true),
            new ProjectSecretReference("machine.github.auth", "BOT_KEY", SecretSource.Missing, false),
            new ProjectSecretReference("sandbox.secrets.env.DB_URL", "DB_URL", SecretSource.Project, false),
            new ProjectSecretReference("sandbox.secrets.repo_env.api.NOPE", "NOPE", SecretSource.Missing, false));
        new ProjectSecretReferences(store, Values()).Of("unknown").Should().BeEmpty();
    }

    private static ResolvedProject Project(SandboxSecrets secrets) =>
        new() { Name = "alpha", Sandbox = new SandboxConfig { Secrets = secrets } };

    private sealed class Printing(string line) : ISandbox
    {
        public string JobId => "job-1";
        public Task<StepResult> RunStepAsync(Step step, IProgress<StepEvent>? progress, CancellationToken ct)
        {
            progress?.Report(new StepEvent(StepEvent.CurrentSchemaVersion, step.StepId, StepEventKind.Stdout, line, DateTimeOffset.UtcNow));
            return Task.FromResult(new StepResult(Step.CurrentSchemaVersion, step.StepId, 1, false, 0.1, null, line));
        }
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
