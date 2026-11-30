using AgentSmith.Application.Services.Secrets;
using AgentSmith.Contracts.Series;

namespace AgentSmith.Application.Services.Series;

/// <summary>
/// 2026-11-30-9f35d: a series question naming a project secret is answered only by <see cref="SecretAnswer"/>'s fixed text,
/// once the series' project holds a value stored for it — never by a message's text. Until then it keeps waiting, and a
/// message sent meanwhile is told where the value goes. The master's own secret question, once answered, puts its name on
/// the series record, so every run of the series receives the value (a carried run question's run has it in its context).
/// </summary>
public sealed class SeriesSecretQuestion(ISeriesRunStore store, SecretAnswer rule)
{
    /// <summary>The answered question; null while it keeps waiting.</summary>
    public async Task<SeriesQuestion?> AnsweredAsync(SeriesBeat beat, SeriesQuestion waiting, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(beat);
        ArgumentNullException.ThrowIfNull(waiting);
        var secret = waiting.SecretName!;
        var text = await rule.FixedTextAsync(beat.Record.Project, secret, waiting.AskedAt, ct);
        if (text is null)
        {
            if (beat.Messages.Count > 0) beat.Said.Add(SecretAnswer.NotYet(beat.Record.Project, secret));
            return null;
        }
        if (waiting.ForTicket is null && await store.UpdateAsync(beat.Record.Id,
                r => r with { AskedSecrets = SeriesSecretAsk.Remembered(r.AskedSecrets, secret) }, ct) is { } kept) beat.Record = kept;
        return waiting with { Answer = text, AnsweredAt = beat.Now, AnsweredBy = beat.Messages.FirstOrDefault()?.Author };
    }
}
