using AgentSmith.Application.Services.Pocs.GitOps;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using System.Text.RegularExpressions;
using FluentAssertions;
using YamlDotNet.RepresentationModel;

namespace AgentSmith.Tests.Pocs.GitOps;

/// <summary>2026-11-23-c81eb: the render of the default template — typed fields, hardening, quoting, scope and the
/// fields codeably owns.</summary>
public sealed class PocAppRenderTests
{
    private static string Deployment(PocRenderInput input) => PocRenderRig.File(PocRenderRig.Files(input), "deployment.yaml");

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Render_Replicas_IsAPlainInteger(int replicas) =>
        Deployment(PocRenderRig.Input(replicas: replicas)).Should().Contain($"  replicas: {replicas}\n").And.NotContain("replicas: \"");

    [Fact]
    public void Render_ATemplateWithQuotedReplicas_StillWritesAPlainInteger()
    {
        var template = PocRenderRig.DefaultTemplate();
        var quoted = new PocTemplate(template.Files.Select(f => f.Name == "deployment.yaml"
            ? f with { Text = f.Text.Replace("replicas: 1", "replicas: \"1\"") } : f).ToList(), []);

        PocRenderRig.File(PocRenderRig.Files(PocRenderRig.Input(replicas: 0), quoted), "deployment.yaml").Should().Contain("  replicas: 0\n");
    }

    [Fact]
    public void Render_Hardened()
    {
        var deployment = Deployment(PocRenderRig.Input());

        deployment.Should().Contain("runAsUser: 10001").And.Contain("readOnlyRootFilesystem: true").And.Contain("drop: [\"ALL\"]")
            .And.Contain("allowPrivilegeEscalation: false").And.Contain("mountPath: /tmp").And.Contain("emptyDir:")
            .And.Contain("limits:").And.Contain("automountServiceAccountToken: false");
    }

    // 2026-12-01-3515a: codeably sets no pull secret; one the template names is kept.
    [Fact]
    public void Render_TemplateImagePullSecrets_AreKept()
    {
        var input = PocRenderRig.Input();
        var template = PocRenderRig.DefaultTemplate(input.Target);
        var files = template.Files.Select(f => f.Name != "deployment.yaml" ? f
            : f with { Text = f.Text.Replace("      automountServiceAccountToken: false", "      automountServiceAccountToken: false\n      imagePullSecrets:\n        - name: cluster-pull", StringComparison.Ordinal) }).ToList();

        var deployment = PocRenderRig.File(PocRenderRig.Files(input, new PocTemplate(files, [])), "deployment.yaml");

        deployment.Should().Contain("imagePullSecrets:\n      - name: cluster-pull");
    }

    [Fact]
    public void Render_DefaultTemplate_SetsNoImagePullSecrets() =>
        Deployment(PocRenderRig.Input()).Should().NotContain("imagePullSecrets");

    [Fact]
    public void Render_ReadinessPathNull_TcpSocket() =>
        Deployment(PocRenderRig.Input()).Should().Contain("readinessProbe:\n          tcpSocket:\n            port: 8080");

    [Fact]
    public void Render_ReadinessPath_HttpGet() =>
        Deployment(PocRenderRig.Input(readiness: "/health")).Should().Contain("httpGet:\n            path: /health\n            port: 8080");

    // 2026-12-01-ebf3c: an Ingress 'app' gets the host only; class, annotations and TLS are the template's own.
    [Fact]
    public void Render_IngressGetsTheHost_AndKeepsItsOwnClassAnnotationsAndTls()
    {
        var own = new PocTemplate(PocRenderRig.DefaultTemplate().Files.Select(f => f.Name == "ingress.yaml"
            ? f with { Text = f.Text.Replace("spec:\n", "  annotations:\n    example.internal/auth: \"on\"\nspec:\n  ingressClassName: traefik\n") } : f).ToList(), []);

        var ingress = PocRenderRig.File(PocRenderRig.Files(PocRenderRig.Input(), own), "ingress.yaml");

        ingress.Should().Contain("host: shop.poc.example.internal").And.Contain("ingressClassName: traefik")
            .And.Contain("example.internal/auth: \"on\"").And.NotContain("tls:").And.NotContain("cert-manager.io");
    }

    [Fact]
    public void Render_ImageFromImageReferenceWithDigest() =>
        Deployment(PocRenderRig.Input()).Should().Contain($"image: pocregistry.azurecr.io/pocs/shop:abc@{PocRenderRig.Digest}");

