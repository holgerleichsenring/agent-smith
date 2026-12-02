using System.Text.Json.Nodes;
using AgentSmith.Contracts.Providers;

namespace AgentSmith.Infrastructure.Services.Providers.Argo;

/// <summary>
/// 2026-11-23-c81ec: the live Deployment manifest Argo CD's resource endpoint answers (a JSON string under 'manifest'),
/// read into what a rollout follow compares — its variables-checksum annotation, spec.replicas, the generations and the
/// ready and updated counts. 2026-11-30-c7d6: its name and every container's image; and the Deployments an
/// Application's status.resources lists.
/// </summary>
public static class ArgoDeploymentRead
{
    public const string ChecksumAnnotation = "codeably.ai/variables-checksum";

    /// <summary>2026-12-02-ab71a: the key a Deployment rendered before the rename carries; read when the new one is absent.</summary>
    public const string RetiredChecksumAnnotation = "agent-smith.io/variables-checksum";

    public static ArgoLiveDeployment? From(JsonNode answer)
    {
        ArgumentNullException.ThrowIfNull(answer);
        if (answer["manifest"] is not JsonValue manifest || !manifest.TryGetValue<string>(out var text)
            || JsonNode.Parse(text) is not { } deployment)
            return null;
        var template = deployment["spec"]?["template"];
        return new ArgoLiveDeployment(
            Text(deployment["metadata"]?["name"]) ?? string.Empty, Images(template?["spec"]?["containers"] as JsonArray),
            Checksum(template?["metadata"]?["annotations"]),
            Int(deployment["spec"]?["replicas"]),
            Long(deployment["metadata"]?["generation"]) ?? 0, Long(deployment["status"]?["observedGeneration"]) ?? 0,
            Int(deployment["status"]?["readyReplicas"]) ?? 0, Int(deployment["status"]?["updatedReplicas"]) ?? 0);
    }

    /// <summary>The namespace and name of each Deployment (group apps) the Application's status.resources lists.</summary>
    public static IReadOnlyList<(string Namespace, string Name)> Listed(JsonNode application)
    {
        ArgumentNullException.ThrowIfNull(application);
        return application["status"]?["resources"] is not JsonArray resources ? []
            : resources.Where(r => Text(r?["kind"]) == "Deployment" && Text(r?["group"]) == "apps" && Text(r?["name"]) is not null)
                .Select(r => (Text(r!["namespace"]) ?? string.Empty, Text(r["name"])!)).ToList();
    }

    private static string? Checksum(JsonNode? annotations) =>
        Text(annotations?[ChecksumAnnotation]) ?? Text(annotations?[RetiredChecksumAnnotation]);

    private static List<string> Images(JsonArray? containers) =>
        containers?.Select(c => Text(c?["image"])).OfType<string>().ToList() ?? [];

    private static string? Text(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    private static long? Long(JsonNode? node) => node is JsonValue value && value.TryGetValue<long>(out var n) ? n : null;

    private static int? Int(JsonNode? node) => node is JsonValue value && value.TryGetValue<int>(out var n) ? n : null;
}
