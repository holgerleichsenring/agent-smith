using AgentSmith.Infrastructure.Core.Services.Configuration.Theme;
using FluentAssertions;

namespace AgentSmith.Tests.Configuration.Theme;

/// <summary>2026-12-03-2ab4b: the WCAG 2.1 ratio against the standard's own reference values, and the srgb mix.</summary>
public sealed class WcagContrastTests
{
    [Theory]
    [InlineData("#000000", "#ffffff", "21:1")]
    [InlineData("#777777", "#777777", "1:1")]
    [InlineData("#777777", "#ffffff", "4.48:1")]
    public void Ratio_ReferencePairs_FormatAsTheStandardSaysThem(string fore, string back, string expected) =>
        WcagContrast.Format(WcagContrast.Ratio(HexColor.Parse(fore)!.Value, HexColor.Parse(back)!.Value)).Should().Be(expected);

    [Fact]
    public void Ratio_IsSymmetric() =>
        WcagContrast.Ratio(HexColor.Parse("#ffffff")!.Value, HexColor.Parse("#777777")!.Value)
            .Should().BeApproximately(WcagContrast.Ratio(HexColor.Parse("#777777")!.Value, HexColor.Parse("#ffffff")!.Value), 1e-9);

    [Fact]
    public void Mix_IsTheBrowsersSrgbColorMix() =>
        HexColor.Parse("#ffffff")!.Value.Mix(50, HexColor.Parse("#000000")!.Value).ToString().Should().Be("#808080");

    [Theory]
    [InlineData("#ABCDEF", "#abcdef")]
    [InlineData("#fff", null)]
    [InlineData("red", null)]
    [InlineData(null, null)]
    public void Parse_AcceptsRrggbbOnly(string? text, string? expected) =>
        HexColor.Parse(text)?.ToString().Should().Be(expected);
}
