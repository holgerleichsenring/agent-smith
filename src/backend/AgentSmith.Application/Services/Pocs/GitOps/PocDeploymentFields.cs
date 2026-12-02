using YamlDotNet.RepresentationModel;
using static AgentSmith.Application.Services.Pocs.GitOps.PocYamlTree;

namespace AgentSmith.Application.Services.Pocs.GitOps;

/// <summary>
/// 2026-11-23-c81eb: sets the fields codeably owns on the Deployment 'app' as typed nodes — replicas a plain integer,
/// the sync wave after the sealed secrets, the pod labels the selectors match, the variables checksum, and on container
/// 'app' the image by digest, the readiness probe and envFrom. 2026-12-01-3515a: imagePullSecrets
/// stay as the template has them — the cluster pulls by itself.
/// </summary>
public sealed class PocDeploymentFields(PocContainerFields container)
{
    /// <summary>Null when set, else why the Deployment cannot carry them.</summary>
    public string? Apply(YamlMappingNode deployment, PocRenderInput input, PocPlacements placements)
    {
        ArgumentNullException.ThrowIfNull(deployment);
        ArgumentNullException.ThrowIfNull(input);
        Set(Map(Map(deployment, "metadata"), "annotations"), PocManifestNames.SyncWave, PocYamlText.Text(PocManifestNames.DeploymentWave));
        var spec = Map(deployment, "spec");
        Set(spec, "replicas", PocYamlText.Number(input.Desired.Replicas));
        Labels(Map(Map(spec, "selector"), "matchLabels"), input.Name);
        var template = Map(spec, "template");
        var metadata = Map(template, "metadata");
        Labels(Map(metadata, "labels"), input.Name);
        var annotations = Map(metadata, "annotations");
        annotations.Children.Remove(new YamlScalarNode(PocManifestNames.RetiredChecksumAnnotation)); // 2026-12-02-ab71a
        Set(annotations, PocManifestNames.ChecksumAnnotation, PocYamlText.Text(input.Seal.VariablesChecksum));
        var pod = Map(template, "spec");
        return Items(pod, "containers").FirstOrDefault(c => Text(c, "name") == PocManifestNames.App) is { } app
            ? container.Apply(app, input, placements)
            : $"the Deployment '{PocManifestNames.App}' has no container '{PocManifestNames.App}' (spec.template.spec.containers)";
    }

    private static void Labels(YamlMappingNode labels, string poc)
    {
        Set(labels, PocManifestNames.NameLabel, PocYamlText.Text(PocManifestNames.App));
        Set(labels, PocManifestNames.PocLabel, PocYamlText.Text(poc));
    }

}
