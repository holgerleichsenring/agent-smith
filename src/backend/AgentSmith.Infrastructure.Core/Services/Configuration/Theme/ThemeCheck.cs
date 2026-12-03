using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;

namespace AgentSmith.Infrastructure.Core.Services.Configuration.Theme;

/// <summary>
/// 2026-12-03-2ab4b: <see cref="IThemeCheck"/> over <see cref="ThemeRule"/> — the tokens and the contrast of a
/// DESIGN.md with the neutral sidebar, so a drafted theme (2026-12-03-2ab4d) is judged by the rule a save runs.
/// </summary>
public sealed class ThemeCheck : IThemeCheck
{
    public IReadOnlyList<string> Problems(string designMd) =>
        ThemeRule.DesignProblems(designMd ?? string.Empty, ThemeConfig.SidebarNeutral);
}
