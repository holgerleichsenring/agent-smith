using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Core.Services.Configuration.Theme;
using AgentSmith.Server.Extensions;
using AgentSmith.Server.Services.Theme;
using AgentSmith.Tests.Configuration.Theme;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.Server.Theme;

/// <summary>
/// 2026-12-03-2ab4b: what the anonymous theme read answers — 503 from a store that throws (review), both variants of a
/// theme that ships both, and the brand sidebar's block only with sidebar=brand.
/// </summary>
public sealed class InstallationThemeReaderTests
{
    [Fact]
    public void TryRead_AStoreThatThrows_SaysSo_AndTheThemeReadsAnswer503()
    {
        var reader = new InstallationThemeReader(ThrowingStore(), NullLogger<InstallationThemeReader>.Instance);

        reader.TryRead(out var theme).Should().BeFalse();
        theme.Should().BeNull();
        var http = new DefaultHttpContext();
        ((IStatusCodeHttpResult)ThemeEndpoints.Theme(http, reader)).StatusCode.Should().Be(StatusCodes.Status503ServiceUnavailable);
        ((IStatusCodeHttpResult)ThemeEndpoints.Logo(http, reader)).StatusCode.Should().Be(StatusCodes.Status503ServiceUnavailable);
        http.Response.Headers.ETag.Should().BeEmpty("an outage is no version of the theme");
    }

    [Fact]
    public void Compose_TheRepoDesignMd_AnswersBothVariants_WithoutABrandSidebar()
    {
        var theme = new ThemeConfig { DesignMd = ThemeSamples.RepoDesignMd(), ProductName = "Works" };

        var answer = ResolvedThemeComposer.Compose(theme);

        answer.Active.Should().BeTrue();
        answer.Variants.Keys.Should().BeEquivalentTo("dark", "light");
        answer.Variants["dark"].Colors.Should().BeEquivalentTo(ThemeSamples.GlobalsCss("dark"));
        answer.Variants["light"].BrandSidebar.Should().BeNull();
        answer.HasLogo.Should().BeFalse();
        answer.Version.Should().Be(ThemeVersion.Of(theme)).And.HaveLength(16);
    }

    [Fact]
    public void Compose_BrandSidebar_ResolvesItsBlockFromBrandAndOnBrand()
    {
        var theme = new ThemeConfig { DesignMd = ThemeSamples.Design(ThemeSamples.Dark()), Sidebar = ThemeConfig.SidebarBrand };

        var block = ResolvedThemeComposer.Compose(theme).Variants["dark"].BrandSidebar!;

        block[BrandSidebar.Side].Should().Be("#ff7a3d");
        block[BrandSidebar.Text].Should().Be("#090c12");
        block[BrandSidebar.Focus].Should().Be("#090c12");
        block[BrandSidebar.TextSoft].Should().Be("#090c12");
        block[BrandSidebar.Mute].Should().Be("#090c12");
        block[BrandSidebar.Faint].Should().Be("#090c12");
        block[BrandSidebar.Hover].Should().Be(HexColor.Parse("#090c12")!.Value.Mix(14, HexColor.Parse("#ff7a3d")!.Value).ToString());
    }

    [Fact]
    public void Version_MovesWithTheDoc_AndStaysForAnUnchangedOne()
    {
        var theme = new ThemeConfig { DesignMd = "x" };

        ThemeVersion.Of(theme).Should().Be(ThemeVersion.Of(new ThemeConfig { DesignMd = "x" }));
        ThemeVersion.Of(theme).Should().NotBe(ThemeVersion.Of(new ThemeConfig { DesignMd = "x", Logo = "AA==" }));
    }

    [Fact]
    public void Version_MovesWithTheDerivation_ForTheSameDoc()
    {
        var theme = new ThemeConfig { DesignMd = ThemeSamples.RepoDesignMd() };

        ThemeVersion.Of(theme).Should().Be(ThemeVersion.Of(theme, ThemeVersion.Derivation));
        ThemeVersion.Of(theme, "2").Should().NotBe(ThemeVersion.Of(theme, "1"));
        ResolvedThemeComposer.Compose(theme).Version.Should().Be(ThemeVersion.Of(theme, ThemeVersion.Derivation));
    }

    private static IConfigStore ThrowingStore()
    {
        var store = new Mock<IConfigStore>();
        store.Setup(s => s.GetSetting("theme")).Throws(new InvalidOperationException("database down"));
        return store.Object;
    }
}