    [Fact]
    public void Render_NamespaceFromPocNamespace()
    {
        var files = PocRenderRig.Files(PocRenderRig.Input());

        PocRenderRig.File(files, "namespace.yaml").Should().MatchRegex("name: \"?poc-shop\"?\n");
        files.Where(f => f.Name != "namespace.yaml").Should().OnlyContain(f => Regex.IsMatch(f.Content, "namespace: \"?poc-shop\"?\n"));
    }

    [Fact]
    public void Render_SameInput_SameBytes() =>
        PocRenderRig.Files(PocRenderRig.Input()).Should().BeEquivalentTo(PocRenderRig.Files(PocRenderRig.Input()), o => o.WithStrictOrdering());

    [Fact]
    public void Render_ChecksumAnnotation_IsTheSealsVariablesChecksum() =>
        Deployment(PocRenderRig.Input()).Should().Contain("agent-smith.io/variables-checksum: checksum-1");

    // 2026-12-01-ebf3c: codeably sets no proxy variables; a template's own env stays.
    [Fact]
    public void Render_SetsNoProxyVariables() =>
        Deployment(PocRenderRig.Input()).Should().NotContain("HTTP_PROXY").And.NotContain("no_proxy");

    [Fact]
    public void Render_Quoting_NonStringsRenderDoubleQuoted()
    {
        var target = PocRenderRig.Target();
        var plain = new List<PocPlainVariable> { new("DEBUG", "true", "ann", DateTimeOffset.UnixEpoch), new("PORT", "8080", "ann", DateTimeOffset.UnixEpoch) };

        var files = PocRenderRig.Files(PocRenderRig.Input(name: "123", target: target, plain: plain));

        PocRenderRig.File(files, "configmap.yaml").Should().Contain("DEBUG: \"true\"").And.Contain("PORT: \"8080\"");
        PocRenderRig.File(files, "deployment.yaml").Should().Contain("agent-smith.io/poc: \"123\"").And.NotContain("agent-smith.io/poc: 123");
        PocRenderRig.File(files, "service.yaml").Should().Contain("agent-smith.io/poc: \"123\"");
    }

    [Fact]
    public void Render_ASecretVariable_SecretRefWithoutOptional_AndTheWaveOnTheDeploymentOnly()
    {
        var files = PocRenderRig.Files(PocRenderRig.Input(seal: PocRenderRig.Seal(secrets: true)));
        var deployment = PocRenderRig.File(files, "deployment.yaml");

        deployment.Should().Contain("secretRef:\n            name: poc-secrets").And.NotContain("optional");
        deployment.Should().Contain("argocd.argoproj.io/sync-wave: \"1\"");
        files.Where(f => f.Name != "deployment.yaml").Should().OnlyContain(f => !f.Content.Contains("sync-wave"));
    }

    [Fact]
    public void Render_NoSecretVariable_NoSecretRef() =>
        Deployment(PocRenderRig.Input()).Should().Contain("configMapRef:").And.NotContain("secretRef");

    [Fact]
    public void Render_ANonYamlFile_IsSkipped_AndATwoDocumentFile_RendersBoth()
    {
        var template = PocRenderRig.DefaultTemplate();
        var extra = "apiVersion: v1\nkind: ServiceAccount\nmetadata:\n  name: one\n  namespace: \"{namespace}\"\n---\n"
            + "apiVersion: v1\nkind: ServiceAccount\nmetadata:\n  name: two\n  namespace: \"{namespace}\"\n";
        var files = PocRenderRig.Files(PocRenderRig.Input(), new PocTemplate([.. template.Files, new("extra.yaml", extra)], ["README.md"]));

        files.Should().NotContain(f => f.Name == "README.md");
        PocRenderRig.File(files, "serviceaccount.yaml").Should().Contain("name: one").And.Contain("---\n").And.Contain("name: two");
    }

    [Fact]
    public void Render_TheRollbackRevisionsPort_IsRendered() =>
        PocRenderRig.File(PocRenderRig.Files(PocRenderRig.Input(port: 5000)), "service.yaml").Should().Contain("targetPort: 5000");

    [Fact]
    public void Render_ServiceSelectorAndNetworkPolicyPodSelector_EqualThePodTemplateLabels()
    {
        var files = PocRenderRig.Files(PocRenderRig.Input());
        var pod = Labels(PocRenderRig.File(files, "deployment.yaml"), "spec", "template", "metadata", "labels");

        Labels(PocRenderRig.File(files, "service.yaml"), "spec", "selector").Should().BeEquivalentTo(pod);
        Labels(PocRenderRig.File(files, "networkpolicy.yaml"), "spec", "podSelector", "matchLabels").Should().BeEquivalentTo(pod);
    }

