using System.Security.Cryptography;
using System.Text;
using AgentSmith.Contracts.Repairs;

namespace AgentSmith.Application.Services.Admin.Repairs;

/// <summary>
/// 2026-11-29-c7c2f: the digest a preview hands out and a confirmation brings back — over the kind, the target and the
/// state the plan read, so consent given on one state does not act on another. A staleness token, not a secret.
/// </summary>
public static class RepairDigest
{
    public static string Of(string kind, RepairTarget target, IReadOnlyList<string> state)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(state);
        var text = string.Join("\n", [kind, target.ToString(), .. state]);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..16];
    }

    /// <summary>A short fingerprint of an entry's text, so a state line names it without carrying it.</summary>
    public static string Fingerprint(string text) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text ?? string.Empty)))[..8];
}
