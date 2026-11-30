namespace AgentSmith.Contracts.Providers;

/// <summary>2026-11-23-c81ec: a live Deployment as Argo CD's resource endpoint answers it — its variables-checksum
/// annotation, spec.replicas, metadata.generation, status.observedGeneration and the ready and updated replica counts
/// (absent counts read 0). Never status.summary.images: it lists old ReplicaSets' images and is empty at 0 pods.
/// 2026-11-30-c7d6: its name and the image of every container of its pod template, because a chart names its
/// Deployments and containers itself.</summary>
public sealed record ArgoLiveDeployment(
    string Name, IReadOnlyList<string> TemplateImages, string? VariablesChecksum, int? Replicas, long Generation,
    long ObservedGeneration, int ReadyReplicas, int UpdatedReplicas);
