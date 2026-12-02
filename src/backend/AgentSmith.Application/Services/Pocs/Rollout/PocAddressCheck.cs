using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Application.Services.Pocs.Rollout;

/// <summary>2026-12-02-d5ff: how an address check ended — the answer below 500 that settled it, or the last answer and
/// the note why it did not settle (no answer within the wait, or no check at all).</summary>
public sealed record PocAddressCheck(PocAddressAnswer? Answered, PocAddressAnswer? Last, string? Note)
{
    /// <summary>scheme://host of the answer, the PoC's link from now on; null when nothing answered.</summary>
    public string? LiveUrl => Answered?.Url.GetLeftPart(UriPartial.Authority);

    /// <summary>The sentence's address part.</summary>
    public string Sentence => Answered is { } a
        ? $"The address {a.Url} answered ({a.Said}), so something serves it"
        : $"The address did not confirm it: {Note}";
}
