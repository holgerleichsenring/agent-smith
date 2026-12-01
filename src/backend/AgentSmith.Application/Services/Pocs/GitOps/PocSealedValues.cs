using YamlDotNet.RepresentationModel;

namespace AgentSmith.Application.Services.Pocs.GitOps;

/// <summary>
/// 2026-12-01-6f93: the ciphertexts {sealed_variables} becomes. A SealedSecret's encryptedData values are what
/// kubeseal --raw prints, so a changed seal hands those of its poc-secrets document; an unchanged one keeps what the
/// PoC's file holds — the map at the same place (document kind and name, then the path), else the encryptedData of the
/// poc-secrets document its sealed tail holds — so a redeploy with unchanged variables writes the same bytes.
/// </summary>
public sealed class PocSealedValues(PocDeployFile file)
{
    /// <summary>The encryptedData of the SealedSecret poc-secrets among <paramref name="documents"/>, or null.</summary>
    public IReadOnlyDictionary<string, string>? EncryptedData(IEnumerable<YamlMappingNode> documents)
    {
        ArgumentNullException.ThrowIfNull(documents);
        return documents.FirstOrDefault(file.IsSealedSecrets) is { } sealedSecret
            && PocYamlTree.MapOf(sealedSecret, "spec", "encryptedData") is { } data ? Entries(data) : null;
    }

    /// <summary>What an unchanged seal keeps from the PoC's file <paramref name="current"/>; null when it holds none.</summary>
    public IReadOnlyDictionary<string, string>? Kept(string current, PocPlacements placements)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(placements);
        var documents = file.Documents(current);
        var placed = placements.Sealed.Select(p => At(documents, p)).FirstOrDefault(v => v is { Count: > 0 });
        return placed ?? (EncryptedData(file.SealedTail(current)) is { Count: > 0 } tail ? tail : null);
    }

    /// <summary>The map <paramref name="placement"/> names in <paramref name="documents"/>, or null.</summary>
    public IReadOnlyDictionary<string, string>? At(IReadOnlyList<YamlMappingNode> documents, PocSealedPlacement placement)
    {
        ArgumentNullException.ThrowIfNull(documents);
        ArgumentNullException.ThrowIfNull(placement);
        YamlNode? node = documents.FirstOrDefault(d => PocYamlTree.Text(d, "kind") == placement.Kind
            && (PocYamlTree.MapOf(d, "metadata") is { } meta ? PocYamlTree.Text(meta, "name") : null) == placement.Name);
        foreach (var step in placement.Path) node = Step(node, step);
        return node is YamlMappingNode map ? Entries(map) : null;
    }

    /// <summary>Fills every {sealed_variables} map with <paramref name="values"/>.</summary>
    public void Place(PocPlacements placements, IReadOnlyDictionary<string, string> values)
    {
        ArgumentNullException.ThrowIfNull(placements);
        ArgumentNullException.ThrowIfNull(values);
        foreach (var placement in placements.Sealed) PocFlowMap.Fill(placement.Map, values);
    }

    private static YamlNode? Step(YamlNode? node, PocYamlStep step) => node switch
    {
        YamlMappingNode map when step.Key is not null => PocYamlTree.Get(map, step.Key),
        YamlSequenceNode list when step.Key is null && step.Index < list.Children.Count => list.Children[step.Index],
        _ => null,
    };

    private static Dictionary<string, string>? Entries(YamlMappingNode map)
    {
        var entries = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (key, value) in map.Children)
        {
            if (key is not YamlScalarNode { Value: { } name } || value is not YamlScalarNode { Value: { } text }) return null;
            entries[name] = text;
        }
        return entries;
    }
}
