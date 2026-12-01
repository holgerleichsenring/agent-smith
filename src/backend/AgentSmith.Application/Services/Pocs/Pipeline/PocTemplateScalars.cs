using System.Globalization;
using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Application.Services.Pocs.Pipeline;

/// <summary>2026-11-23-933dd: the values every host's YAML takes in a line — the marker, the job timeouts, the names the
/// push job uses and the Trivy image.</summary>
public static class PocTemplateScalars
{
    public static IReadOnlyDictionary<string, string> Of(PocPipelineValues values)
    {
        ArgumentNullException.ThrowIfNull(values);
        return new Dictionary<string, string> // 2026-12-01-ebf3b: the names and timings are fixed (PocBuildDefaults)
        {
            ["MARKER"] = PocPipelineTemplate.Marker + " — written by poc-target-install; install again rather than edit it",
            ["BUILD_MINUTES"] = PocBuildDefaults.BuildTimeoutMinutes.ToString(CultureInfo.InvariantCulture),
            ["SCAN_MINUTES"] = PocBuildDefaults.ScanTimeoutMinutes.ToString(CultureInfo.InvariantCulture),
            ["PUSH_MINUTES"] = PocBuildDefaults.PushTimeoutMinutes.ToString(CultureInfo.InvariantCulture),
            ["GITHUB_ENVIRONMENT"] = PocBuildDefaults.GithubEnvironment, ["GITLAB_ENVIRONMENT"] = PocBuildDefaults.GitlabEnvironment,
            ["PUSH_USER"] = PocBuildDefaults.PushUserVariable, ["PUSH_PASSWORD"] = PocBuildDefaults.PushPasswordVariable,
            ["TRIVY_IMAGE"] = values.TrivyImage,
            ["RUNS_ON"] = PocAgentPool.GitHub(values.AgentPool), // 2026-12-01-86a1
        };
    }
}
