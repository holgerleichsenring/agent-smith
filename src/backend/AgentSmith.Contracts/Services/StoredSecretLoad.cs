namespace AgentSmith.Contracts.Services;

/// <summary>
/// 2026-11-18-78efb: one load of the values stored in the admin area — the ones that opened, keyed by the secret's
/// name in lower case, and the ones that exist but did not open, keyed the same way with a reason that names no value.
/// A secret in neither has no stored value at all. 2026-11-30-9f35a: and each project's own values, keyed by project
/// name and then by the name as written (upper case by rule), the same way.
/// </summary>
public sealed record StoredSecretLoad(IReadOnlyDictionary<string, string> Values, IReadOnlyDictionary<string, string> Unreadable)
{
    public static StoredSecretLoad Empty { get; } = new(new Dictionary<string, string>(), new Dictionary<string, string>());

    /// <summary>2026-11-30-9f35a: project -> NAME -> value, for the projects that hold any.</summary>
    public IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> ProjectValues { get; init; } =
        new Dictionary<string, IReadOnlyDictionary<string, string>>();

    /// <summary>2026-11-30-9f35a: project -> NAME -> why its stored value does not open, naming no value.</summary>
    public IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> ProjectUnreadable { get; init; } =
        new Dictionary<string, IReadOnlyDictionary<string, string>>();

    /// <summary>Counts only: a load holds secret values, and a record's generated text would print them.</summary>
    public override string ToString() =>
        $"{Values.Count} stored value(s), {Unreadable.Count} unreadable, {ProjectValues.Count} project(s) with values";
}
