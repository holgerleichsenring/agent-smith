using AgentSmith.Contracts.Pocs;
using YamlDotNet.RepresentationModel;

namespace AgentSmith.Application.Services.Pocs.GitOps;

/// <summary>
/// 2026-12-01-f674: a PoC's one deployment file — codeably's header line first, then the filled template's documents,
/// the ConfigMap poc-config and the sealed documents, every one written by <see cref="PocYamlWriter"/> (a sealed
/// provider's comment line is dropped), so equal input is equal bytes. The header is how codeably knows the file is its
/// own; the documents after the ConfigMap poc-config are the sealed ones an unchanged seal keeps.
/// </summary>
public sealed class PocDeployFile
{
    public string Header(string poc) => $"# codeably: the deployment of PoC {poc}; every GitOps commit rewrites this file";

    public string Compose(string poc, IReadOnlyList<YamlMappingNode> rendered, IReadOnlyList<YamlMappingNode> sealedDocuments)
    {
        ArgumentNullException.ThrowIfNull(rendered);
        ArgumentNullException.ThrowIfNull(sealedDocuments);
        return $"{Header(poc)}\n{PocYamlWriter.Write(rendered.Concat(sealedDocuments))}";
    }

    /// <summary>Whether <paramref name="text"/> is the file codeably writes for <paramref name="poc"/>: its first line is
    /// the header.</summary>
    public bool IsOurs(string text, string poc)
    {
        ArgumentNullException.ThrowIfNull(text);
        var end = text.IndexOf('\n');
        return (end < 0 ? text : text[..end]).TrimEnd('\r') == Header(poc);
    }

    /// <summary>The documents after the ConfigMap poc-config: the sealed documents the file holds. 2026-12-01-6f93: a file
    /// without one (the template placed {variables}) ends in them: the trailing SealedSecrets poc-secrets, which a template
    /// may not hold itself.</summary>
    public IReadOnlyList<YamlMappingNode> SealedTail(string text)
    {
        var documents = Documents(text);
        var config = documents.FindIndex(IsConfig);
        if (config >= 0) return documents[(config + 1)..];
        var start = documents.Count;
        while (start > 0 && IsSealedSecrets(documents[start - 1])) start--;
        return documents[start..];
    }

    /// <summary>The mapping documents of a YAML stream, in order.</summary>
    public List<YamlMappingNode> Documents(string text)
    {
        var stream = new YamlStream();
        stream.Load(new StringReader(text));
        return stream.Documents.Select(d => d.RootNode).OfType<YamlMappingNode>().ToList();
    }

    /// <summary>2026-12-01-6f93: whether a document is the SealedSecret poc-secrets codeably seals.</summary>
    public bool IsSealedSecrets(YamlMappingNode document) => Is(document, "SealedSecret", PocSecretNames.Secrets);

    /// <summary>Whether a document is the ConfigMap poc-config codeably generates.</summary>
    public bool IsConfig(YamlMappingNode document) => Is(document, "ConfigMap", PocSecretNames.Config);

    private static bool Is(YamlMappingNode document, string kind, string name) =>
        PocYamlTree.Text(document, "kind") == kind && PocYamlTree.MapOf(document, "metadata") is { } meta
        && PocYamlTree.Text(meta, "name") == name;
}
