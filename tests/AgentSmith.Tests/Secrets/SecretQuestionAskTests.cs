using AgentSmith.Application.Services.Series;
using AgentSmith.Application.Services.Tools;
using AgentSmith.Application.Services.Triage;
using AgentSmith.Contracts.Dialogue;
using AgentSmith.Contracts.Series;
using AgentSmith.Domain.Models;
using AgentSmith.Tests.Series;
using FluentAssertions;

namespace AgentSmith.Tests.Secrets;

/// <summary>
/// 2026-11-30-9f35d: a ticket run's and the series master's ask_human can name a project secret — under the name rule, the
/// environment's, alone and without choices or a default; a run question the master carries keeps its name; the
/// checkpointed question carries it.
/// </summary>
public sealed class SecretQuestionAskTests
{
    private const string Name = "DISPOSABLE_SQLSERVER_CONNECTION_STRING";
    private readonly InMemorySeriesRunStore _store = new();

    [Fact]
    public void TicketAskHuman_SecretName_RequiresEnvironmentAnswerer()
    {
        var host = new TicketClarificationToolHost();

        host.AskHuman("Which database?", answerer: "target", secret_name: Name).Should().Contain("ask it with answerer 'environment'");
        host.HasAsked.Should().BeFalse();
        host.AskHuman("The tests need a database.", answerer: "environment", secret_name: Name).Should().Contain("run pauses");

        var asked = host.Asked.Single();
        (asked.SecretName, asked.Answerer).Should().Be((Name, QuestionAnswerers.Environment));
        asked.Question.Should().Contain($"Store {Name} as a project secret");
        MasterQuestionCheckpoint.Compose(host.Asked, "ask-1").SecretName.Should().Be(Name);
        host.AskHuman("And the plan?", answerer: "plan").Should().Contain("asked on its own");
    }

    [Fact]
    public void TicketAskHuman_SecretName_BadName_IsRefusedNamingTheRule()
    {
        var host = new TicketClarificationToolHost();

        host.AskHuman("x", answerer: "environment", secret_name: "db-url").Should().Contain("^[A-Z_][A-Z0-9_]*$");
        host.AskHuman("x", answerer: "environment", secret_name: Name,
            choices: [new HumanToolHost.AskHumanChoice("a", null)]).Should().Contain("takes no choices");
        host.HasAsked.Should().BeFalse();
        new TicketClarificationToolHost { Derivation = true }.AskHuman("x", answerer: "environment", secret_name: Name)
            .Should().Contain("spec derivation");
    }

    [Fact]
    public async Task SeriesAskHuman_SecretName_HasNoDefaultAndNoChoices()
    {
        var beat = await BeatAsync([]);
        (await new SeriesAskTool(beat, _store, 120).AskHumanAsync("x", secret_name: "bad name")).Should().Contain("Not asked");
        (await new SeriesAskTool(beat, _store, 120).AskHumanAsync("x", choices: [new("a")], secret_name: Name)).Should().Contain("no choices");

        var said = await new SeriesAskTool(beat, _store, 120).AskHumanAsync("The tests need a database.", secret_name: Name);

        said.Should().Contain("waits for the operator");
        var question = _store.Records["sr-1"].Question!;
        (question.SecretName, question.NoDefault, question.DeadlineAt, question.Choices.Count).Should().Be((Name, true, (DateTimeOffset?)null, 0));
        question.Text.Should().Contain($"Store {Name} as a project secret");
        _store.Records["sr-1"].AskedSecrets.Should().BeEmpty("a name reaches the series' runs once a person stored it for the question");
        SeriesSecretAsk.Refusal(Name, null, "final").Should().Contain("merge question");
    }

    [Fact]
    public async Task SeriesAskHuman_ForTicket_InheritsTheRunsSecretName()
    {
        var fact = SeriesRecords.Fact("42", "waiting_for_input") with
        {
            DialogueJobId = "run-42",
            PendingQuestion = new DialogQuestion("q-42", QuestionType.FreeText, "Need a database", null, null, null, TimeSpan.FromDays(14))
            {
                Answerers = [QuestionAnswerers.Environment], SecretName = Name,
            },
        };
        var beat = await BeatAsync([fact]);

        await new SeriesAskTool(beat, _store, 120).AskHumanAsync("Ticket 42 needs the database's connection string.", forTicket: "42");

        var question = _store.Records["sr-1"].Question!;
        (question.SecretName, question.ForQuestionId, question.NoDefault).Should().Be((Name, "q-42", true));
        _store.Records["sr-1"].AskedSecrets.Should().BeEmpty("the run asked it; the run receives it");
    }

    private async Task<SeriesBeat> BeatAsync(IReadOnlyList<SeriesTicketFact> facts)
    {
        var record = SeriesRecords.Running();
        await _store.OpenAsync(record, default);
        return new SeriesBeat(record, facts, SeriesRecords.T);
    }
}
