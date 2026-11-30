using System.Text.RegularExpressions;
using AgentSmith.Contracts.Sandbox;

namespace AgentSmith.Application.Services.Sandbox;

/// <summary>
/// 2026-08-28-b630: the one reading of a declared <c>secretName:key</c> reference. The
/// resolver builds the pod spec from it and the preflight check reports on it, so a
/// reference the gate calls well-formed is exactly one the pod spec can carry — two
/// readings would eventually disagree about which typo is a typo. 2026-11-30-9f35b: and of a
/// <c>${NAME}</c> stored-secret reference beside it.
/// </summary>
public static partial class SandboxSecretReference
{
    /// <summary>True when <paramref name="value"/> is a secret name and a key joined by
    /// one separator, both sides non-empty. Nothing else is guessed at.</summary>
    public static bool TryParse(string? value, out SecretRef? reference)
    {
        reference = null;
        var parts = (value ?? string.Empty).Split(':', 2);
        if (parts.Length != 2 || parts[0].Length == 0 || parts[1].Length == 0) return false;
        reference = new SecretRef(parts[0], parts[1]);
        return true;
    }

    /// <summary>2026-11-30-9f35b: true when <paramref name="value"/> is <c>${NAME}</c> — a stored secret's name, resolved
    /// project first, then the installation's, when a step is sent. Checked before <see cref="TryParse"/>.</summary>
    public static bool TryParseStored(string? value, out string? name)
    {
        var match = StoredReference().Match(value ?? string.Empty);
        name = match.Success ? match.Groups[1].Value : null;
        return name is not null;
    }

    [GeneratedRegex(@"^\$\{([A-Za-z_][A-Za-z0-9_]*)\}$")]
    private static partial Regex StoredReference();
}
