using System.Text.RegularExpressions;

namespace AgentSmith.Server.Services.Catalog;

/// <summary>
/// 2026-11-29-2615: where a client skill lives in a catalog — skills/_clients/{name}, a skill an agent connected over
/// MCP loads (codeably-operator). The loader never reads it, so it is found by its path; the name comes off the route
/// and becomes a path, so only a skill directory's own shape is looked up.
/// </summary>
internal static partial class CatalogClientSkill
{
    internal static string? Directory(string catalogRoot, string name) =>
        SkillName().IsMatch(name) ? Path.Combine(catalogRoot, "skills", "_clients", name) : null;

    [GeneratedRegex(@"\A[a-z0-9]+(-[a-z0-9]+)*\z")]
    private static partial Regex SkillName();
}
