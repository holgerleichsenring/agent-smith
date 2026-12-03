using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Infrastructure.Core.Services.Configuration.Studio;

namespace AgentSmith.Infrastructure.Core.Services.Configuration.Theme;

/// <summary>
/// 2026-12-03-2ab4b: a theme's version — the first 16 hex digits of the SHA-256 over the doc as the store keeps it, so
/// it moves with any change, logo included, and stays put while nothing changes. It is the theme reads' ETag.
/// </summary>
public static class ThemeVersion
{
    private const int HexDigits = 16; // not a limit: the version's width, which the ETag and the logo URL carry

    public static string Of(ThemeConfig theme)
    {
        var doc = JsonSerializer.Serialize(theme, new ConfigDocJson().Options);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(doc)))[..HexDigits];
    }
}
