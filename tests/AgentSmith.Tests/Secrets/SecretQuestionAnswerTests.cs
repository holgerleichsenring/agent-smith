using System.Text.Json;
using AgentSmith.Application.Services.Holds;
using AgentSmith.Application.Services.Secrets;
using AgentSmith.Application.Services.Series;
using AgentSmith.Contracts.Dialogue;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Series;
using AgentSmith.Contracts.Services;
using AgentSmith.Domain.Models;
using AgentSmith.Server.Extensions;
using AgentSmith.Server.Services.Dialogue;
using AgentSmith.Server.Services.Series;
using AgentSmith.Tests.Series;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Moq;

namespace AgentSmith.Tests.Secrets;

/// <summary>
/// 2026-11-30-9f35d: a question naming a project secret is answered only by the fixed text, and only while the project
/// holds the value — at the one answer inbox (route, Slack, Teams, a ticket comment, tell_ticket, the default), on the hot
/// stream, at the answer route, at the series intake; it never takes a default; and it is a Decide hold in its project.
/// </summary>
public sealed class SecretQuestionAnswerTests
{
    private const string Name = "DISPOSABLE_SQLSERVER_CONNECTION_STRING";
    private const string Pasted = "Server=db;Password=pasted-into-a-message";
    private readonly Dictionary<string, StoredSecretState> _held = new();
    private readonly RecordingInbox _inner = new();
    private readonly Mock<IRunCheckpointStore> _checkpoints = new();

    public SecretQuestionAnswerTests() =>
        _checkpoints.Setup(c => c.ListPendingAsync(It.IsAny<CancellationToken>())).ReturnsAsync(() => [Checkpoint()]);

    private SecretAnswer Rule => new(new States(_held));

    private void Hold(bool readable = true, DateTimeOffset? setAt = null) =>
        _held[Name] = new StoredSecretState(Name, "ann", setAt ?? DateTimeOffset.UtcNow, "k1", true, readable);

    private SecretAnswerInbox Inbox => new(_inner, _checkpoints.Object, Rule);

    [Fact]
    public async Task SecretAnswerInbox_AnyAnswerToASecretQuestion_StoresTheFixedText()
    {
        Hold();

        (await Inbox.TryDeliverAsync("job-1", Answer(Pasted), default)).Should().BeTrue();

        _inner.Stored.Single().Answer.Should().Be($"{Name} is set as a project secret of alpha (by ann).");
        JsonSerializer.Serialize(_inner.Stored).Should().NotContain(Pasted);
    }

    [Fact]
    public async Task SecretAnswerInbox_NoValueYet_StoresNothing()
    {
        (await Inbox.TryDeliverAsync("job-1", Answer(Pasted), default)).Should().BeFalse();
        Hold(readable: false);
        (await Inbox.TryDeliverAsync("job-1", Answer("set"), default)).Should().BeFalse("a value the keys cannot open is no value");

        _inner.Stored.Should().BeEmpty();
        (await Inbox.TryDeliverAsync("job-2", Answer("an ordinary answer") with { QuestionId = "other" }, default)).Should().BeTrue();
    }

    [Fact]
    public async Task SecretAnswerInbox_AValueStoredBeforeTheQuestion_DoesNotAnswerIt()
    {
        Hold(setAt: AskedAt.AddMinutes(-5));

        (await Inbox.TryDeliverAsync("job-1", Answer("set"), default)).Should().BeFalse(
            "asking for an existing secret never hands it out by itself; a person stores it for this question");
        _inner.Stored.Should().BeEmpty();
    }

    [Fact]
    public async Task TellTicket_SecretQuestion_DeliversTheFixedText()
    {
        Hold();
        var told = new DialogAnswer("q-1", "Ann stored it, go on.", null, DateTimeOffset.UtcNow, "series master");

        await Inbox.TryDeliverAsync("job-1", told, default);

        _inner.Stored.Single().Should().Match<DialogAnswer>(a => a.Answer.StartsWith(Name + " is set") && a.AnsweredBy == "series master");
    }

