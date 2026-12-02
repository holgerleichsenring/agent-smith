using AgentSmith.Application.Services.Admin;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Services;

namespace AgentSmith.Application.Services.Pocs.Removal;

/// <summary>
/// 2026-12-02-765fb: deletes a PoC's stored secret values through <see cref="SecretWrite"/> in the PoC's scope, before its
/// row goes. A PoC with values while the vault is unavailable, or a value whose delete failed, is refused with the reason,
/// so the run fails and the row stays for a retry; a PoC without values needs no vault.
/// </summary>
public sealed class PocSecretRemoval(ISecretVault vault, SecretWrite secrets)
{
    public const string Actor = "poc-remove";

    /// <summary>How many values were deleted, or why not all of them were.</summary>
    public async Task<(int Deleted, string? Refusal)> DeleteAsync(long pocId, string runId, CancellationToken ct)
    {
        var scope = SecretScope.Poc(pocId);
        var states = await vault.StatesAsync(scope, ct);
        if (states.Count == 0) return (0, null);
        if (vault.Unavailable is { } unavailable)
            return (0, $"its {states.Count} secret value(s) cannot be deleted: {unavailable}");
        var (deleted, failed) = (0, new List<string>());
        foreach (var state in states)
        {
            var report = await secrets.RunAsync(new SecretWriteRequest(state.Name, SecretWriteRequest.Delete, null, Actor, scope), runId, ct);
            if (report.Written) deleted++;
            else failed.Add(report.Line);
        }
        return failed.Count == 0 ? (deleted, null) : (deleted, $"not every secret value was deleted: {string.Join(" ", failed)}");
    }
}
