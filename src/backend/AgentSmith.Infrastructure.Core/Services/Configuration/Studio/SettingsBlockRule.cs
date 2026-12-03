using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Domain.Exceptions;
using AgentSmith.Infrastructure.Core.Services.Configuration.Theme;

namespace AgentSmith.Infrastructure.Core.Services.Configuration.Studio;

/// <summary>
/// 2026-10-13-8762v: a series or spec_review block the run would refuse is never stored — the one rule, read where
/// it is used. 2026-11-10-8e59: shared by a settings save and a YAML import, so neither path stores what the other
/// refuses.
/// </summary>
internal static class SettingsBlockRule
{
    public static IReadOnlyList<string> Problems(object value) =>
        value switch
        {
            SeriesConfig series => series.Problems(), SpecReviewConfig review => review.Problems(),
            PreconditionsConfig preconditions => preconditions.Problems(), BranchCleanupConfig cleanup => cleanup.Problems(),
            TicketsConfig tickets => tickets.Problems(), HoldsConfig holds => holds.Problems(), PocsConfig pocs => pocs.Problems(),
            ThemeConfig theme => ThemeRule.Problems(theme), _ => [], // 2026-12-03-2ab4b
        };

    public static void Validate(RawAgentSmithConfig raw)
    {
        ArgumentNullException.ThrowIfNull(raw);
        IReadOnlyList<string> problems = [.. Problems(raw.Series), .. Problems(raw.SpecReview), .. Problems(raw.Preconditions), .. Problems(raw.BranchCleanup),
            .. Problems(raw.Tickets), .. Problems(raw.Holds), .. Problems(raw.Pocs), .. Problems(raw.Theme)];
        if (problems.Count > 0)
            throw new ConfigurationException($"Invalid settings in the imported file: {string.Join("; ", problems)}");
    }
}
