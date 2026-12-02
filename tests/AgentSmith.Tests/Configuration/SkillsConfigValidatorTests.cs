using AgentSmith.Application.Services.Configuration;
using AgentSmith.Contracts.Models.Configuration;
using FluentAssertions;

namespace AgentSmith.Tests.Configuration;

/// <summary>
/// 2026-10-12-967ah: a pinned skills release older than the floor speaks what no reader accepts any
/// more — the configuration is refused rather than left to derive nothing (2026-11-30-de1eb: the floor
/// is the release that names .codeably/).
/// </summary>
public sealed class SkillsConfigValidatorTests
{
    private readonly SkillsConfigValidator _sut = new();

    [Theory]
    [InlineData("v5.12.3")]
    [InlineData("5.9.0")]
    [InlineData("v4.0.0")]
    public void SkillsConfigValidator_PinBelowTheFloor_IsRefused(string version)
    {
        var finding = _sut.Findings(new SkillsConfig { Source = SkillsSourceMode.Default, Version = version }).Single();

        finding.Severity.Should().Be(StartupFindingSeverity.Blocking);
        finding.Field.Should().Be("skills.version");
        finding.Reason.Should().Contain(version).And.Contain(SkillsConfigValidator.MinimumVersion);
    }

    /// <summary>2026-12-02-2558: a release older than v5.51.0 carries only the agentsmith-skills-* asset name.</summary>
    [Theory]
    [InlineData("v5.50.0")]
    [InlineData("v5.49.0")]
    [InlineData("v5.13.0")]
    public void OlderThanRenameRelease_Blocking(string version)
    {
        var finding = _sut.Findings(new SkillsConfig { Source = SkillsSourceMode.Default, Version = version }).Single();

        finding.Severity.Should().Be(StartupFindingSeverity.Blocking);
        finding.Reason.Should().Contain("codeably-skills-<version>.tar.gz").And.Contain("v5.51.0");
    }

    [Theory]
    [InlineData("v5.51.0")]
    [InlineData("v5.51.2")]
    [InlineData("v6.0.0")]
    [InlineData("main")]
    public void SkillsConfigValidator_PinAtOrAboveTheFloor_OrNotAVersion_Passes(string version) =>
        _sut.Findings(new SkillsConfig { Source = SkillsSourceMode.Default, Version = version }).Should().BeEmpty();

    [Fact]
    public void SkillsConfigValidator_AnOldVersionThatIsNotPulled_IsNotJudged() =>
        _sut.Findings(new SkillsConfig { Source = SkillsSourceMode.Embedded, Version = "v5.0.0" }).Should().BeEmpty();

    [Fact]
    public void AgentSmithConfigValidator_AnOldSkillsPin_IsAFinding() =>
        new AgentSmithConfigValidator(_sut)
            .Validate(new AgentSmithConfig { Skills = new SkillsConfig { Source = SkillsSourceMode.Default, Version = "v5.12.0" } })
            .Should().ContainSingle(reason => reason.Contains(SkillsConfigValidator.MinimumVersion));
}
