using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Builders;
using AgentSmith.Application.Services.Sandbox;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Sandbox;
using AgentSmith.Contracts.Services;
using AgentSmith.Sandbox.Wire;
using AgentSmith.Tests.Sandbox;
using AgentSmith.Tests.TestHelpers;
using FluentAssertions;
using Moq;

namespace AgentSmith.Tests.Secrets;

/// <summary>
/// 2026-11-30-9f35b: a sandbox.secrets value '${NAME}' is a stored-secret reference, kept out of the pod spec and stamped
/// into each Run step's environment at the step — project value first, a repository's binding only on its own steps, a
/// value set mid-run on the next step — and every sandbox a run's model commands reach is wrapped for it.
/// </summary>
public sealed class StoredSecretEnvSandboxTests
{
    private const string Value = "disposable-sql-connection-9f35b";
    private static readonly StoredSecretBinding Wide = new("DISPOSABLE_SQLSERVER_CONNECTION_STRING", "DISPOSABLE_SQLSERVER_CONNECTION_STRING");
    private static readonly StoredSecretBinding ApiOnly = new("API_KEY", "API_KEY", "api");

    private static LoadedSecretValues Values(string value = Value) => new(new AgentSmithConfig
    {
        Secrets = new Dictionary<string, string> { ["API_KEY"] = "installation-api-key" },
        ProjectSecrets = new Dictionary<string, IReadOnlyDictionary<string, string>>
        {
            ["alpha"] = new Dictionary<string, string> { ["DISPOSABLE_SQLSERVER_CONNECTION_STRING"] = value },
        },
    });

    private static Step Run(string? scope = null) => new(Step.CurrentSchemaVersion, Guid.NewGuid(), StepKind.Run, Command: "sh", SecretScope: scope);

    [Fact]
    public void SandboxSecretReference_DollarBraceName_IsAStoredReference()
    {
        SandboxSecretReference.TryParseStored("${DB_URL}", out var name).Should().BeTrue();
        name.Should().Be("DB_URL");
        SandboxSecretReference.TryParseStored("db-creds:url", out _).Should().BeFalse();
        SandboxSecretReference.TryParseStored("${not valid}", out _).Should().BeFalse();

        var resolved = new SandboxSecretsResolver().Resolve(new SandboxConfig { Secrets = new SandboxSecrets
        {
            Env = new() { ["DB_URL"] = "${DB_URL}", ["SF_ID"] = "sf-creds:id" },
            RepoEnv = new() { ["api"] = new() { ["API_KEY"] = "${API_KEY}" } },
        } });

        resolved.Env.Select(e => e.EnvName).Should().Equal("SF_ID");
        resolved.RepoEnv.Should().BeEmpty("the pod spec never carries a stored reference");
        resolved.Stored.Should().Equal(new StoredSecretBinding("DB_URL", "DB_URL"), new StoredSecretBinding("API_KEY", "API_KEY", "api"));
        resolved.Count.Should().Be(1);
    }

    [Fact]
    public async Task StoredSecretEnvSandbox_RunStep_GetsTheProjectValue()
    {
        var inner = new Recording();

        await new StoredSecretEnvSandbox(inner, [Wide], "alpha", Values()).RunStepAsync(Run(), null, default);

        inner.Steps.Single().Env!["DISPOSABLE_SQLSERVER_CONNECTION_STRING"].Should().Be(Value);
    }

    [Fact]
    public async Task StoredSecretEnvSandbox_RepoEnv_OnlyOnItsRepositorysSteps()
    {
        var inner = new Recording();
        var sandbox = new StoredSecretEnvSandbox(inner, [ApiOnly], "alpha", Values());

        await sandbox.RunStepAsync(Run("api"), null, default);
        await sandbox.RunStepAsync(Run("web"), null, default);

        inner.Steps[0].Env!["API_KEY"].Should().Be("installation-api-key", "alpha holds no API_KEY, so the installation's applies");
        inner.Steps[1].Env!.Should().NotContainKey("API_KEY");
    }

