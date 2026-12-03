using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Infrastructure.Core.Services.Images;

namespace AgentSmith.Infrastructure.Core.Services.Configuration.Theme;

/// <summary>
/// 2026-12-03-2ab4b: a theme's logo — its bytes decoded from base64 and its media type read from them by
/// <see cref="ImageKindFromBytes"/>, never declared. PNG, JPEG and WebP only: GIF animates on every page, and SVG is
/// no image kind at all (it carries script).
/// </summary>
public static class ThemeLogo
{
    /// <summary>The bytes and their media type, or null when the theme has no usable logo.</summary>
    public static (byte[] Bytes, string MediaType)? Of(ThemeConfig theme)
    {
        var bytes = Bytes(theme.Logo);
        var kind = bytes is null ? null : new ImageKindFromBytes().Of(bytes);
        return bytes is not null && kind is not null && Accepted(kind) ? (bytes, kind) : null;
    }

    public static IReadOnlyList<string> Problems(ThemeConfig theme)
    {
        List<string> problems = theme.LogoMaxKb is < 1 or > ThemeConfig.LogoMaxKbCeiling
            ? [$"{ThemeConfig.LogoMaxKbKey} is {theme.LogoMaxKb}; it must be between 1 and {ThemeConfig.LogoMaxKbCeiling}, because every "
               + "page load, signed in or not, fetches the logo, and the image bound of this installation is 5 MB"]
            : [];
        if (string.IsNullOrEmpty(theme.Logo)) return problems;
        var bytes = Bytes(theme.Logo);
        var kind = bytes is null ? null : new ImageKindFromBytes().Of(bytes);
        if (bytes is null) problems.Add($"{ThemeConfig.LogoKey} is not valid base64");
        else if (kind is null || !Accepted(kind))
            problems.Add($"{ThemeConfig.LogoKey} is a PNG, JPEG or WebP image; these bytes are {kind ?? "not an image"}");
        else if (bytes.Length > theme.LogoMaxKb * 1024L)
            problems.Add($"{ThemeConfig.LogoKey} is {(bytes.Length + 1023) / 1024} KB, more than {ThemeConfig.LogoMaxKbKey} "
                + $"({theme.LogoMaxKb} KB), the bound that keeps every page load light: each one fetches the logo");
        return problems;
    }

    private static bool Accepted(string kind) => kind is "image/png" or "image/jpeg" or "image/webp";

    private static byte[]? Bytes(string? base64)
    {
        if (string.IsNullOrEmpty(base64)) return null;
        var buffer = new byte[base64.Length * 3 / 4 + 3];
        return Convert.TryFromBase64String(base64, buffer, out var written) ? buffer[..written] : null;
    }
}
