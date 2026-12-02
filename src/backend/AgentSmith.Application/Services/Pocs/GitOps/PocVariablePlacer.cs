using AgentSmith.Contracts.Pocs;
using YamlDotNet.Core.Events;
using YamlDotNet.RepresentationModel;

namespace AgentSmith.Application.Services.Pocs.GitOps;

/// <summary>
/// 2026-12-01-6f93: turns the sentinels <see cref="PocPlaceholders"/> left for {variables} and {sealed_variables} into
/// flow mappings — the plain variables at once, the sealed ones as empty maps the plan fills
/// (<see cref="PocSealedValues"/>). Only a whole value places one: a mapping value or sequence item that is exactly the
/// placeholder, quoted or not. Inside a longer value or as a key it is refused, because a map cannot stand in a string.
/// <para>2026-12-02-a44d: with nothing to place — {variables} and no plain variable, {sealed_variables} and no secret
/// variable — the value of a key in a block mapping (a line 'configMap: {variables}') is removed with its key, because a
/// chart schema may refuse an empty map. A removed {variables} still counts as placed; a sequence item or a flow mapping
/// value stays an empty map.</para>
/// </summary>
public sealed class PocVariablePlacer
{
    public (PocPlacements? Placements, string? Refusal) Place(
        IReadOnlyList<PocManifestFile> files, IReadOnlyList<PocPlainVariable> plain, bool hasSecrets)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(plain);
        var (variables, placed) = (false, new List<PocSealedPlacement>());
        foreach (var file in files)
            foreach (var document in file.Documents)
            {
                var spots = new List<PocPlaceholderSpot>();
                if (Find(document, [], spots) is { } misused) return (null, Refused(file.Name, misused));
                foreach (var spot in spots)
                {
                    var variablesSpot = spot.Sentinel == PocPlaceholders.VariablesSentinel;
                    if (Dropped(spot, variablesSpot ? plain.Count > 0 : hasSecrets))
                    {
                        variables |= variablesSpot;
                        continue;
                    }
                    var map = PocFlowMap.Empty();
                    Replace(spot, map);
                    if (variablesSpot) variables = Fill(map, plain);
                    else placed.Add(new PocSealedPlacement(map, Kind(document), Name(document), spot.Path));
                }
            }
        return (new PocPlacements(variables, placed), null);
    }

    /// <summary>Removes a block-mapping key whose value has nothing to place; whether it did.</summary>
    private static bool Dropped(PocPlaceholderSpot spot, bool anything)
    {
        if (anything || spot.Parent is not YamlMappingNode { Style: not MappingStyle.Flow } parent || spot.Key is null) return false;
        return parent.Children.Remove(spot.Key);
    }

    private static bool Fill(YamlMappingNode map, IReadOnlyList<PocPlainVariable> plain)
    {
        PocFlowMap.Fill(map, plain.Select(v => KeyValuePair.Create(v.Name, v.Value)));
        return true;
    }

    /// <summary>Collects every whole-value sentinel below <paramref name="node"/>; the misused placeholder, or null.</summary>
    private static string? Find(YamlNode node, IReadOnlyList<PocYamlStep> path, List<PocPlaceholderSpot> spots)
    {
        if (node is YamlSequenceNode list)
        {
            for (var i = 0; i < list.Children.Count; i++)
                if (Visit(list.Children[i], list, null, i, [.. path, new PocYamlStep(null, i)], spots) is { } bad) return bad;
            return null;
        }
        if (node is not YamlMappingNode map) return null;
        foreach (var (key, value) in map.Children)
        {
            var name = (key as YamlScalarNode)?.Value ?? string.Empty;
            if (Sentinel(name) is { } asKey) return asKey;
            if (Visit(value, map, key, -1, [.. path, new PocYamlStep(name, -1)], spots) is { } bad) return bad;
        }
        return null;
    }

    private static string? Visit(
        YamlNode value, YamlNode parent, YamlNode? key, int index, IReadOnlyList<PocYamlStep> path, List<PocPlaceholderSpot> spots)
    {
        if (value is not YamlScalarNode { Value: { } text }) return Find(value, path, spots);
        if (text is PocPlaceholders.VariablesSentinel or PocPlaceholders.SealedSentinel)
            spots.Add(new PocPlaceholderSpot(parent, key, index, text, path));
        else if (Sentinel(text) is { } inside) return inside;
        return null;
    }

    private static void Replace(PocPlaceholderSpot spot, YamlMappingNode map)
    {
        if (spot.Parent is YamlMappingNode parent && spot.Key is not null) parent.Children[spot.Key] = map;
        else if (spot.Parent is YamlSequenceNode list) list.Children[spot.Index] = map;
    }

    private static string? Sentinel(string text) =>
        text.Contains(PocPlaceholders.SealedSentinel, StringComparison.Ordinal) ? PocPlaceholders.SealedSentinel
        : text.Contains(PocPlaceholders.VariablesSentinel, StringComparison.Ordinal) ? PocPlaceholders.VariablesSentinel : null;

    private static string Refused(string file, string sentinel) =>
        $"the app template's {file} uses {(sentinel == PocPlaceholders.SealedSentinel ? PocPlaceholders.SealedVariables : PocPlaceholders.Variables)} "
        + "inside a value or as a key; it may only stand as a whole value, for example 'configMap: {variables}'";

    private static string? Kind(YamlMappingNode document) => PocYamlTree.Text(document, "kind");

    private static string? Name(YamlMappingNode document) =>
        PocYamlTree.MapOf(document, "metadata") is { } meta ? PocYamlTree.Text(meta, "name") : null;
}
