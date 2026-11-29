using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Persistence.Services.Secrets;
using AgentSmith.Server.Contracts;

namespace AgentSmith.Server.Services.Startup;

/// <summary>
/// 2026-11-29-6a82: what a master-key rotation means for the personal access tokens. A token hashed under the
/// previous key verifies, and is re-hashed under the current one on its next use; one never used before _PREVIOUS is
/// removed stops working then. A token hashed under a key the ring holds no longer is refused already. Advisory: both
/// are said, nothing is changed.
/// </summary>
public sealed class PersonalTokenKeyProbe(IPersonalTokenStore tokens, TimeProvider clock) : IStartupProbe
{
    public string Subsystem => StartupSubsystems.PersonalTokens;

    public async Task<IReadOnlyList<StartupFinding>> ProbeAsync(CancellationToken cancellationToken)
    {
        var counts = await tokens.KeyCountsAsync(clock.GetUtcNow(), cancellationToken);
        var findings = new List<StartupFinding>();
        if (counts.UnderPreviousKey > 0) findings.Add(Finding(
            $"{counts.UnderPreviousKey} personal access token(s) are hashed under the previous master key "
            + $"({MasterKeyRing.Variable}_PREVIOUS). Each is re-hashed under the current key on its next use; one not "
            + "used before that variable is removed stops working then."));
        if (counts.UnderRetiredKey > 0) findings.Add(Finding(
            $"{counts.UnderRetiredKey} personal access token(s) were issued under a retired master key, one the ring "
            + "no longer holds, so they are refused. Their owners create new ones; the token lists mark them."));
        return findings;
    }

    private StartupFinding Finding(string message) =>
        new(Subsystem, StartupFindingSeverity.Advisory, message, Field: "personal tokens");
}
