using System.Text.RegularExpressions;
using AgentSmith.Infrastructure.Core.Services.Configuration.Theme;
using FluentAssertions;

namespace AgentSmith.Tests.Configuration.Theme;

/// <summary>
/// 2026-12-03-2ab4b: the state colours a theme cannot set are the repo DESIGN.md's, both sets, and each one reads at
/// 3:1 on the ground it was chosen for.
/// </summary>
public sealed class ThemeStatesTests
{
    [Theory]
    [InlineData("dark")]
    [InlineData("light")]
    public void States_EqualTheRepoDesignMd(string variant)
    {
        var suffix = variant == "light" ? "-light" : string.Empty;
        var design = Regex.Matches(ThemeSamples.RepoDesignMd(), @"^ {2}(app-[a-z-]+): ""(#[0-9a-f]{6})""$", RegexOptions.Multiline)
            .ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value);
        var set = variant == "light" ? ThemeStates.Light : ThemeStates.Dark;

        set.Keys.Should().BeEquivalentTo([.. ThemeStates.States, ThemeStates.Directory]);
        foreach (var (token, colour) in set)
            colour.Should().Be(design[token + suffix], token + suffix);
    }

    [Theory]
    [InlineData("dark", "#0f0f10")]
    [InlineData("light", "#ffffff")]
    public void States_ReadAtThreeToOneOnTheirGround(string variant, string ground)
    {
        var set = variant == "light" ? ThemeStates.Light : ThemeStates.Dark;

        foreach (var state in ThemeStates.States)
            WcagContrast.Ratio(HexColor.Parse(set[state])!.Value, HexColor.Parse(ground)!.Value)
                .Should().BeGreaterThanOrEqualTo(WcagContrast.NonText, state);
    }
}