    [Fact]
    public async Task DurableTransport_SecretQuestion_HotStreamCarriesTheFixedText()
    {
        Hold();
        var hot = new Mock<IDialogueTransport>();
        var transport = new DurableDialogueTransport(hot.Object, Inbox);

        await transport.PublishAnswerAsync("job-1", Answer(Pasted), default);
        _held.Clear();
        await transport.PublishAnswerAsync("job-1", Answer("again"), default);

        hot.Verify(h => h.PublishAnswerAsync("job-1", It.Is<DialogAnswer>(a => a.Answer.StartsWith(Name + " is set")), default), Times.Exactly(2));
        hot.Verify(h => h.PublishAnswerAsync(It.IsAny<string>(), It.Is<DialogAnswer>(a => a.Answer.Contains(Pasted)), default), Times.Never);
    }

    [Fact]
    public async Task RunAnswerRoute_SecretQuestionWithoutValue_Answers409()
    {
        _checkpoints.Setup(c => c.GetByRunIdAsync("r-1", It.IsAny<CancellationToken>())).ReturnsAsync(Checkpoint());
        var transport = new Mock<IDialogueTransport>();

        var result = await RunControlEndpoints.AnswerAsync("r-1", new RunControlEndpoints.AnswerRequest(Pasted), _checkpoints.Object,
            transport.Object, new SeriesLedRun(Mock.Of<ISeriesRunStore>(), new AgentSmithConfig()), new DefaultHttpContext(), Rule, default);

        result.Should().BeOfType<Conflict<string>>().Which.Value.Should().Contain("store it on the question card").And.NotContain(Pasted);
        transport.Invocations.Should().BeEmpty();
    }

    [Fact]
    public async Task SecretAnswer_InstallationValueOnly_DoesNotAnswer()
    {
        var states = new Mock<IProjectSecretStates>();
        states.Setup(s => s.StateAsync("alpha", Name, It.IsAny<CancellationToken>())).ReturnsAsync((StoredSecretState?)null);

        (await new SecretAnswer(states.Object).FixedTextAsync("alpha", Name, AskedAt, default)).Should().BeNull(
            "only the project's own scope answers; an installation secret of that name is not the project's");
    }

    [Fact]
    public async Task ParkedAnswerFallback_SecretQuestion_TakesNoDefault()
    {
        Hold();
        var store = new InMemorySeriesRunStore();
        var fallback = new AgentSmith.Server.Services.Lifecycle.ParkedAnswerFallback(
            Mock.Of<IParkedTicketDialogue>(), Inbox,
            new SeriesLedRun(store, new AgentSmithConfig()),
            new AgentSmith.Server.Services.Lifecycle.SeriesQuestionDeadline(new SeriesWakes(store, TimeProvider.System,
                Microsoft.Extensions.Logging.Abstractions.NullLogger<SeriesWakes>.Instance), TimeProvider.System),
            TimeProvider.System, Microsoft.Extensions.Logging.Abstractions.NullLogger<AgentSmith.Server.Services.Lifecycle.ParkedAnswerFallback>.Instance);
        var passed = Checkpoint() with { AnswerDeadlineAt = DateTimeOffset.UtcNow.AddHours(-1) };

        (await fallback.TakeAsync(passed, new SeriesLedScan(store), default)).Should().BeNull();

        _inner.Stored.Should().BeEmpty("a secret question never takes a default, even with the value held");
        SecretAnswerInbox.SecretNameOf(Checkpoint() with { QuestionJson = "not json" }).Should().BeNull();
    }

    [Fact]
    public void TicketQuestionHold_SecretQuestion_IsADecideHoldNotAdmin()
    {
        var facts = new TicketHoldFacts("alpha", "42")
        {
            HeadStatus = AgentSmith.Contracts.Runs.RunStatuses.WaitingForInput, Parked = true, Asked = true, Answerers = [QuestionAnswerers.Environment],
            AsksSecret = true, ParkedAt = DateTimeOffset.UtcNow,
        };

        TicketQuestionHold.Environment(facts).Should().BeNull();
        TicketQuestionHold.Target(facts)!.Addressee.Should().Be(TicketHoldAddressees.Decide);
        TicketQuestionHold.Environment(facts with { AsksSecret = false })!.Addressee.Should().Be(TicketHoldAddressees.Admin);
    }

