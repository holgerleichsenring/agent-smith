using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Application.Services.Configuration;

/// <summary>
/// 2026-10-12-967ah: refuses a pinned skills release older than the first one that speaks the
/// spec names. From v5.13.0 the skills ask the derivation for "specs" and fill {MaxSpecs}; the
/// readers of the older words are gone, so an older pin would derive nothing. Only a pin that
/// is pulled (the default source) is judged, and only a tag that reads as a version.
/// <para>2026-11-30-de1eb: the floor is the first release whose masters read and write the methodology
/// directory as .codeably/ — an older one would send every master to a directory this release no longer has.</para>
/// </summary>
public sealed class SkillsConfigValidator
{
    /// <summary>The first skills release whose masters name the methodology directory .codeably/.</summary>
    public const string MinimumVersion = "v5.50.0";

    public IEnumerable<StartupFinding> Findings(SkillsConfig skills)
    {
        ArgumentNullException.ThrowIfNull(skills);
        if (skills.Source != SkillsSourceMode.Default || !TryParse(skills.Version, out var pinned)) yield break;
        if (pinned >= Version.Parse(MinimumVersion.TrimStart('v'))) yield break;
        yield return new StartupFinding(
            StartupSubsystems.Configuration, StartupFindingSeverity.Blocking,
            $"skills.version {skills.Version} predates {MinimumVersion}, the first skills release whose masters "
            + $"read and write the methodology directory as .codeably/, and this release has no other. Pin {MinimumVersion} or later.",
            Field: "skills.version");
    }

    private static bool TryParse(string? tag, out Version version)
    {
        version = new Version();
        return !string.IsNullOrWhiteSpace(tag) && Version.TryParse(tag.Trim().TrimStart('v', 'V'), out version!);
    }
}