    private static Dictionary<string, string> Labels(string yaml, params string[] path)
    {
        var stream = new YamlStream();
        stream.Load(new StringReader(yaml));
        var map = PocYamlTree.MapOf((YamlMappingNode)stream.Documents[0].RootNode, path)!;
        return map.Children.ToDictionary(c => ((YamlScalarNode)c.Key).Value!, c => ((YamlScalarNode)c.Value).Value!);
    }

    // 2026-11-30-c7d6: the template is filled, not checked.
    private const string Application = """
        apiVersion: argoproj.io/v1alpha1
        kind: Application
        metadata:
          name: poc-{app}
          namespace: argocd
        spec:
          project: default
          source:
            repoURL: https://git.example.internal/platform/charts.git
            path: platform-chart
            helm:
              valuesObject:
                app:
                  name: "{app}"
                deployments:
                  - name: web
                    image: {image}
                    replicas: {replicas}
                    service:
                      ports: [{port}]
                route:
                  enabled: true
                  hostname: {host}
          destination:
            server: https://kubernetes.default.svc
            namespace: "{namespace}"
        """;

    private static (PocRendered? Rendered, string? Refusal) RenderOnly(string name, string text, PocRenderInput? input = null) =>
        PocRenderRig.Render().Render(new PocTemplate([new PocTemplateFile(name, text)], []), input ?? PocRenderRig.Input(replicas: 2));

    [Fact]
    public void Render_AnArgoApplicationOnly_IsFilled_ReplicasAnInteger_NoRefusal()
    {
        var (rendered, refused) = RenderOnly("application.yaml", Application);

        refused.Should().BeNull();
        var application = PocRenderRig.File(PocRenderRig.Named(rendered!), "application.yaml");
        application.Should().Contain("name: poc-shop").And.Contain($"image: pocregistry.azurecr.io/pocs/shop:abc@{PocRenderRig.Digest}")
            .And.Contain("replicas: 2\n").And.Contain("hostname: shop.poc.example.internal").And.NotContain("{");
        PocRenderRig.Named(rendered).Select(f => f.Name).Should().BeEquivalentTo(["application.yaml", "configmap.yaml"]);
        rendered.ChecksumPlaced.Should().BeFalse();
    }

    [Fact]
    public void Render_TheChecksumPlaceholder_PlacesTheChecksum()
    {
        var (rendered, _) = RenderOnly("application.yaml", Application.Replace("replicas: {replicas}", "replicas: {replicas}\n            checksum: \"{variables_checksum}\""));

        rendered!.ChecksumPlaced.Should().BeTrue();
        PocRenderRig.File(PocRenderRig.Named(rendered), "application.yaml").Should().Contain("checksum: \"checksum-1\"");
    }

    [Fact]
    public void Render_TheDefaultTemplate_PlacesTheChecksumByTheDeploymentSetter() =>
        PocRenderRig.Render().Render(PocRenderRig.DefaultTemplate(), PocRenderRig.Input()).Rendered!.ChecksumPlaced.Should().BeTrue();

    // 2026-12-01-ebf3c: the Gateway API starter renders as it is, the image, host, replicas and checksum filled in.
    [Fact]
    public void Render_TheGatewayStarter_FillsTheHttpRouteAndTheDeployment()
    {
        var files = PocRenderRig.Files(PocRenderRig.Input(seal: PocRenderRig.Seal(secrets: true)), PocRenderRig.StarterTemplate());

        files.Select(f => f.Name).Should().Contain(["namespace.yaml", "deployment.yaml", "service.yaml", "httproute.yaml", "configmap.yaml"]);
        PocRenderRig.File(files, "httproute.yaml").Should().Contain("shop.poc.example.internal").And.Contain("name: \"poc-gateway\"")
            .And.Contain("namespace: \"gateway-system\"");
        PocRenderRig.File(files, "deployment.yaml").Should().Contain($"@{PocRenderRig.Digest}").And.Contain("replicas: 1")
            .And.Contain("agent-smith.io/variables-checksum: checksum-1");
    }

