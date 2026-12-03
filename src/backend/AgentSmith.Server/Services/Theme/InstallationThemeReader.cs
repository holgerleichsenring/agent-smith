using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Core.Services.Configuration.Studio;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Server.Services.Theme;

/// <summary>
/// 2026-12-03-2ab4b: the stored theme, for the two anonymous reads. A store that cannot be read says so rather than
/// answering no theme: an inactive answer would make every browser drop its cached theme during a database hiccup,
/// while an outage answer leaves the cache — or the shell's own look — in place (review of 2ab4b).
/// </summary>
public sealed class InstallationThemeReader(IConfigStore store, ILogger<InstallationThemeReader> logger)
{
    /// <summary>False when the store could not be read; <paramref name="theme"/> is null then, and when none is saved.</summary>
    public bool TryRead(out ThemeConfig? theme)
    {
        try
        {
            theme = store.GetSetting(ConfigDocTypes.Theme) as ThemeConfig;
            return true;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "The installation theme could not be read; the theme reads answer 503");
            theme = null;
            return false;
        }
    }
}
