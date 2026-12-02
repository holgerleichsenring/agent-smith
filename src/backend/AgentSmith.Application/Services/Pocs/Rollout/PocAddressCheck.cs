using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Application.Services.Pocs.Rollout;

/// <summary>2026-12-02-d5ff: how an address check ended — the answer that settled it, or the last answer and the note
/// why it did not settle (no confirming answer within the wait, or no check at all). 2026-12-02-ceb4: only an answer that
/// confirms the app settles it (<see cref="PocAddressAnswer.Confirms"/>).</summary>
public sealed record PocAddressCheck(PocAddressAnswer? Confirmed, PocAddressAnswer? Last, string? Note)
{
    /// <summary>scheme://host of the confirming answer, the PoC's link from now on; null when nothing confirmed.</summary>
    public string? LiveUrl => Confirmed?.Url.GetLeftPart(UriPartial.Authority);

    /// <summary>The sentence's address part.</summary>
    public string Sentence => Confirmed is { } a
        ? $"The address {a.Url} answered ({a.Said}), so the app serves it"
        : $"The address did not confirm the app: {Note}";
}