    // 2026-12-01-f674: codeably generates the ConfigMap poc-config, and the sealed documents follow it in the file.
    [Fact]
    public void Render_ATemplateConfigMapPocConfig_IsRefused()
    {
        var (rendered, refused) = RenderOnly("own.yaml", "apiVersion: v1\nkind: ConfigMap\nmetadata:\n  name: poc-config\ndata: {}\n");

        rendered.Should().BeNull();
        refused.Should().Contain("own.yaml").And.Contain("ConfigMap poc-config");
    }

    // 2026-12-01-6f93: the chart takes the variables as maps, so codeably writes no ConfigMap poc-config for it.
    [Fact]
    public void Render_TheChartTemplate_PlacesBothMaps_AndWritesNoConfigMap()
    {
        var plain = new[] { new PocPlainVariable("MODE", "on", "ann", DateTimeOffset.UnixEpoch) };
        var (rendered, refused) = PocRenderRig.Render().Render(PocRenderRig.Chart(), PocRenderRig.Input(plain: plain, seal: PocRenderRig.Seal(secrets: true)));

        refused.Should().BeNull();
        rendered!.Placements.Variables.Should().BeTrue();
        rendered.Placements.Sealed.Should().ContainSingle().Which.Name.Should().Be("poc-shop");
        var text = PocYamlWriter.Write(rendered.Documents);
        text.Should().Contain("configMap: {\"MODE\": \"on\"}").And.Contain("sealedSecret: {}").And.NotContain("kind: ConfigMap");
    }

    // 2026-12-02-a44d: a PoC without variables leaves both keys out, and the left-out {variables} still keeps poc-config out.
    [Fact]
    public void Render_TheChartTemplateWithoutVariables_LeavesBothKeysOut_AndWritesNoConfigMap()
    {
        var (rendered, refused) = PocRenderRig.Render().Render(PocRenderRig.Chart(), PocRenderRig.Input());

        refused.Should().BeNull();
        (rendered!.Placements.Variables, rendered.Placements.HasSealed).Should().Be((true, false));
        PocYamlWriter.Write(rendered.Documents).Should().NotContain("configMap").And.NotContain("sealedSecret")
            .And.NotContain("kind: ConfigMap").And.Contain("replicas: 1");
    }

    private const string OwnEnvFrom = """
        apiVersion: apps/v1
        kind: Deployment
        metadata:
          name: app
        spec:
          template:
            spec:
              containers:
                - name: app
                  envFrom:
                    - configMapRef: { name: poc-config }
                    - configMapRef: { name: own-config }
        ---
        apiVersion: v1
        kind: ConfigMap
        metadata:
          name: own-config
        data: {variables}
        """;

    [Fact]
    public void Render_PlacedVariables_DropTheConfigMapRef_AndKeepTheTemplatesOwnEnvFrom()
    {
        var (rendered, _) = RenderOnly("app.yaml", OwnEnvFrom, PocRenderRig.Input(seal: PocRenderRig.Seal(secrets: true)));

        var deployment = PocRenderRig.File(PocRenderRig.Named(rendered!), "deployment.yaml");
        deployment.Should().NotContain("poc-config").And.Contain("name: poc-secrets").And.Contain("name: own-config");
        deployment.IndexOf("poc-secrets", StringComparison.Ordinal).Should().BeLessThan(deployment.IndexOf("own-config", StringComparison.Ordinal));
        PocRenderRig.Named(rendered!).Single(f => f.Name == "configmap.yaml").Content.Should().Contain("name: own-config").And.NotContain("poc-config");
    }

    [Fact]
    public void Render_PlacedSealedVariables_DropTheSecretRef_AndKeepTheConfigMapRef()
    {
        var (rendered, _) = RenderOnly("app.yaml", OwnEnvFrom.Replace("data: {variables}", "data: {sealed_variables}"),
            PocRenderRig.Input(seal: PocRenderRig.Seal(secrets: true)));

        var deployment = PocRenderRig.File(PocRenderRig.Named(rendered!), "deployment.yaml");
        deployment.Should().Contain("name: poc-config").And.NotContain("poc-secrets").And.Contain("name: own-config");
    }

    [Fact]
    public void Render_ATemplateSealedSecretPocSecrets_IsRefused()
    {
        var (rendered, refused) = RenderOnly("own.yaml", "apiVersion: bitnami.com/v1alpha1\nkind: SealedSecret\nmetadata:\n  name: poc-secrets\n");

        rendered.Should().BeNull();
        refused.Should().Contain("own.yaml").And.Contain("SealedSecret poc-secrets");
    }
}
