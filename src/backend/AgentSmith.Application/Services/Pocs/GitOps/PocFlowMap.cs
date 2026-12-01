using YamlDotNet.Core;
using YamlDotNet.Core.Events;
using YamlDotNet.RepresentationModel;

namespace AgentSmith.Application.Services.Pocs.GitOps;

/// <summary>2026-12-01-6f93: the flow mapping {variables} and {sealed_variables} become — every key and value
/// double-quoted (escaped by the writer), in name order, so any value is safe and equal entries are equal bytes;
/// {} when there are none.</summary>
public static class PocFlowMap
{
    public static YamlMappingNode Empty() => new() { Style = MappingStyle.Flow };

    public static YamlMappingNode Fill(YamlMappingNode map, IEnumerable<KeyValuePair<string, string>> entries)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(entries);
        map.Children.Clear();
        foreach (var (key, value) in entries.OrderBy(e => e.Key, StringComparer.Ordinal))
            map.Add(Quoted(key), Quoted(value));
        return map;
    }

    private static YamlScalarNode Quoted(string text) => new(text) { Style = ScalarStyle.DoubleQuoted };
}
