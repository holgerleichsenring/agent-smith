using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Application.Services.Configuration;

/// <summary>
/// 2026-10-12-967ah: refuses a pinned skills release older than the first one that speaks the
/// spec names. From v5.13.0 the skills ask the derivation for "specs" and fill {MaxSpecs}; the
/// readers of the older words are gone, so an older pin would derive nothing. Only a pin that
/// is pulled (the default source) is judged, and only a tag that reads as a version.
/// <para>2026-11-30-de1eb: the floor is the first release whose masters read and write the methodology
/// directory as .codeably/ — an older one would send every master to a directory this release no longer has.</para>
/// <para>2026-12-02-2558: the floor is the first release published as codeably-skills-&lt;version&gt;.tar.gz, the only
/// asset name this release downloads; an older release carries agentsmith-skills-* alone and its pull would 404.</para>
/// </summary>
public sealed class SkillsConfigValidator
{
    /// <summary>The first skills release published as codeably-skills-&lt;version&gt;.tar.gz.</summary>
    public const string MinimumVersion = "v5.51.0";

    public IEnumerable<StartupFinding> Findings(SkillsConfig skills)
    {
        ArgumentNullException.ThrowIfNull(skills);
        if (skills.Source != SkillsSourceMode.Default || !TryParse(skills.Version, out var pinned)) yield break;
        if (pinned >= Version.Parse(MinimumVersion.TrimStart('v'))) yield break;
        yield return new StartupFinding(
            StartupSubsystems.Configuration, StartupFindingSeverity.Blocking,
            $"skills.version {skills.Version} predates {MinimumVersion}, the first skills release published as "
            + $"codeably-skills-<version>.tar.gz, the only file name this release downloads (older releases also predate "
            + $"the .codeably/ methodology directory). Pin {MinimumVersion} or later.",
            Field: "skills.version");
    }

    private static bool TryParse(string? tag, out Version version)
    {
        version = new Version();
        return !string.IsNullOrWhiteSpace(tag) && Version.TryParse(tag.Trim().TrimStart('v', 'V'), out version!);
    }
}
