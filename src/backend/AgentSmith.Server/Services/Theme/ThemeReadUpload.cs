using AgentSmith.Contracts.Models;

namespace AgentSmith.Server.Services.Theme;

/// <summary>2026-12-03-2ab4d: the screenshots of one theme-read upload, or the sentence that refuses it.</summary>
public sealed record ThemeReadUpload(IReadOnlyList<DialogImage> Images, string? Refusal)
{
    public static ThemeReadUpload Refused(string why) => new([], why);
}
