using System.Globalization;

namespace AgentSmith.Contracts.Models;

/// <summary>
/// 2026-11-23-933dg: whose a stored secret value is — the installation's (a catalog secret) or one PoC's (a variable of
/// that PoC). <see cref="Text"/> is what the store's Scope column holds: 'installation' or 'poc:&lt;id&gt;'.
/// 2026-11-30-9f35a: or one project's — 'project:&lt;id&gt;', the id its config row's (ConfigEntities.Id), so a name of
/// any length fits and a project re-created under the same name is a new id holding nothing.
/// </summary>
public sealed record SecretScope
{
    public const string InstallationText = "installation";
    private const string PocPrefix = "poc:";
    private const string ProjectPrefix = "project:";

    /// <summary>The Scope column's width: 'project:' plus a long id (27 characters) fits.</summary>
    public const int MaxLength = 32; // not a limit: the column width 'project:' + a 64-bit id fits in

    /// <summary>The stored Name column's width (StoredSecrets.Name), so also the longest PoC variable name.</summary>
    public const int NameMaxLength = 200; // not a limit: the StoredSecrets.Name column width

    private SecretScope(SecretScopeKind kind, string text, long? id) => (Kind, Text, Id) = (kind, text, id);

    public static SecretScope Installation { get; } = new(SecretScopeKind.Installation, InstallationText, null);

    public static SecretScope Poc(long pocId) =>
        new(SecretScopeKind.Poc, PocPrefix + pocId.ToString(CultureInfo.InvariantCulture), pocId);

    /// <summary>2026-11-30-9f35a: the scope of the project whose config row is <paramref name="projectEntityId"/>.</summary>
    public static SecretScope Project(long projectEntityId) =>
        new(SecretScopeKind.Project, ProjectPrefix + projectEntityId.ToString(CultureInfo.InvariantCulture), projectEntityId);

    public SecretScopeKind Kind { get; }

    public string Text { get; }

    private long? Id { get; }

    /// <summary>The PoC whose variable this is; null for any other scope.</summary>
    public long? PocId => Kind == SecretScopeKind.Poc ? Id : null;

    /// <summary>2026-11-30-9f35a: the config row of the project whose value this is; null for any other scope.</summary>
    public long? ProjectEntityId => Kind == SecretScopeKind.Project ? Id : null;

    public bool IsInstallation => Kind == SecretScopeKind.Installation;

    /// <summary>The scope a stored Scope column names; null when it names none.</summary>
    public static SecretScope? Parse(string? text)
    {
        if (string.Equals(text, InstallationText, StringComparison.Ordinal)) return Installation;
        if (IdAfter(text, PocPrefix) is { } poc) return Poc(poc);
        return IdAfter(text, ProjectPrefix) is { } project ? Project(project) : null;
    }

    public override string ToString() => Text;

    private static long? IdAfter(string? text, string prefix) =>
        text is not null && text.StartsWith(prefix, StringComparison.Ordinal)
        && long.TryParse(text[prefix.Length..], NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? id : null;
}
