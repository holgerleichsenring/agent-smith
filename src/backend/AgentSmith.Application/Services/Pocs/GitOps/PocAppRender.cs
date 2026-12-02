using AgentSmith.Contracts.Pocs;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace AgentSmith.Application.Services.Pocs.GitOps;

/// <summary>
/// 2026-11-23-c81eb: renders a PoC's deploy folder from the app template — placeholders filled, each file parsed as a
/// YAML stream (one resource per document, kept in file order), string fields quoted, configmap.yaml generated. Every
/// file is written in one stable serialisation, so equal input renders equal bytes.
/// <para>2026-11-30-c7d6: the template is filled, not checked — any YAML the target's tooling deploys (an Argo
/// Application over a chart, plain manifests). The typed setters run only on what exists: a Deployment 'app' and an
/// Ingress 'app' (its host only, 2026-12-01-ebf3c) get the fields codeably owns; neither is required, and nothing checks
/// hardening, placement, routing, a NetworkPolicy or a ResourceQuota.</para>
/// <para>2026-12-01-f674: the render is the documents of the PoC's one file — every template document, then the ConfigMap
/// poc-config (<see cref="PocDeployFile"/> composes it with the sealed documents). A template document ConfigMap
/// poc-config is refused: codeably generates it, and the sealed documents follow it in the file.</para>
/// <para>2026-12-01-6f93: {variables} and {sealed_variables} are placed (<see cref="PocVariablePlacer"/>); a placed
/// {variables} leaves the ConfigMap poc-config out. A template document SealedSecret poc-secrets is refused too, so the
/// sealed documents at the file's end are always codeably's.</para>
/// </summary>
public sealed class PocAppRender(
    PocDeploymentFields deployment, PocIngressFields ingress, PocConfigMapRender configMap, PocDeployFile file, PocVariablePlacer placer)
{
    public (PocRendered? Rendered, string? Refusal) Render(PocTemplate template, PocRenderInput input)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(input);
        var (files, unreadable) = Parse(template, input);
        if (files is null) return (null, unreadable);
        if (Taken(files) is { } taken) return (null, taken);
        var (placements, misplaced) = placer.Place(files, input.Plain, input.Seal.HasSecrets);
        if (placements is null) return (null, misplaced);
        var (setDeployment, refused) = Owned(files, input, placements);
        if (refused is not null) return (null, refused);
        if (!placements.Variables) files.Add(configMap.Render(input.Namespace, input.Plain));
        foreach (var document in files.SelectMany(f => f.Documents)) PocStringFields.Requote(document);
        var placed = setDeployment || template.Files.Any(f => f.Text.Contains(PocPlaceholders.Checksum, StringComparison.Ordinal));
        return (new PocRendered([.. files.SelectMany(f => f.Documents)], placed, placements), null);
    }

    private string? Taken(List<PocManifestFile> files)
    {
        if (files.FirstOrDefault(f => f.Documents.Any(file.IsConfig)) is { } config)
            return $"the app template's {config.Name} holds a ConfigMap {PocSecretNames.Config}, which codeably generates into the PoC's file; rename it";
        return files.FirstOrDefault(f => f.Documents.Any(file.IsSealedSecrets)) is { } secrets
            ? $"the app template's {secrets.Name} holds a SealedSecret {PocSecretNames.Secrets}, which codeably seals into the PoC's file; rename it"
            : null;
    }

    private static (List<PocManifestFile>?, string?) Parse(PocTemplate template, PocRenderInput input)
    {
        var files = new List<PocManifestFile>();
        foreach (var file in template.Files)
        {
            var stream = new YamlStream();
            try { stream.Load(new StringReader(PocPlaceholders.Fill(file.Text, input))); }
            catch (YamlException ex) { return (null, $"the app template's {file.Name} is not readable YAML ({ex.Start}: {ex.Message})"); }
            var roots = stream.Documents.Select(d => d.RootNode).Where(r => r is not YamlScalarNode { Value: null or "" }).ToList();
            if (roots.FirstOrDefault(r => r is not YamlMappingNode) is not null)
                return (null, $"the app template's {file.Name} holds a document that is not one resource (a mapping)");
            files.Add(new PocManifestFile(file.Name, roots.Cast<YamlMappingNode>().ToList()));
        }
        return (files, null);
    }

    /// <summary>Sets the Deployment and the Ingress 'app' where the template holds them; whether the Deployment was set,
    /// or why one cannot carry the fields.</summary>
    private (bool Deployment, string? Refusal) Owned(List<PocManifestFile> files, PocRenderInput input, PocPlacements placements)
    {
        var deploy = Find(files, "Deployment");
        if (deploy is { } d && deployment.Apply(d.Document, input, placements) is { } badDeployment) return (false, $"{d.File}: {badDeployment}");
        if (Find(files, "Ingress") is { } route && ingress.Apply(route.Document, input) is { } badIngress)
            return (false, $"{route.File}: {badIngress}");
        return (deploy is not null, null);
    }

    private static (string File, YamlMappingNode Document)? Find(List<PocManifestFile> files, string kind) =>
        files.Select(f => (f.Name, Document: f.Find(kind, PocManifestNames.App))).FirstOrDefault(f => f.Document is not null)
            is { Document: { } document } found ? (found.Name, document) : null;
}
