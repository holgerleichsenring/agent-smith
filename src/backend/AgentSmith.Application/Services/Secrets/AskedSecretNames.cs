using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Series;
using AgentSmith.Domain.Models;

namespace AgentSmith.Application.Services.Secrets;

/// <summary>
/// 2026-11-30-9f35d (operator 2026-11-30, the one exception to declaring): the project secrets a run asked for by a secret
/// question — its own, kept in its context (names only) and checkpointed with the ask, and those its series' master asked
/// for, kept on the series record. A run's commands get them under their own names without a sandbox.secrets declaration,
/// through the same StoredSecretEnvSandbox a declared value takes.
/// </summary>
public sealed class AskedSecretNames(ISeriesRunStore? series = null)
{
    /// <summary>Notes on the run's context that it asked for <paramref name="name"/>.</summary>
    public static void Remember(PipelineContext pipeline, string name)
    {
        ArgumentNullException.ThrowIfNull(pipeline);
        var known = pipeline.TryGet<IReadOnlyList<string>>(ContextKeys.AskedSecrets, out var asked) && asked is not null ? asked : [];
        // An array, so the checkpoint names a type it can read back.
        if (!known.Contains(name, StringComparer.Ordinal)) pipeline.Set<IReadOnlyList<string>>(ContextKeys.AskedSecrets, known.Append(name).ToArray());
    }

    /// <summary>The names this run's commands get: its own asks, and its ticket's series master's.</summary>
    public async Task<IReadOnlyList<string>> OfAsync(PipelineContext pipeline, string project, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(pipeline);
        var own = pipeline.TryGet<IReadOnlyList<string>>(ContextKeys.AskedSecrets, out var asked) && asked is not null ? asked : [];
        if (series is null || !pipeline.TryGet<TicketId>(ContextKeys.TicketId, out var ticket) || ticket is null) return own;
        var record = await series.ForTicketAsync(project, ticket.Value, ct);
        return [.. own.Concat(record?.AskedSecrets ?? []).Distinct(StringComparer.Ordinal)];
    }
}
