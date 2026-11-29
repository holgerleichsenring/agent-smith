using AgentSmith.Application.Services.Series;
using AgentSmith.Contracts.Repairs;
using AgentSmith.Contracts.Series;
using AgentSmith.Contracts.Services;

namespace AgentSmith.Application.Services.Admin.Repairs;

/// <summary>
/// 2026-11-29-c7c2f: removes the named entries — and only those — from a series master's thread or a conversation's
/// transcript; the preview lists each entry's role and size. Refused while the conversation is mid-turn or the series
/// master is in a beat, as the resume route refuses a conversation mid-turn.
/// </summary>
public sealed class TranscriptCleanRepair(ISeriesRunStore series, IConversationTranscripts transcripts, IRunOutcomeReader outcomes)
    : IRepairKind
{
    public string Kind => RepairKinds.TranscriptClean;

    public async Task<RepairPlan> PlanAsync(RepairTarget target, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (target.SeriesId is null == target.SessionId is null)
            return RepairPlan.Refused("transcript-clean names one transcript: series_id for a series master's thread, or session_id for a conversation.");
        if (target.Entries is not { Count: > 0 } named)
            return RepairPlan.Refused("transcript-clean names the entries to remove, by the numbers its preview lists.");
        var (entries, refusal) = target.SeriesId is { } id ? await ThreadAsync(id, ct) : await TranscriptAsync(target.SessionId!, ct);
        if (entries is null) return RepairPlan.Refused(refusal!);
        var outside = named.Where(i => i < 0 || i >= entries.Count).ToList();
        if (outside.Count > 0)
            return RepairPlan.Refused($"Entry {string.Join(", ", outside)} is not in the transcript, which holds {entries.Count} entries numbered from 0.");
        return RepairPlan.Of(
            [.. named.Distinct().Order().Select(i => $"remove #{i} {entries[i].Role}, {entries[i].Text.Length} characters")],
            StateOf(entries));
    }

    public async Task<string?> ActAsync(RepairRequest request, RepairPlan plan, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(plan);
        var named = request.Target.Entries!.Distinct().ToList();
        if (request.Target.SeriesId is { } id) return await CleanThreadAsync(id, named, plan, ct);
        var edit = await transcripts.RemoveAsync(request.Target.SessionId!, named,
            t => StateOf(t.Entries).SequenceEqual(plan.State, StringComparer.Ordinal), ct);
        return edit == TranscriptEdit.Removed
            ? $"Removed {named.Count} entr{(named.Count == 1 ? "y" : "ies")} from conversation {request.Target.SessionId}'s transcript."
            : null;
    }

    private async Task<string?> CleanThreadAsync(string id, IReadOnlyCollection<int> named, RepairPlan plan, CancellationToken ct)
    {
        var moved = false;
        await series.UpdateAsync(id, r =>
        {
            moved = !StateOf(Entries(r.ThreadJson)).SequenceEqual(plan.State, StringComparer.Ordinal);
            return moved ? r : r with { ThreadJson = SeriesThread.Without(r.ThreadJson, named) };
        }, ct);
        return moved ? null : $"Removed {named.Count} entr{(named.Count == 1 ? "y" : "ies")} from series {id}'s master thread.";
    }

    private async Task<(IReadOnlyList<TranscriptEntry>? Entries, string? Refusal)> ThreadAsync(string id, CancellationToken ct)
    {
        if (await series.GetAsync(id, ct) is not { } record) return (null, $"There is no series {id}; find kind=series lists them.");
        if (record.BeatRunId is { } beat && await outcomes.ReadAsync(beat, ct) is { IsEnded: false })
            return (null, $"The series master is in a beat (run {beat}); clean its thread once that beat has finished.");
        return (Entries(record.ThreadJson), null);
    }

    private async Task<(IReadOnlyList<TranscriptEntry>? Entries, string? Refusal)> TranscriptAsync(string sessionId, CancellationToken ct)
    {
        if (await transcripts.ReadAsync(sessionId, ct) is not { } transcript)
            return (null, $"No conversation has session id '{sessionId}'.");
        return transcript.MidTurn
            ? (null, "This conversation is in the middle of a turn. Clean it once that turn has replied.")
            : (transcript.Entries, null);
    }

    private static IReadOnlyList<TranscriptEntry> Entries(string threadJson) =>
        [.. SeriesThread.Entries(threadJson).Select(e => new TranscriptEntry(e.Role, e.Text))];

    private static IReadOnlyList<string> StateOf(IReadOnlyList<TranscriptEntry> entries) =>
        [.. entries.Select((e, i) => $"#{i} {e.Role} {e.Text.Length} {RepairDigest.Fingerprint(e.Text)}")];
}
