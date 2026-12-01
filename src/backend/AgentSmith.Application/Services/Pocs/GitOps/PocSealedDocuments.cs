using AgentSmith.Contracts.Pocs;
using YamlDotNet.RepresentationModel;

namespace AgentSmith.Application.Services.Pocs.GitOps;

/// <summary>
/// 2026-12-01-f674: the sealed documents a PoC's file carries. A changed seal hands its files; an unchanged one keeps
/// what the branch holds (c81eb): the sealed documents of the PoC's file, or — before its first file — the needed sealed
/// files of its old folder. A needed one the branch lost is Missing, so the commit clears the fingerprint and fails.
/// <para>2026-12-01-6f93: when the template placed {sealed_variables} there is no sealed document; the ciphertexts go into
/// the placed maps (<see cref="PocSealedValues"/>), and an unchanged seal whose file holds none is Missing
/// '{sealed_variables}'.</para>
/// </summary>
public sealed class PocSealedDocuments(PocDeployFile file, PocSealedValues values)
{
    public async Task<(IReadOnlyList<YamlMappingNode> Documents, IReadOnlyList<string> Missing)> ResolveAsync(
        IPocGitOpsTree tree, PocSealResult seal, string? current, string? legacyFolder, PocPlacements placements,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(tree);
        ArgumentNullException.ThrowIfNull(seal);
        ArgumentNullException.ThrowIfNull(placements);
        if (placements.HasSealed) return ([], Placed(seal, current, placements));
        if (!seal.Unchanged) return ([.. seal.Files.SelectMany(f => file.Documents(f.Content))], []);
        if (seal.NeededFiles.Count == 0) return ([], []);
        if (current is not null)
        {
            var tail = file.SealedTail(current);
            return ([.. tail.Take(seal.NeededFiles.Count)], [.. seal.NeededFiles.Skip(tail.Count)]);
        }
        return await FromFolderAsync(tree, seal.NeededFiles, legacyFolder, ct);
    }

    /// <summary>Fills the placed maps — fresh, empty, or kept from <paramref name="current"/> — and names what is missing.</summary>
    public IReadOnlyList<string> Placed(PocSealResult seal, string? current, PocPlacements placements)
    {
        ArgumentNullException.ThrowIfNull(seal);
        ArgumentNullException.ThrowIfNull(placements);
        var none = new Dictionary<string, string>();
        IReadOnlyDictionary<string, string>? found = !seal.Unchanged
            ? values.EncryptedData(seal.Files.SelectMany(f => file.Documents(f.Content))) ?? none
            : seal.NeededFiles.Count == 0 ? none : current is null ? null : values.Kept(current, placements);
        if (found is null) return [PocPlaceholders.SealedVariables];
        values.Place(placements, found);
        return [];
    }

    private async Task<(IReadOnlyList<YamlMappingNode>, IReadOnlyList<string>)> FromFolderAsync(
        IPocGitOpsTree tree, IReadOnlyList<string> needed, string? folder, CancellationToken ct)
    {
        if (folder is null) return ([], needed);
        var documents = new List<YamlMappingNode>();
        var missing = new List<string>();
        foreach (var name in needed)
        {
            if (await tree.TryReadFileAsync($"{folder}/{name}", ct) is { } text) documents.AddRange(file.Documents(text));
            else missing.Add(name);
        }
        return (documents, missing);
    }
}
