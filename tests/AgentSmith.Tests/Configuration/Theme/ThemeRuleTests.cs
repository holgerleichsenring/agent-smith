using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Infrastructure.Core.Services.Configuration.Theme;
using FluentAssertions;

namespace AgentSmith.Tests.Configuration.Theme;

/// <summary>
/// 2026-12-03-2ab4b: the one theme rule — legibility per pair, the brand sidebar's block, the logo's kind and bound,
/// and logo_max_kb's range. Each problem names the keys, the colours and the ratio.
/// </summary>
public sealed class ThemeRuleTests
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0];

    private static ThemeConfig Theme(Dictionary<string, string>? dark = null, string sidebar = ThemeConfig.SidebarNeutral) =>
        new() { DesignMd = ThemeSamples.Design(dark ?? ThemeSamples.Dark()), Sidebar = sidebar };

    [Fact]
    public void Problems_TheRepoDesignMd_IsALegibleTheme() =>
        ThemeRule.Problems(new ThemeConfig { DesignMd = ThemeSamples.RepoDesignMd() }).Should().BeEmpty();

    // 2026-12-04-d25c: a variant is the side its name says.
    [Fact]
    public void Problems_ALightUiInTheDarkKeys_IsNamedOnce_WithTheLightKeys()
    {
        var problems = ThemeRule.Problems(new ThemeConfig { DesignMd = ThemeSamples.Design(dark: ThemeSamples.Light()) });

        problems.Should().ContainSingle(p => p.Contains("(dark): app-ground #fbfaf8 is lighter than app-text #1c1b19"))
            .Which.Should().Contain("a light UI").And.Contain("app-ground-light");
    }

    [Fact]
    public void Problems_ADarkUiInTheLightKeys_IsNamedOnce_WithTheDarkKeys()
    {
        var problems = ThemeRule.Problems(new ThemeConfig { DesignMd = ThemeSamples.Design(light: ThemeSamples.Dark()) });

        problems.Should().ContainSingle(p => p.Contains("(light): app-ground-light #0f0f10 is darker than app-text-light #ececec"))
            .Which.Should().Contain("a dark UI");
    }

    [Fact]
    public void Problems_NoTheme_IsNoProblem() => ThemeRule.Problems(new ThemeConfig()).Should().BeEmpty();

    [Theory]
    [InlineData("app-text", "#2a2a2a", "app-ground", "")]
    [InlineData("app-on-brand", "#ff9a6d", "app-brand", "")]
    [InlineData("app-text-soft", "#3a3a3a", "app-side", "")]
    [InlineData("app-brand", "#4a3020", "app-ground", "#ffffff")]
    public void Problems_EachIllegiblePair_FailsAlone_NamingKeysColoursAndRatio(string token, string colour, string back, string onBrand)
    {
        var dark = ThemeSamples.Dark();
        dark[token] = colour;
        if (onBrand.Length > 0) dark["app-on-brand"] = onBrand;

        var problem = ThemeRule.Problems(Theme(dark)).Should().ContainSingle().Which;

        problem.Should().Contain($"{token} {colour}").And.Contain($"on {back} {dark[back]}").And.MatchRegex(@"is \d+(\.\d+)?:1");
    }

    [Fact]
    public void Problems_MutedTextTooFaint_FailsOnThePanelAndTheSidebar()
    {
        var dark = ThemeSamples.Dark();
        dark["app-mute"] = "#3a3a3a";

        ThemeRule.Problems(Theme(dark)).Should().HaveCount(2).And.Contain(p => p.Contains("on app-panel #161618"))
            .And.Contain(p => p.Contains("on app-side #131314"));
    }

    [Fact]
    public void Problems_TextOnAWhiteGround_NamesBothKeysAndTheRatio()
    {
        var light = ThemeSamples.Light();
        light["app-ground"] = "#ffffff";
        light["app-text"] = "#777777";

        ThemeRule.Problems(new ThemeConfig { DesignMd = ThemeSamples.Design(light: light) }).Should()
            .Contain(p => p.Contains("app-text-light #777777 on app-ground-light #ffffff is 4.48:1"));
    }

    [Fact]
    public void Problems_AStateOnAMidGround_FailsAtThreeToOne()
    {
        var dark = ThemeSamples.Dark();
        dark["app-ground"] = "#8a8a8a";

        ThemeRule.Problems(Theme(dark)).Should().Contain(p => p.Contains("app-needs") && p.Contains("at least 3:1"));
    }

    [Fact]
    public void Problems_BrandSidebar_ChecksOnBrandOnBrand_Once()
    {
        var dark = ThemeSamples.Dark();
        (dark["app-brand"], dark["app-on-brand"]) = ("#ffd400", "#ffffff");

        var problems = ThemeRule.Problems(Theme(dark, ThemeConfig.SidebarBrand));

        problems.Should().ContainSingle(p => p.Contains("on app-brand #ffd400"))
            .Which.Should().Contain("app-on-brand #ffffff on app-brand #ffd400");
    }

    [Fact]
    public void Problems_TheRepoLightVariant_WithTheBrandSidebar_IsLegible()
    {
        // 2026-12-03-2ab4c: #ffffff on #c84a12 is 4.73:1 — any mix of the on-brand toward the brand fell below 4.5.
        var theme = new ThemeConfig { DesignMd = ThemeSamples.Design(light: ThemeSamples.Light()), Sidebar = ThemeConfig.SidebarBrand };

        ThemeRule.Problems(theme).Should().BeEmpty();
    }

    [Fact]
    public void Problems_TheRepoDesignMd_WithTheBrandSidebar_IsLegible() =>
        ThemeRule.Problems(new ThemeConfig { DesignMd = ThemeSamples.RepoDesignMd(), Sidebar = ThemeConfig.SidebarBrand })
            .Should().BeEmpty();

    [Fact]
    public void Problems_BrandSidebar_DoesNotJudgeTheNeutralSidebar()
    {
        var dark = ThemeSamples.Dark();
        dark["app-text-soft"] = "#2a2a2a";

        ThemeRule.Problems(Theme(dark, ThemeConfig.SidebarBrand)).Should().NotContain(p => p.Contains("on app-side"));
    }

    [Fact]
    public void Problems_ALogoOverTheBound_NamesTheKey()
    {
        var logo = Convert.ToBase64String([.. Png, .. new byte[2048]]);

        ThemeRule.Problems(new ThemeConfig { Logo = logo, LogoMaxKb = 1 }).Should().ContainSingle()
            .Which.Should().Contain(ThemeConfig.LogoMaxKbKey).And.Contain("3 KB");
    }

    [Fact]
    public void Problems_GifBytes_AreRefused() =>
        ThemeRule.Problems(new ThemeConfig { Logo = Convert.ToBase64String("GIF89a\0\0\0\0"u8.ToArray()) })
            .Should().ContainSingle().Which.Should().Contain("image/gif");

    [Fact]
    public void Problems_BadBase64_IsRefused() =>
        ThemeRule.Problems(new ThemeConfig { Logo = "not base64!" }).Should().ContainSingle().Which.Should().Contain("base64");

    [Theory]
    [InlineData(0)]
    [InlineData(6000)]
    public void Problems_LogoMaxKbOutOfRange_IsRefused(int maxKb) =>
        ThemeRule.Problems(new ThemeConfig { LogoMaxKb = maxKb }).Should().ContainSingle()
            .Which.Should().Contain($"{ThemeConfig.LogoMaxKbKey} is {maxKb}").And.Contain("5120");

    [Fact]
    public void Problems_AnUnknownSidebar_IsRefused() =>
        ThemeRule.Problems(new ThemeConfig { Sidebar = "loud" }).Should().ContainSingle().Which.Should().Contain(ThemeConfig.SidebarKey);

    [Fact]
    public void ThemeCheck_JudgesTheDesignMdAlone()
    {
        var dark = ThemeSamples.Dark();
        dark["app-text"] = "#2a2a2a";

        new ThemeCheck().Problems(ThemeSamples.Design(dark)).Should().ContainSingle().Which.Should().Contain("app-text");
        new ThemeCheck().Problems(ThemeSamples.RepoDesignMd()).Should().BeEmpty();
    }
}
