using System.Text.RegularExpressions;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using YamlDotNet.RepresentationModel;
using Item = AgentSmith.Contracts.Models.ConfigStudio.PocTemplateCheckItem;

namespace AgentSmith.Application.Services.Pocs.GitOps;

/// <summary>
/// 2026-12-01-ebf3c: what a deploy needs from a filled template, item by item, each ✓ or ⚠ with what breaks — the example
/// image and host in the output, replicas, the variables, the checksum, a Namespace document, the Argo Application when
/// the cluster's own app-of-apps deploys the folders, skipped files, and the two target keys a deploy refuses without.
/// </summary>
public sealed partial class PocTemplateChecklist
{
    public IReadOnlyList<Item> Check(PocTemplate template, PocRendered rendered, PocRenderInput input)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(rendered);
        ArgumentNullException.ThrowIfNull(input);
        var text = string.Join("\n---\n", rendered.Files.Select(f => f.Content));
        var docs = rendered.Files.SelectMany(f => Documents(f.Content)).ToList();
        var deployment = docs.Any(d => Is(d, "Deployment", PocManifestNames.App));
        return
        [
            Of("image", text.Contains(input.Image, StringComparison.Ordinal), "the example image is in the output",
                "the image never reaches the output, so the build never reaches the cluster"),
            Of("replicas", deployment || template.Files.Any(f => f.Text.Contains("{replicas}", StringComparison.Ordinal)),
                "replicas follow the PoC's desired state", "no {replicas} and no Deployment 'app': Stop and Start do nothing"),
            Of("host", text.Contains(input.Host, StringComparison.Ordinal), $"the host {input.Host} is in the output",
                "the host never reaches the output: the PoC is unreachable at its address"),
            Of("variables", deployment || Variables(text), "poc-config and poc-secrets reach the container",
                "poc-config or poc-secrets is not referenced, or poc-secrets is not optional: variables are missing, or a PoC without secrets never starts"),
            Of("checksum", rendered.ChecksumPlaced, "the variables checksum is placed",
                "no {variables_checksum} and no Deployment 'app': variable changes do not restart the pods"),
            Of("namespace", docs.Any(d => Is(d, "Namespace", input.Namespace)), $"a Namespace {input.Namespace} is rendered",
                $"no Namespace {input.Namespace}: the first sync of the ConfigMap and the sealed secrets fails"),
            .. Argo(input.Target, docs, input.Namespace),
            Of("skipped", template.Skipped.Count == 0, "every file is YAML",
                $"{string.Join(", ", template.Skipped)} is not YAML and is skipped at every deploy"),
            Of("domain_pattern", !string.IsNullOrWhiteSpace(input.Target.DomainPattern), "pocs.targets[].domain_pattern is set",
                "pocs.targets[].domain_pattern is empty: every deploy is refused"),
            Of("registry", input.Target.Registry is { LoginServer.Length: > 0 }, $"{PocRegistryConfig.Key} is set",
                $"{PocRegistryConfig.Key} is missing: every deploy is refused"),
        ];
    }

    private static IEnumerable<Item> Argo(PocTargetConfig target, List<YamlMappingNode> docs, string name)
    {
        if (target.Argo is not { InstallApplicationSet: false } argo) yield break;
        var app = docs.FirstOrDefault(d => Is(d, "Application", name));
        var project = app is null ? null : PocYamlTree.MapOf(app, "spec") is { } spec ? PocYamlTree.Text(spec, "project") : null;
        var ok = app is not null && (string.IsNullOrWhiteSpace(argo.Project) || project == argo.Project.Trim());
        yield return Of("argo", ok, $"an Application {name} in the expected project is rendered",
            $"no Application {name}{(string.IsNullOrWhiteSpace(argo.Project) ? "" : $" in project '{argo.Project}'")}: the rollout follow cannot find or read it");
    }

    private static bool Variables(string text) =>
        text.Contains(PocSecretNames.Config, StringComparison.Ordinal) && OptionalSecrets().IsMatch(text);

    private static Item Of(string key, bool ok, string holds, string breaks) => new(key, ok, ok ? holds : breaks);

    private static bool Is(YamlMappingNode doc, string kind, string name) =>
        PocYamlTree.Text(doc, "kind") == kind && PocYamlTree.MapOf(doc, "metadata") is { } meta && PocYamlTree.Text(meta, "name") == name;

    private static IEnumerable<YamlMappingNode> Documents(string text)
    {
        var stream = new YamlStream();
        stream.Load(new StringReader(text));
        return stream.Documents.Select(d => d.RootNode).OfType<YamlMappingNode>();
    }

    [GeneratedRegex(@"poc-secrets[""']?\s*\n(\s*[^\n]*\n){0,2}?\s*optional:\s*[""']?true", RegexOptions.IgnoreCase)]
    private static partial Regex OptionalSecrets();
}
