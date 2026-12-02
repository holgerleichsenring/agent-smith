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
/// 2026-12-01-f674: it checks the PoC's composed file; the Argo item applies whenever argo is set, because the follow
/// reads the Application poc-&lt;name&gt; the file must hold. 2026-12-01-6f93: the variables item is
/// <see cref="PocVariablesReach"/>; a template that places {sealed_variables} adds the secrets_scope item.
/// 2026-12-01-2e9e: a template folder in the deploy root adds the sync_scope warning (<see cref="PocTemplateSyncScope"/>).
/// </summary>
public sealed class PocTemplateChecklist(PocVariablesReach reach, PocSealedScope scope)
{
    public IReadOnlyList<Item> Check(PocTemplate template, PocRendered rendered, PocRenderInput input, string text)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(rendered);
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(text);
        var docs = rendered.Documents.ToList();
        var deployment = docs.Any(d => Is(d, "Deployment", PocManifestNames.App));
        return
        [
            Of("image", text.Contains(input.Image, StringComparison.Ordinal), "the example image is in the output",
                "the image never reaches the output, so the build never reaches the cluster"),
            Of("replicas", deployment || template.Files.Any(f => f.Text.Contains("{replicas}", StringComparison.Ordinal)),
                "replicas follow the PoC's desired state", "no {replicas} and no Deployment 'app': Stop and Start do nothing"),
            Of("host", text.Contains(input.Host, StringComparison.Ordinal), $"the host {input.Host} is in the output",
                "the host never reaches the output: the PoC is unreachable at its address"),
            reach.Check(template, rendered.Placements, deployment),
            .. Scope(input.Target, rendered.Placements),
            Of("checksum", rendered.ChecksumPlaced, "the variables checksum is placed",
                "no {variables_checksum} and no Deployment 'app': variable changes do not restart the pods"),
            Of("namespace", docs.Any(d => Is(d, "Namespace", input.Namespace)), $"a Namespace {input.Namespace} is rendered",
                $"no Namespace {input.Namespace}: the first sync of the ConfigMap and the sealed secrets fails"),
            .. Argo(input.Target, docs, input.Namespace),
            .. SyncScope(input.Target),
            .. DnsNames(docs),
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
        if (target.Argo is not { IsConnected: true } argo) yield break; // 2026-12-02-d5ff: only a connected Argo CD reads it
        var app = docs.FirstOrDefault(d => Is(d, "Application", name));
        var project = app is null ? null : PocYamlTree.MapOf(app, "spec") is { } spec ? PocYamlTree.Text(spec, "project") : null;
        var ok = app is not null && (string.IsNullOrWhiteSpace(argo.Project) || project == argo.Project.Trim());
        yield return Of("argo", ok, $"an Application {name} in the expected project is rendered",
            $"no Application {name}{(string.IsNullOrWhiteSpace(argo.Project) ? "" : $" in project '{argo.Project}'")}: the rollout follow cannot find or read it");
    }

    // 2026-12-01-2e9e: only present when it warns — a template outside the deploy root has nothing to say.
    private static IEnumerable<Item> SyncScope(PocTargetConfig target)
    {
        if (PocTemplateSyncScope.Warning(target) is { } warning) yield return new Item("sync_scope", false, warning);
    }

    // 2026-12-02-ceb4: only present when it warns — a hint over the fields PocTemplateDnsNames reads, never a refusal.
    private static IEnumerable<Item> DnsNames(List<YamlMappingNode> docs)
    {
        var found = PocTemplateDnsNames.DigitLeading(docs);
        if (found.Count == 0) yield break;
        yield return new Item("dns_names", false, $"{string.Join("; ", found)}: a PoC's key ({{app}}, here "
            + $"'{PocTemplateExample.Name}') starts with a digit, but a Kubernetes Service name must start with a letter "
            + "(DNS-1035), so the sync fails when this becomes one. Take names from \"{namespace}\" (poc-<key>) instead. A hint: it "
            + "reads a Service's metadata.name, the Application's helm releaseName and the values app.name, deployments[].name, "
            + "nameOverride and fullnameOverride");
    }

    private IEnumerable<Item> Scope(PocTargetConfig target, PocPlacements placements)
    {
        if (!placements.HasSealed) yield break;
        var refused = scope.Refusal(target, placements);
        yield return new Item("secrets_scope", refused is null, refused is null
            ? $"{PocSecretsConfig.ScopeKey} is {target.Secrets.Scope}; the chart's SealedSecret must declare that scope "
              + $"(sealedsecrets.bitnami.com/{target.Secrets.Scope}: \"true\")"
            : $"{char.ToUpperInvariant(refused[0])}{refused[1..]}: every deploy is refused");
    }

    private static Item Of(string key, bool ok, string holds, string breaks) => new(key, ok, ok ? holds : breaks);

    private static bool Is(YamlMappingNode doc, string kind, string name) =>
        PocYamlTree.Text(doc, "kind") == kind && PocYamlTree.MapOf(doc, "metadata") is { } meta && PocYamlTree.Text(meta, "name") == name;
}
