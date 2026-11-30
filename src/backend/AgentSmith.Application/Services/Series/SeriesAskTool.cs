using System.ComponentModel;
using AgentSmith.Application.Services.Tools;
using AgentSmith.Contracts.Series;
using AgentSmith.Domain.Models;
using Microsoft.Extensions.AI;

namespace AgentSmith.Application.Services.Series;

/// <summary>2026-11-17-0207c: the series master's ask_human — one question in the conversation at a time; with a
/// recommendation the series takes it after dialogue.question_default_minutes (2026-11-28-d1ffb: unless dialogue.question_default_enabled
/// is off), without one it waits for the operator.
/// The series goes on meanwhile; the answer reaches the master in a later beat.
/// <para>2026-11-25-96aea: a merge question (mergeOf) always offers "Merge it" and "Look at the pull request first" as buttons
/// with the pull requests' links and is never taken by default — the person decides every merge in the dashboard. A series
/// without a conversation asks nothing.</para>
/// <para>2026-11-27-3532b: with forTicket it carries a ticket's run question to the operator in the master's words; the answer
/// names that ticket, whose run the master then answers with tell_ticket.</para></summary>
public sealed class SeriesAskTool(SeriesBeat beat, ISeriesRunStore store, int? defaultMinutes)
{
    public const string Name = "ask_human";
    public const string MergeIt = "Merge it";
    public const string LookFirst = "Look at the pull request first";

    public AIFunction GetTool() => AIFunctionFactory.Create(AskHumanAsync, Name);

    [Description("Asks the operator, in the conversation, one decision only they can make. Recommend a choice where you can: where the series takes defaults (the answer says), it is taken at the deadline if nobody answers — only for a choice you can carry out yourself, such as an order or a plan. A question about something only a person or the environment can do (a secret, a database, quota, a credential, access, a host approval) has no default: set onlyAPerson, and a ticket's environment question carried with forTicket never has one; it waits for the operator's answer. With mergeOf (a ticket or 'final') it is a merge question: the choices 'Merge it' and 'Look at the pull request first' and the pull requests' links are added, and it waits for the person. With forTicket (a ticket's key or id) it carries that ticket's run question: its answer reaches you to answer the run with tell_ticket. The series goes on meanwhile and the answer reaches you in a later beat.")]
    public async Task<string> AskHumanAsync(
        [Description("The question.")] string question,
        [Description("The choices, each {label, description?}.")] IReadOnlyList<HumanToolHost.AskHumanChoice>? choices = null,
        [Description("0-based index of the recommended choice.")] int? recommended_index = null,
        [Description("For a merge question: the ticket's key or id, or 'final'.")] string? mergeOf = null,
        [Description("For a ticket's run question you carry to the operator: the ticket's key or id.")] string? forTicket = null,
        [Description("True when only a person or the environment can carry out the answer (a secret, a database, quota, a credential, access, a host approval): it is never taken by default.")] bool onlyAPerson = false,
        [Description("The environment-variable name of a value the series' runs need and the project lacks (e.g. DISPOSABLE_SQLSERVER_CONNECTION_STRING). The operator stores it as a project secret on the question card; every run of the series then reads it under that name, and the answer says only that it is set. No choices, no default. A carried run question that asks for one keeps its name.")] string? secret_name = null,
        CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(beat.Record.Conversation))
            return "This series has no conversation to ask in; its ticket's page shows what waits on a person (its merge too).";
        if (beat.Record.Question is { Answer: null } waiting)
            return $"A question already waits for the operator: \"{waiting.Text}\". Its answer comes first.";
        if (SeriesSecretAsk.Refusal(secret_name, choices, mergeOf) is { } refused) return refused; // 2026-11-30-9f35d
        var asked = Question(question, choices, recommended_index, mergeOf, forTicket, onlyAPerson, secret_name);
        if (await store.UpdateAsync(beat.Record.Id,
                r => r with
                {
                    Question = asked, MasterQuestionsAsked = r.MasterQuestionsAsked + (r.Question is { Answer: null } ? 0 : 1),
                    Raised = FinalAsked(asked, r.Raised), // 2026-11-28-d1ffc: the delivery does not ask it again
                },
                ct) is { } kept) // 2026-11-25-9992k: one replacing a waiting question is not a second ask
            beat.Record = kept;
        beat.Said.Add(SeriesQuestionText.Asked(asked));
        return asked.DeadlineAt is { } at
            ? $"Asked. Without an answer the series takes \"{asked.Recommended}\" at {at:u}."
            : "Asked. It waits for the operator's answer.";
    }

    // 2026-11-30-9f35d: a secret question — the master's own, or the carried run question's — has no choices and no default.
    private SeriesQuestion Question(string question, IReadOnlyList<HumanToolHost.AskHumanChoice>? choices, int? recommended,
        string? mergeOf, string? forTicket, bool onlyAPerson, string? secretName)
    {
        var carried = string.IsNullOrWhiteSpace(forTicket) ? null : SeriesTicketLookup.Find(beat, forTicket);
        var environment = carried?.PendingQuestion?.AnswerersOrTarget.Contains(QuestionAnswerers.Environment) == true;
        var secret = string.IsNullOrWhiteSpace(mergeOf) ? secretName ?? carried?.PendingQuestion?.SecretName : null;
        var asked = string.IsNullOrWhiteSpace(mergeOf)
            ? SeriesQuestions.Ask(SeriesSecretAsk.Text(question, secret), secret is null ? choices?.Select(c => c.label).ToList() ?? [] : [],
                recommended, beat.Now, defaultMinutes, onlyAPerson || environment || secret is not null) // 2026-11-28-b1db
            : SeriesMergeQuestion.Of(beat, question, mergeOf);
        return (string.IsNullOrWhiteSpace(forTicket) ? asked : Carrying(asked, carried, forTicket)) with { SecretName = secret };
    }

    private static IReadOnlyList<string> FinalAsked(SeriesQuestion asked, IReadOnlyList<string> raised) =>
        string.Equals(asked.MergeOf, SeriesPullRequestTools.Final, StringComparison.OrdinalIgnoreCase) && !raised.Contains(SeriesBeatDemand.FinalAskedKey)
            ? [.. raised, SeriesBeatDemand.FinalAskedKey] : raised;

    // 2026-11-27-3532b: the run and question the ticket's run is parked on now — the answer goes to exactly that question.
    private static SeriesQuestion Carrying(SeriesQuestion asked, SeriesTicketFact? carried, string forTicket) => carried is { } fact
        ? asked with { ForTicket = fact.Ticket.Key, ForRunId = fact.LatestRunId, ForQuestionId = fact.PendingQuestion?.QuestionId }
        : asked with { ForTicket = forTicket.Trim() };
}
