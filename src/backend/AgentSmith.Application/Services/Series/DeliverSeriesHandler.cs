using AgentSmith.Application.Models;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Reviews;
using AgentSmith.Contracts.Series;
using AgentSmith.Domain.Models;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Application.Services.Series;

/// <summary>
/// 2026-11-24-f9c5e: a beat's delivery of a series with a series branch. Once every ticket landed, each repo a ticket pull request
/// merged into the series branch gets one pull request from it into the default branch (<see cref="SeriesFinalPullRequest"/>);
/// in Delivering — the series check passed with no new failure — the series is done once every one merged, which also wakes the
/// tickets outside the series that waited for it. A series without a branch has nothing here. 2026-11-25-9992e: this step
/// opens and reads them only; the series master merges them (merge_pull_request "final").
/// </summary>
public sealed class DeliverSeriesHandler(ISeriesRunStore store, SeriesFinalPullRequest finals, ISeriesTicketActs acts, IServiceScopeFactory scopes,
    DialogueGlobalConfig? dialogue = null) // 2026-11-28-d1ffc: the master's budget, for whether it can act on the final question's answer
    : ICommandHandler<DeliverSeriesContext>
{
    public async Task<CommandResult> ExecuteAsync(DeliverSeriesContext context, CancellationToken cancellationToken)
    {
        if (!context.Pipeline.TryGet<SeriesBeat>(ContextKeys.SeriesBeat, out var beat) || beat is null) return CommandResult.Ok("No series to deliver.");
        if (beat.Record.IntegrationBranch is not { } branch) return CommandResult.Ok("The series has no series branch; nothing to deliver.");
        if (beat.Facts.Count == 0 || !beat.Facts.All(f => f.Landed)) return CommandResult.Ok($"Not every ticket landed on {branch} yet.");
        var (repos, unread) = await ReposAsync(context.Project, beat.Record, branch, cancellationToken);
        if (unread) return CommandResult.Ok("A landed ticket's pull request has no target read yet; the next beat delivers.");
        var steps = new List<(string Repo, SeriesDeliveryStep Step)>();
        foreach (var repo in repos) steps.Add((repo.Name, await StepAsync(beat, repo, branch, cancellationToken)));
        beat.Said.AddRange(steps.Select(s => s.Step.Say).OfType<string>());
        var done = beat.Record.State == SeriesRunStates.Delivering && steps.Count > 0 && steps.All(s => s.Step.Merged);
        List<SeriesDelivery> deliveries = [.. steps.Select(s => s.Step.Delivery).OfType<SeriesDelivery>()];
        var question = AsksFinal(beat, steps) ? FinalQuestion(beat, deliveries) : null;
        if (await store.UpdateAsync(beat.Record.Id, r => Asked(r, question) with
            {
                Deliveries = deliveries,
                State = done && r.State == SeriesRunStates.Delivering ? SeriesRunStates.Done : r.State,
                FinishedAt = done && r.State == SeriesRunStates.Delivering ? beat.Now : r.FinishedAt,
            }, cancellationToken) is { } kept) beat.Record = kept;
        if (question is not null && beat.Record.Question?.Id == question.Id) beat.Said.Add(SeriesQuestionText.Asked(question));
        if (done) await EndAsync(context, beat, branch, cancellationToken);
        return CommandResult.Ok(steps.Count == 0 ? "No ticket pull request merged into the series branch; nothing to deliver."
            : string.Join("; ", steps.Select(s => $"{s.Repo}: {s.Step.Line}")));
    }

    // 2026-11-28-d1ffc: delivery started — every final pull request is open and none merged — and the final merge was never
    // asked about: the series asks the operator, as the master's merge question would. Only a series with a branch delivers,
    // and only review end has one, so a person always reviews these. A master that cannot act (its loop failed, its budget is
    // spent) could not carry out the answer: the question waits until it can.
    private bool AsksFinal(SeriesBeat beat, IReadOnlyList<(string Repo, SeriesDeliveryStep Step)> steps) =>
        beat.Record is { State: SeriesRunStates.Delivering, Conversation.Length: > 0 }
        && SeriesLeads.PullRequests(beat.Record, (dialogue ?? new DialogueGlobalConfig()).SeriesMasterBudgetUsd)
        && !beat.Record.Raised.Contains(SeriesBeatDemand.FinalAskedKey) && QuestionSlotFree(beat.Record.Question)
        && steps.Count > 0 && steps.All(s => s.Step is { IsOpen: true, Delivery.Url.Length: > 0 });

    // The slot is free when no question waits and an answered one already reached the master — a handed answer that has not
    // is handed again after a failed loop, so it is never overwritten.
    private static bool QuestionSlotFree(SeriesQuestion? question) => question is null or { Answer: not null, Delivered: true };

    // The merge question links this beat's final pull requests, which the record keeps only with the update below.
    private static SeriesQuestion FinalQuestion(SeriesBeat beat, List<SeriesDelivery> deliveries)
    {
        beat.Record = beat.Record with { Deliveries = deliveries };
        return SeriesMergeQuestion.Of(beat, SeriesMergeQuestion.FinalText, SeriesPullRequestTools.Final);
    }

    // Read again inside the store's update: the question lands only on a free slot, and the once-key with it.
    private static SeriesRunRecord Asked(SeriesRunRecord record, SeriesQuestion? question) =>
        question is null || !QuestionSlotFree(record.Question) || record.Raised.Contains(SeriesBeatDemand.FinalAskedKey) ? record
            : record with { Question = question, Raised = [.. record.Raised, SeriesBeatDemand.FinalAskedKey] };

    // One repo's step; a host that fails is said and tried again next beat, and never stops the beat's other steps.
    private async Task<SeriesDeliveryStep> StepAsync(SeriesBeat beat, RepoConnection repo, string branch, CancellationToken ct)
    {
        var known = beat.Record.Deliveries.FirstOrDefault(d => d.Repo == repo.Name);
        try { return await finals.StepAsync(beat.Record, repo, branch, known, beat.Facts, ct); }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            return SeriesDeliveryStep.Of(known ?? new SeriesDelivery(repo.Name, string.Empty, string.Empty), "failed",
                $"The final pull request of {repo.Name} could not be read or opened: {ex.Message.Split('\n', 2)[0].Trim()}");
        }
    }

    private async Task EndAsync(DeliverSeriesContext context, SeriesBeat beat, string branch, CancellationToken ct)
    {
        var woken = await acts.WakeDependentsAsync(context.Project.Name, [.. beat.Record.Tickets.Select(t => t.TicketId)], ct);
        beat.Said.Add($"The series reached the default branch from {branch} in every repository; it is done."
            + (woken > 0 ? $" {woken} ticket(s) outside it that waited for it can start now." : string.Empty)
            // 2026-11-30-eef1: a done series waits on no question (SeriesWaitingQuestion); the chat says so after it
            + (beat.Record.Question is { Answer: null, TicketId: null } ? " Its open question needs no answer any more." : string.Empty));
    }

    // The project's repos a ticket pull request of the series merged into the series branch, in the project's order.
    // Unread: a merged ticket pull request's target is not read yet, so where the series has work is not known yet either.
    private async Task<(IReadOnlyList<RepoConnection> Repos, bool Unread)> ReposAsync(ResolvedProject project, SeriesRunRecord record,
        string branch, CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        if (scope.ServiceProvider.GetService<IPrReviewRecordReader>() is not { } reader) return ([], true);
        var repos = new HashSet<string>(StringComparer.Ordinal);
        var unread = false;
        foreach (var ticket in record.Tickets)
            foreach (var pr in (await reader.ByTicketAsync(project.Name, ticket.TicketId, ct)).Where(r => r.State == PrReviewStates.Merged))
                if (pr.TargetBranch == branch) repos.Add(pr.Repo);
                else unread |= pr.TargetBranch is null;
        return ([.. project.Repos.Where(r => repos.Contains(r.Name))], unread);
    }
}
