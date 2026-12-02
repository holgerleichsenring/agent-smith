namespace AgentSmith.Application.Services.Pocs.GitOps;

/// <summary>2026-11-23-c81eb: the names a render looks for and sets — the 'app' resources, the pod labels the selectors
/// match, the annotations codeably owns and the generated ConfigMap's file.</summary>
public static class PocManifestNames
{
    public const string App = "app";
    public const string NameLabel = "app.kubernetes.io/name";
    public const string PocLabel = "agent-smith.io/poc";
    public const string SyncWave = "argocd.argoproj.io/sync-wave";

    /// <summary>The Deployment's wave: after the Namespace, the ConfigMap and the SealedSecrets of wave 0.</summary>
    public const string DeploymentWave = "1";

    public const string ChecksumAnnotation = "codeably.ai/variables-checksum";

    /// <summary>2026-12-02-ab71a: the key written before the rename — removed by a render, still read from a live
    /// Deployment that was not rendered since.</summary>
    public const string RetiredChecksumAnnotation = "agent-smith.io/variables-checksum";
    public const string ConfigMapFile = "configmap.yaml";
    public const string AppFolder = "app";
}
