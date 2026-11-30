using System.Text.Json;
using AgentSmith.Application.Services.Resume;
using AgentSmith.Application.Services.Sandbox;
using AgentSmith.Application.Services.Secrets;
using AgentSmith.Application.Services.Tools;
using AgentSmith.Application.Services.Triage;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Dialogue;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Runs;
using AgentSmith.Contracts.Sandbox;
using AgentSmith.Contracts.Services;
using AgentSmith.Domain.Models;
using AgentSmith.Sandbox.Wire;
using AgentSmith.Server.Services.Dialogue;
using AgentSmith.Tests.Series;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.Secrets;

/// <summary>
/// 2026-11-30-9f35d (operator 2026-11-30, the exception to declaring): a name a run or its series' master asked for reaches
/// that run's commands without a sandbox.secrets declaration, through the same stamping a declared value takes; and along
/// the whole way — the ask, the checkpoint, the stored answer, the resumed context — no value appears but in the step.
/// </summary>
public sealed class AskedSecretDeliveryTests
{
    private const string Name = "DISPOSABLE_SQLSERVER_CONNECTION_STRING";
    private const string Value = "Server=db;Password=stored-on-the-card";

    private static LoadedSecretValues Values() => new(new AgentSmithConfig
    {
        Secrets = new Dictionary<string, string> { ["INSTALL_ONLY"] = "installation-only-value-1" },
        ProjectSecrets = new Dictionary<string, IReadOnlyDictionary<string, string>>
        {
            ["sample"] = new Dictionary<string, string> { [Name] = Value, ["SERIES_KEY"] = "series-key-value-1" },
        },
    });

    [Fact]
    public async Task AskedSecret_ReachesTheAskingRunsCommandsWithoutADeclaration()
    {
        var store = new InMemorySeriesRunStore();
        await store.OpenAsync(SeriesRecords.Running() with { AskedSecrets = ["SERIES_KEY", "INSTALL_ONLY"] }, default);
        var pipeline = new PipelineContext();
        pipeline.Set(ContextKeys.TicketId, new TicketId("43"));
        AskedSecretNames.Remember(pipeline, Name);

        var asked = await new AskedSecretNames(store).OfAsync(Restored(pipeline), "sample", default);
        var inner = new Recording();
        await new StoredSecretEnv(Values()).Wrap(inner, null, "sample", asked)
            .RunStepAsync(new Step(Step.CurrentSchemaVersion, Guid.NewGuid(), StepKind.Run, Command: "sh"), null, default);

        asked.Should().Equal(Name, "SERIES_KEY", "INSTALL_ONLY");
        inner.Steps.Single().Env!.Should().Contain(Name, Value).And.Contain("SERIES_KEY", "series-key-value-1")
            .And.NotContainKey("INSTALL_ONLY", "an asked name takes the project's own value only, never the installation's");
    }

    [Fact]
    public async Task SecretQuestion_EndToEnd_ValueInNoTrailTranscriptAnswerOrStepMessage()
    {
        // The run asks and parks: the checkpoint carries the question and the run's context (names only).
        var host = new TicketClarificationToolHost();
        host.AskHuman("The tests need a disposable database.", answerer: "environment", secret_name: Name);
        var pipeline = new PipelineContext();
        var written = new CapturingWriter();
        await new MasterQuestionCheckpoint(written, Mock.Of<IDialogueJobIdentity>(j => j.Resolve(It.IsAny<PipelineContext>()) == "job-1"),
            NullLogger<MasterQuestionCheckpoint>.Instance).WriteAsync(pipeline, host.Asked, default);
        var checkpoint = new RunCheckpointRecord("r-1", "sample", "43", null, "code", "job-1", written.Question!.QuestionId,
            JsonSerializer.Serialize(written.Question), "[]", written.Context!, 1, DateTimeOffset.UtcNow.AddMinutes(-1),
            DateTimeOffset.UtcNow.AddDays(14), null);

        // The operator stores the value on the card; whatever is sent as the answer — the value pasted, here — is replaced.
        var stored = await AnswerAsync(checkpoint, new DialogAnswer(checkpoint.QuestionId, Value, Value, DateTimeOffset.UtcNow, "ann"));
        var stepMessage = MasterOpenQuestionsHandler.Reengage(new PipelineCommand(CommandNames.MasterOpenQuestions), stored).Message;

        // The resumed run's commands get the value in their environment, and what they print is masked.
        var restored = new PipelineContext();
        Serializer().Restore(checkpoint.ContextJson, restored);
        var inner = new Recording();
        await new StoredSecretEnv(Values()).Wrap(inner, null, "sample", await new AskedSecretNames().OfAsync(restored, "sample", default))
            .RunStepAsync(new Step(Step.CurrentSchemaVersion, Guid.NewGuid(), StepKind.Run, Command: "sh"), null, default);

        JsonSerializer.Serialize(new object[] { checkpoint, stored, host.Asked, stepMessage }).Should().NotContain(Value);
        stored.Answer.Should().Be($"{Name} is set as a project secret of sample (by ann).");
        inner.Steps.Single().Env![Name].Should().Be(Value);
        new SecretMasker(Values(), new RunMaskFrame()).Apply($"failed: {Value}").Should().Be("failed: ***");
    }

    private static async Task<DialogAnswer> AnswerAsync(RunCheckpointRecord checkpoint, DialogAnswer sent)
    {
        var stored = new List<DialogAnswer>();
        var inner = new Mock<IDialogueAnswerInbox>();
        inner.Setup(i => i.TryDeliverAsync("job-1", It.IsAny<DialogAnswer>(), It.IsAny<CancellationToken>()))
            .Callback<string, DialogAnswer, CancellationToken>((_, a, _) => stored.Add(a)).ReturnsAsync(true);
        var checkpoints = Mock.Of<IRunCheckpointStore>(c =>
            c.ListPendingAsync(It.IsAny<CancellationToken>()) == Task.FromResult<IReadOnlyList<RunCheckpointRecord>>(new[] { checkpoint }));
        var states = Mock.Of<IProjectSecretStates>(s => s.StateAsync("sample", Name, It.IsAny<CancellationToken>())
            == Task.FromResult<StoredSecretState?>(new StoredSecretState(Name, "ann", DateTimeOffset.UtcNow, "k1", true, true)));
        await new SecretAnswerInbox(inner.Object, checkpoints, new SecretAnswer(states)).TryDeliverAsync("job-1", sent, default);
        return stored.Single();
    }

    private sealed class CapturingWriter : IDialogueCheckpointWriter
    {
        public DialogQuestion? Question { get; private set; }
        public string? Context { get; private set; }

        public Task<bool> TryCheckpointAsync(PipelineContext pipeline, DialogQuestion question, string dialogueJobId, CancellationToken ct)
        {
            (Question, Context) = (question, Serializer().Serialize(pipeline));
            return Task.FromResult(true);
        }
    }

    private static PipelineContextSerializer Serializer() => new(NullLogger<PipelineContextSerializer>.Instance);

    private static PipelineContext Restored(PipelineContext pipeline)
    {
        var restored = new PipelineContext();
        Serializer().Restore(Serializer().Serialize(pipeline), restored);
        return restored;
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
