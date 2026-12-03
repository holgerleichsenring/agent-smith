using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Core.Services.Configuration.Studio;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Server.Services.Theme;

/// <summary>
/// 2026-12-03-2ab4b: the stored theme, for the two anonymous reads. A store that cannot be read answers no theme: the
/// shell then renders as it ships, which is what a sign-in page in front of a broken database should look like.
/// </summary>
public sealed class InstallationThemeReader(IConfigStore store, ILogger<InstallationThemeReader> logger)
{
    public ThemeConfig? Current()
    {
        try
        {
            return store.GetSetting(ConfigDocTypes.Theme) as ThemeConfig;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "The installation theme could not be read; the dashboard shows its own look");
            return null;
        }
    }
}
