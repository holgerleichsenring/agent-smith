using AgentSmith.Contracts.Models.Configuration;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace AgentSmith.Infrastructure.Core.Services.Configuration.Theme;

/// <summary>
/// 2026-12-03-2ab4b: DESIGN.md's frontmatter — the YAML between the opening <c>---</c> line and the next one — read
/// into a <see cref="ThemeSource"/>, or the one sentence that says why it cannot be.
/// </summary>
public static class ThemeFrontmatter
{
    private const string Fence = "---";

    public static (ThemeSource? Source, string? Problem) Read(string designMd)
    {
        var lines = designMd.Replace("\r\n", "\n").Split('\n');
        var close = lines.Length > 0 && lines[0].TrimEnd() == Fence
            ? Array.FindIndex(lines, 1, line => line.TrimEnd() == Fence) : -1;
        if (close < 0)
            return (null, $"{ThemeConfig.DesignMdKey} has no frontmatter: the theme's colours are read from a YAML block "
                + "between two '---' lines at the top of DESIGN.md");
        try
        {
            return (Source(Root(string.Join('\n', lines[1..close]))), null);
        }
        catch (YamlException ex)
        {
            return (null, $"{ThemeConfig.DesignMdKey}: the frontmatter is not readable YAML ({ex.Message})");
        }
    }

    private static YamlMappingNode Root(string yaml)
    {
        var stream = new YamlStream();
        stream.Load(new StringReader(yaml));
        return stream.Documents.FirstOrDefault()?.RootNode as YamlMappingNode ?? new YamlMappingNode();
    }

    private static ThemeSource Source(YamlMappingNode root)
    {
        var colors = Child(root, "colors")?.Children
            .Where(pair => pair.Key is YamlScalarNode)
            .ToDictionary(pair => ((YamlScalarNode)pair.Key).Value ?? string.Empty,
                pair => (pair.Value as YamlScalarNode)?.Value ?? string.Empty, StringComparer.Ordinal);
        var font = Child(Child(root, "typography"), "body-sm");
        return new ThemeSource(colors ?? [], Scalar(font, "fontFamily"), Scalar(Child(root, "rounded"), "md"));
    }

    private static YamlMappingNode? Child(YamlMappingNode? node, string key) =>
        node is not null && node.Children.TryGetValue(new YamlScalarNode(key), out var child) ? child as YamlMappingNode : null;

    private static string? Scalar(YamlMappingNode? node, string key) =>
        node is not null && node.Children.TryGetValue(new YamlScalarNode(key), out var child) ? (child as YamlScalarNode)?.Value : null;
}
