using AgentSmith.Infrastructure.Core.Services.Images;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Server.Services.Pocs.Images;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.Images;

/// <summary>2026-12-01-b518c: a PoC's picture is PNG, JPEG or WebP by its bytes; GIF, SVG text and an empty body are refused;
/// pocs.display.image_max_kb is bounded and named.</summary>
public sealed class PocImageRulesTests
{
    internal static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];
    private static readonly PocImageRules Rules = new(new ImageKindFromBytes());

    [Fact]
    public void Check_PngJpegWebp_Accepted_FromTheirBytes()
    {
        Rules.Check(Png).MediaType.Should().Be("image/png");
        Rules.Check([0xFF, 0xD8, 0xFF, 0xE0, 0]).MediaType.Should().Be("image/jpeg");
        Rules.Check([.. "RIFF"u8, 0, 0, 0, 0, .. "WEBP"u8, 1]).MediaType.Should().Be("image/webp");
    }

    [Fact]
    public void Check_GifSvgAndEmpty_Refused()
    {
        Rules.Check([.. "GIF89a"u8, 1]).Refusal.Should().Contain("image/gif");
        Rules.Check("<svg xmlns='http://www.w3.org/2000/svg'/>"u8.ToArray()).Refusal.Should().Contain("not an image");
        Rules.Check([]).Refusal.Should().Contain("empty");
        PocImageRules.TooLarge(512).Should().Contain("512 KB").And.Contain(PocDisplayConfig.ImageMaxKbKey);
    }

    [Fact]
    public void DisplayProblems_ZeroAndOverTheImageBound_Refused_NamingTheKey()
    {
        new PocDisplayConfig().Problems().Should().BeEmpty();
        new PocDisplayConfig { ImageMaxKb = 0 }.Problems().Should().ContainSingle().Which.Should().Contain(PocDisplayConfig.ImageMaxKbKey);
        new PocDisplayConfig { ImageMaxKb = 5121 }.Problems().Should().ContainSingle().Which.Should().Contain("5120");
        new PocsConfig { Display = new() { ImageMaxKb = 0 } }.Problems().Should().Contain(p => p.Contains(PocDisplayConfig.ImageMaxKbKey));
    }
}