    [Fact]
    public async Task StoredSecretEnvSandbox_ValueWrittenMidRun_ReachesTheNextStep()
    {
        var inner = new Recording();
        var values = new Mock<ISecretValues>();
        values.SetupSequence(v => v.ResolveIn("alpha", Wide.SecretName)).Returns((string?)null).Returns(Value);
        var sandbox = new StoredSecretEnvSandbox(inner, [Wide], "alpha", values.Object);

        await sandbox.RunStepAsync(Run(), null, default);
        await sandbox.RunStepAsync(Run(), null, default);

        inner.Steps[0].Env!.Should().NotContainKey(Wide.EnvName, "a reference resolving nowhere is left unset");
        inner.Steps[1].Env![Wide.EnvName].Should().Be(Value);
    }

    [Fact]
    public async Task StoredSecretEnvSandbox_KeepsTheStepsOwnVariableAndARepositorysKubernetesOne()
    {
        var inner = new Recording();
        var kubernetes = new SecretEnvBinding(Wide.EnvName, new SecretRef("sql", "conn"), "api");
        var sandbox = new StoredSecretEnvSandbox(inner, [Wide, ApiOnly with { EnvName = "GIT_TOKEN" }], "alpha", Values(), [kubernetes]);
        var git = Run("api") with { Env = new Dictionary<string, string> { ["GIT_TOKEN"] = "the-git-token" } };

        await sandbox.RunStepAsync(git, null, default);
        await sandbox.RunStepAsync(Run("web"), null, default);

        inner.Steps[0].Env!.Should().NotContainKey(Wide.EnvName, "api's own Kubernetes variable of that name applies");
        inner.Steps[0].Env!["GIT_TOKEN"].Should().Be("the-git-token", "a variable the step already carries is kept");
        inner.Steps[1].Env![Wide.EnvName].Should().Be(Value);
    }

    [Fact]
    public async Task StoredSecretEnvSandbox_NonRunStep_GetsNothing()
    {
        var inner = new Recording();
        var read = new Step(Step.CurrentSchemaVersion, Guid.NewGuid(), StepKind.ReadFile, Path: "/work/a");

        await new StoredSecretEnvSandbox(inner, [Wide], "alpha", Values()).RunStepAsync(read, null, default);

        inner.Steps.Single().Env.Should().BeNull();
    }

    [Fact]
    public async Task EveryModelCommandSandbox_IsWrappedByStoredSecretEnv()
    {
        var workspaces = new StubWorkspaceFactory(new StubSandboxFactory());
        var languages = new Mock<ISandboxLanguageResolver>();
        languages.Setup(r => r.ResolveAllAsync(It.IsAny<RepoConnection>(), It.IsAny<ContextReadBranches>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([new RemoteContextDiscovery("default", ".", null)]);
        var coordinator = TestCoordinators.Create(workspaces, languages.Object,
            new SandboxSpecBuilder(new StubSandboxResourceResolver(), new StubAgentImageResolver()));
        var context = new PipelineContext();
        context.Set<IReadOnlyList<RepoConnection>>(ContextKeys.Repos, [new RepoConnection { Name = "api" }]);

        var sandboxes = await coordinator.EnsureSandboxesAsync(new ResolvedProject { Name = "alpha" }, context, default);

        foreach (var sandbox in sandboxes.Values)
        {
            var chain = new List<ISandbox> { sandbox };
            while (chain[^1] is ISandboxWrapper wrapper) chain.Add(wrapper.Inner);
            chain.Should().ContainSingle(s => s is StoredSecretEnvSandbox);
        }
    }

    private sealed class Recording : ISandbox
    {
        public List<Step> Steps { get; } = [];
        public string JobId => "job-1";
        public Task<StepResult> RunStepAsync(Step step, IProgress<StepEvent>? progress, CancellationToken ct)
        {
            Steps.Add(step);
            return Task.FromResult(new StepResult(Step.CurrentSchemaVersion, step.StepId, 0, false, 0.1, null, "out"));
        }
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
