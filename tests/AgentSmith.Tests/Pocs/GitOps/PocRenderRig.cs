using AgentSmith.Application.Services.Pocs.GitOps;
using AgentSmith.Application.Services.Pocs.Pipeline;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Tests.Pocs.GitOps;

/// <summary>2026-11-23-c81eb: a render over the real default template, the sound target and a seal of the caller's
/// choosing.</summary>
internal static class PocRenderRig
{
    public const string Digest = "sha256:" + "c81eb000000000000000000000000000000000000000000000000000000000ab";

    public static PocTargetConfig Target() => PocsConfigTests.Sound().Targets[0];

    public static PocAppRender Render() =>
        new(new PocDeploymentFields(new PocContainerFields()), new PocIngressFields(), new PocConfigMapRender(), new PocDeployFile(),
            new PocVariablePlacer());

    /// <summary>2026-12-01-6f93: the sealed documents and values over <paramref name="file"/>.</summary>
    public static PocSealedDocuments SealedDocuments(PocDeployFile file) => new(file, new PocSealedValues(file));

    /// <summary>2026-12-01-ebf3c: the six-file template installed before the Gateway API starter (<see cref="PocLegacyTemplate"/>);
    /// the starter itself is <see cref="StarterTemplate"/>.</summary>
    public static PocTemplate DefaultTemplate(PocTargetConfig? target = null) => new(PocLegacyTemplate.Files, []);

    public static PocTemplate StarterTemplate(PocTargetConfig? target = null) =>
        new(new PocAppTemplateDefaults(new PocYamlFill()).Render(target ?? Target()), []);

    public static PocSealResult Seal(bool secrets = false, bool unchanged = false) =>
        new(unchanged, unchanged ? [] : Files(secrets), "hmac-sha256:" + new string('a', 64), "checksum-1")
        {
            HasSecrets = secrets,
            NeededFiles = secrets ? ["poc-secrets.sealed.yaml"] : [],
        };

    private static List<PocSecretFile> Files(bool secrets) =>
        secrets ? [new PocSecretFile("poc-secrets.sealed.yaml", SealedText)] : [];

    /// <summary>2026-12-01-f674: a sealed manifest as the provider writes it — a comment line, quoted keys.</summary>
    public const string SealedText = "# agent-smith: sealed for poc-shop/poc-secrets\napiVersion: bitnami.com/v1alpha1\nkind: SealedSecret\n"
        + "metadata:\n  name: poc-secrets\n  namespace: poc-shop\nspec:\n  encryptedData:\n    \"API_KEY\": AgBy3i4OJSWK+PiTySYZZA==\n"
        + "  template:\n    metadata:\n      name: poc-secrets\n      namespace: poc-shop\n    type: Opaque\n";

    public static PocRenderInput Input(
        string name = "shop", int replicas = 1, string? readiness = null, PocTargetConfig? target = null, PocSealResult? seal = null,
        IReadOnlyList<PocPlainVariable>? plain = null, int port = 8080) =>
        new(name, PocNamespace.For(name), $"{name}.poc.example.internal", port, $"pocregistry.azurecr.io/pocs/{name}:abc@{Digest}",
            new PocDesiredState(replicas, 2, Digest, readiness), target ?? Target(), seal ?? Seal(), plain ?? []);

    /// <summary>2026-12-01-f674: the render's documents grouped by kind, each group named '&lt;kind&gt;.yaml' in lower case
    /// and written as the file writes them — so a test reads "the Deployment" as it read deployment.yaml before.</summary>
    public static IReadOnlyList<RenderedKind> Files(PocRenderInput input, PocTemplate? template = null)
    {
        var (rendered, refused) = Render().Render(template ?? DefaultTemplate(input.Target), input);
        return Named(rendered ?? throw new InvalidOperationException(refused));
    }

    public static IReadOnlyList<RenderedKind> Named(PocRendered rendered) =>
        rendered.Documents.GroupBy(d => (PocYamlTree.Text(d, "kind") ?? "unknown").ToLowerInvariant() + ".yaml")
            .Select(g => new RenderedKind(g.Key, PocYamlWriter.Write(g))).ToList();

    public static string File(IReadOnlyList<RenderedKind> files, string name) => files.Single(f => f.Name == name).Content;

    internal sealed record RenderedKind(string Name, string Content);

    /// <summary>2026-12-01-6f93: an Argo Application over a platform chart that takes the variables as maps per deployment.</summary>
    public const string ChartTemplate = """
        apiVersion: argoproj.io/v1alpha1
        kind: Application
        metadata:
          name: "poc-{app}"
          namespace: argocd
        spec:
          project: pocs
          source:
            helm:
              valuesObject:
                deployments:
                  - name: web
                    image: "{image}"
                    replicas: {replicas}
                    configMap: {variables}
                    sealedSecret: {sealed_variables}
          destination:
            namespace: "{namespace}"
        """;

    /// <summary>2026-12-01-6f93: the chart template as the only template file.</summary>
    public static PocTemplate Chart(string? text = null) => new([new PocTemplateFile("application.yaml", text ?? ChartTemplate)], []);
}
