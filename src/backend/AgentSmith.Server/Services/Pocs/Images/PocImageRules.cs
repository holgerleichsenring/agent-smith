using AgentSmith.Infrastructure.Core.Services.Images;
using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Server.Services.Pocs.Images;

/// <summary>
/// 2026-12-01-b518c: what a PoC's picture may be — PNG, JPEG or WebP, decided from its bytes by the estate's
/// <see cref="ImageKindFromBytes"/>, never from a file name or a declared type. GIF is an image kind there but animates on
/// every card, so it is refused here; an SVG is no image kind at all (it carries script).
/// </summary>
public sealed class PocImageRules(ImageKindFromBytes kinds)
{
    private static readonly string[] Accepted = ["image/png", "image/jpeg", "image/webp"];

    /// <summary>The media type of <paramref name="bytes"/>, or the sentence that refuses them.</summary>
    public (string? MediaType, string? Refusal) Check(byte[] bytes)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        if (bytes.Length == 0) return (null, "The picture is empty; choose a PNG, JPEG or WebP image.");
        var kind = kinds.Of(bytes);
        return kind is not null && Accepted.Contains(kind)
            ? (kind, null)
            : (null, $"A PoC's picture is a PNG, JPEG or WebP image; this file is {(kind is null ? "not an image" : kind)}.");
    }

    /// <summary>The sentence for a picture over the bound.</summary>
    public static string TooLarge(int maxKb) =>
        $"The picture is larger than {maxKb} KB ({PocDisplayConfig.ImageMaxKbKey}), the bound that keeps the PoCs list light: "
        + "every card loads its picture.";
}
