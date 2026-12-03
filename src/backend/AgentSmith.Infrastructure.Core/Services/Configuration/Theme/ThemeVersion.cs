using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Infrastructure.Core.Services.Configuration.Studio;

namespace AgentSmith.Infrastructure.Core.Services.Configuration.Theme;

/// <summary>
/// 2026-12-03-2ab4b: a theme's version — the first 16 hex digits of the SHA-256 over the doc as the store keeps it and
/// the <see cref="Derivation"/> that resolves it, so it moves with any change, logo included, and with a change to the
/// code that turns the doc into the answer, and stays put while neither changes. It is the theme reads' ETag.
/// </summary>
public static class ThemeVersion
{
    private const int HexDigits = 16; // not a limit: the version's width, which the ETag and the logo URL carry

    /// <summary>
    /// 2026-12-03-2ab4b (review): the version of the derivation — <see cref="ThemeTokens"/>, ThemeStates,
    /// <see cref="ThemeDerivation"/> and <see cref="BrandSidebar"/>. Bump it with any change to what they resolve from
    /// an unchanged doc, or every browser keeps answering 304 for the old answer. The build carries no version of its
    /// own to use instead.
    /// </summary>
    public const string Derivation = "1";

    public static string Of(ThemeConfig theme) => Of(theme, Derivation);

    /// <summary>The version of <paramref name="theme"/> under a given derivation version.</summary>
    public static string Of(ThemeConfig theme, string derivation)
    {
        var doc = JsonSerializer.Serialize(theme, new ConfigDocJson().Options);
        var hashed = Encoding.UTF8.GetBytes($"{derivation}\n{doc}");
        return Convert.ToHexStringLower(SHA256.HashData(hashed))[..HexDigits];
    }
}
