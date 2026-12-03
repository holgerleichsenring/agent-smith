using AgentSmith.Infrastructure.Core.Services.Configuration.Theme;
using FluentAssertions;

namespace AgentSmith.Tests.Configuration.Theme;

/// <summary>
/// 2026-12-03-2ab4b: a DESIGN.md read as a theme. The repo's own DESIGN.md is a valid theme whose two variants resolve
/// to exactly the colours globals.css ships; a theme carries one variant or both, and says what is missing.
/// </summary>
public sealed class ThemeTokensTests
{
    [Theory]
    [InlineData("dark")]
    [InlineData("light")]
    public void Read_TheRepoDesignMd_ResolvesEachVariantToGlobalsCss(string variant)
    {
        var read = ThemeTokens.Read(ThemeSamples.RepoDesignMd());

        read.Problems.Should().BeEmpty();
        var resolved = variant == "dark" ? read.Dark : read.Light;
        resolved!.Colors.Should().BeEquivalentTo(ThemeSamples.GlobalsCss(variant));
        read.FontFamily.Should().Be("Inter, system-ui, sans-serif");
        read.RadiusPx.Should().Be(12);
    }

    [Fact]
    public void Read_ADarkOnlyTheme_ResolvesTheDarkVariantAlone()
    {
        var read = ThemeTokens.Read(ThemeSamples.Design(dark: ThemeSamples.Dark()));

        read.Problems.Should().BeEmpty();
        read.Light.Should().BeNull();
        read.Dark!.Colors["app-needs"].Should().Be(ThemeStates.Dark["app-needs"]);
    }

    [Fact]
    public void Read_ALightOnlyTheme_ResolvesTheLightVariantWithTheLightStates()
    {
        var read = ThemeTokens.Read(ThemeSamples.Design(light: ThemeSamples.Light()));

        read.Problems.Should().BeEmpty();
        read.Dark.Should().BeNull();
        read.Light!.Colors["app-ground"].Should().Be("#fbfaf8");
        read.Light.Colors["app-stopped"].Should().Be(ThemeStates.Light["app-stopped"]);
        read.Light.Colors["app-directory"].Should().Be(ThemeStates.Light["app-directory"]);
    }

    [Fact]
    public void Read_APartialLightVariant_NamesItsMissingKeys()
    {
        var light = ThemeSamples.Light();
        light.Remove("app-mute");
        light.Remove("app-on-brand");

        var read = ThemeTokens.Read(ThemeSamples.Design(dark: ThemeSamples.Dark(), light: light));

        read.Problems.Should().ContainSingle().Which.Should()
            .Contain("light variant").And.Contain("app-mute-light").And.Contain("app-on-brand-light");
        read.Light.Should().BeNull();
    }

    [Theory]
    [MemberData(nameof(RequiredTokens))]
    public void Read_AMissingRequiredKey_IsNamed(string token)
    {
        var dark = ThemeSamples.Dark();
        dark.Remove(token);

        ThemeTokens.Read(ThemeSamples.Design(dark)).Problems.Should().ContainSingle().Which.Should().Contain(token);
    }

    public static TheoryData<string> RequiredTokens()
    {
        var data = new TheoryData<string>();
        foreach (var token in ThemeTokenNames.Required) data.Add(token);
        return data;
    }

    [Fact]
    public void Read_ANonHexValue_IsNamed()
    {
        var dark = ThemeSamples.Dark();
        dark["app-text"] = "white";

        ThemeTokens.Read(ThemeSamples.Design(dark)).Problems.Should().ContainSingle().Which.Should()
            .Contain("app-text").And.Contain("'white'").And.Contain("#rrggbb");
    }

    [Fact]
    public void Read_UnparseableYaml_IsOneProblem() =>
        ThemeTokens.Read("---\ncolors: [unclosed\n  app-ground: \"#000000\"\n---\n").Problems
            .Should().ContainSingle().Which.Should().Contain("not readable YAML");

    [Fact]
    public void Read_NoFrontmatter_IsOneProblem() =>
        ThemeTokens.Read("# Only prose").Problems.Should().ContainSingle().Which.Should().Contain("no frontmatter");

    [Fact]
    public void Read_NoVariantAtAll_SaysWhatAVariantNeeds() =>
        ThemeTokens.Read(ThemeSamples.Design()).Problems.Should().ContainSingle().Which.Should().Contain("carries no variant");

    [Fact]
    public void Read_AbsentOptionalKeys_AreDerived()
    {
        var colors = ThemeTokens.Read(ThemeSamples.Design(ThemeSamples.Dark())).Dark!.Colors;

        colors["app-raised"].Should().Be(HexColor.Parse("#ececec")!.Value.Mix(3, HexColor.Parse("#161618")!.Value).ToString());
        colors["app-hover"].Should().Be(HexColor.Parse("#ececec")!.Value.Mix(8, HexColor.Parse("#161618")!.Value).ToString());
        colors["app-line-strong"].Should().Be(HexColor.Parse("#ececec")!.Value.Mix(10, HexColor.Parse("#222225")!.Value).ToString());
        colors["app-faint"].Should().Be("#8c8c93");
        colors["app-bright"].Should().Be("#ececec");
        colors["app-on-bright"].Should().Be("#0f0f10");
    }

    [Fact]
    public void Read_AFontThatCouldBreakOutOfTheStyle_IsRefused() =>
        ThemeTokens.Read(ThemeSamples.Design(ThemeSamples.Dark()).Replace("name: sample",
                "typography:\n  body-sm:\n    fontFamily: \"x;}</style>\"")).Problems
            .Should().ContainSingle().Which.Should().Contain("fontFamily");
}
