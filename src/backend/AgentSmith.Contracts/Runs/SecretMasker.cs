using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;

namespace AgentSmith.Contracts.Runs;

/// <summary>
/// p0423: replaces the credential values this framework itself staged before anything is
/// written to a trace.
/// <para>
/// Masking is a REPLACEMENT of known strings, never a guess at what looks secret. The
/// values are known — the framework put them into the sandbox — so there is no pattern to
/// match and no false sense of safety from one. A trace nobody may share is a trace nobody
/// will use, and a trace that leaks a token once is worse than none.
/// </para>
/// <para>
/// 2026-10-01-7f7aa: the values are read at mask time from <see cref="ISecretValues"/>, not
/// frozen from the configuration loaded at startup — a secret added in the Studio later was
/// otherwise never masked. The ordered list is rebuilt only when the source list changes.
/// </para>
/// <para>
/// 2026-11-23-933dg: <paramref name="frame"/>'s values — the secret variables of the PoC project whose run this flow is —
/// are replaced beside the installation's; outside a run's frame there are none.
/// </para>
/// <para>
/// 2026-11-30-9f35a: a project's own stored values are replaced only on a flow whose frame names that project (or on a
/// flow outside any run's frame — the admin reads — where every project's are), so one project's value never masks, or
/// refuses a write in, another project's run.
/// </para>
/// </summary>
public sealed class SecretMasker(ISecretValues secrets, RunMaskFrame? frame = null)
{
    private const string Mask = "***";
    /// <summary>2026-11-17-f3a8d: the shortest value the masker masks — a stored secret must be at least this long.</summary>
    public const int MinimumMaskedLength = 6;

    /// <summary>
    /// 2026-10-25-c5a7i: what a model provider sees in place of a secret. Named, unlike the
    /// trace's "***", so a write that carries it back can be recognised and refused.
    /// </summary>
    public const string ProviderPlaceholder = "[masked-secret]";

    private Snapshot _snapshot = new([], []);
    private Merged _merged = new([], [], [], []);

    public string Apply(string text) => Apply(text, Mask);

    /// <summary>2026-10-25-c5a7i: replaces every known value with <paramref name="placeholder"/>.</summary>
    public string Apply(string text, string placeholder)
    {
        if (string.IsNullOrEmpty(text)) return text;
        var values = Values();
        foreach (var value in values)
            text = text.Replace(value, placeholder, StringComparison.Ordinal);
        return text;
    }

    // Merged and ordered again, so a frame or project value inside an installation token never leaves it half-masked.
    private IReadOnlyList<string> Values()
    {
        var (extra, own, source) = (frame?.Current ?? [], ProjectValues(), Maskable());
        if (extra.Count == 0 && own.Count == 0) return source;
        var merged = _merged;
        if (ReferenceEquals(merged.Extra, extra) && ReferenceEquals(merged.Own, own) && ReferenceEquals(merged.Source, source))
            return merged.Values;
        _merged = merged = new Merged(extra, own, source, Order(extra.Concat(own).Concat(source)));
        return merged.Values;
    }

    // 2026-11-30-9f35a: a run's flow masks its own project's values, read live; any other flow masks every project's.
    private IReadOnlyList<string> ProjectValues() =>
        (frame?.Project is { } project && !InstallationScope.Is(project)
            ? secrets.ProjectValues(project) : secrets.AllProjectValues()) ?? [];

    private IReadOnlyList<string> Maskable()
    {
        var source = secrets.All();
        var snapshot = _snapshot;
        if (ReferenceEquals(snapshot.Source, source)) return snapshot.Values;
        _snapshot = snapshot = new Snapshot(source, Order(source));
        return snapshot.Values;
    }

    /// <summary>The values a masker replaces, longest first: blank, short and repeated values dropped.</summary>
    internal static IReadOnlyList<string> Order(IEnumerable<string> values) =>
        values
            // 2026-11-30-9f35b: a multi-line value (a key, a connection block) is also masked line by line, because a
            // command's output reaches the drawer one line at a time.
            .SelectMany(v => v is not null && v.Contains('\n') ? [v, .. v.Split('\n').Select(line => line.TrimEnd('\r'))] : new[] { v })
            .Where(v => !string.IsNullOrWhiteSpace(v) && v.Length >= MinimumMaskedLength)
            .Distinct(StringComparer.Ordinal)
            // Longest first: a token that contains a shorter secret must not be left
            // half-masked by the shorter replacement running first.
            .OrderByDescending(v => v.Length)
            .ToList();

    private sealed record Snapshot(IReadOnlyList<string> Source, IReadOnlyList<string> Values);

    // 2026-11-30-9f35a: the last merge, kept while the frame's, the project's and the installation's lists are the same instances.
    private sealed record Merged(
        IReadOnlyList<string> Extra, IReadOnlyList<string> Own, IReadOnlyList<string> Source, IReadOnlyList<string> Values);
}