    [Fact]
    public async Task SeriesQuestions_SecretQuestion_MessageTextNeverBecomesTheAnswer()
    {
        var (store, beat) = await SeriesBeatAsync(Pasted);
        Hold();

        await new SeriesQuestions(store, AgentSmith.Tests.TestSupport.SeriesWakeDoubles.Budget(store), new DialogueGlobalConfig(),
            new SeriesSecretQuestion(store, new SecretAnswer(new States(_held, "sample")))).SettleAsync(beat, default);

        store.Records["sr-1"].Question!.Answer.Should().Be($"{Name} is set as a project secret of sample (by ann).");
        store.Records["sr-1"].AskedSecrets.Should().Equal(new[] { Name }, "the master's own question, once answered, reaches the series' runs");
        JsonSerializer.Serialize(store.Records["sr-1"]).Should().NotContain(Pasted);
        beat.Reasons.Should().NotContain(r => r.Contains(Pasted));
    }

    [Fact]
    public async Task SeriesQuestions_SecretQuestionWithoutValue_KeepsWaiting()
    {
        var (store, beat) = await SeriesBeatAsync(Pasted);

        await new SeriesQuestions(store, AgentSmith.Tests.TestSupport.SeriesWakeDoubles.Budget(store), new DialogueGlobalConfig(),
            new SeriesSecretQuestion(store, new SecretAnswer(new States(_held, "sample")))).SettleAsync(beat, default);

        store.Records["sr-1"].Question!.Answer.Should().BeNull();
        beat.Said.Should().ContainSingle().Which.Should().Contain($"{Name} is not stored for this question in project sample yet").And.NotContain(Pasted);
        store.Records["sr-1"].AskedSecrets.Should().BeEmpty();
    }

    private static async Task<(InMemorySeriesRunStore, SeriesBeat)> SeriesBeatAsync(string message)
    {
        var store = new InMemorySeriesRunStore();
        var question = SeriesQuestions.Ask("Need a database", [], null, SeriesRecords.T, 120, noDefault: true) with { SecretName = Name };
        var record = SeriesRecords.Running() with { Question = question };
        await store.OpenAsync(record, default);
        var beat = new SeriesBeat(record, [], SeriesRecords.T.AddMinutes(1));
        beat.Messages.Add(new SeriesOperatorMessage(10, message, SeriesRecords.T.AddMinutes(1)));
        return (store, beat);
    }

    private static DialogAnswer Answer(string text) => new("q-1", text, "a comment", DateTimeOffset.UtcNow, "ann");

    private static readonly DateTimeOffset AskedAt = DateTimeOffset.UtcNow.AddHours(-1);

    private static RunCheckpointRecord Checkpoint() => new(
        "r-1", "alpha", "42", null, "code", "job-1", "q-1",
        JsonSerializer.Serialize(new DialogQuestion("q-1", QuestionType.FreeText, "Need a database", null, null, null, TimeSpan.FromDays(14))
        {
            Answerers = [QuestionAnswerers.Environment], SecretName = Name,
        }), "[]", "{}", 1, AskedAt, DateTimeOffset.UtcNow.AddHours(1), null);

    private sealed class States(Dictionary<string, StoredSecretState> held, string project = "alpha") : IProjectSecretStates
    {
        public Task<StoredSecretState?> StateAsync(string asked, string name, CancellationToken ct) =>
            Task.FromResult(asked == project ? held.GetValueOrDefault(name) : null);
    }

    private sealed class RecordingInbox : IDialogueAnswerInbox
    {
        public List<DialogAnswer> Stored { get; } = [];

        public Task<bool> TryDeliverAsync(string dialogueJobId, DialogAnswer answer, CancellationToken cancellationToken)
        {
            if (Stored.Any(a => a.QuestionId == answer.QuestionId)) return Task.FromResult(false);
            Stored.Add(answer);
            return Task.FromResult(true);
        }

        public Task<DialogAnswer?> GetAsync(string dialogueJobId, string questionId, CancellationToken cancellationToken) =>
            Task.FromResult(Stored.FirstOrDefault(a => a.QuestionId == questionId));
    }
}
