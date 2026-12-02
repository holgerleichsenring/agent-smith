namespace AgentSmith.Contracts.Constants;

/// <summary>
/// Build-time constants identifying the agent's carrier image. Registry
/// (where to pull from) and version (which tag) are operator-configurable
/// via codeably.yml — see <c>SandboxGlobalConfig</c> for global defaults
/// and <c>SandboxConfig</c> for per-project overrides. The image *name*
/// is the project's published identity and lives here as a single constant.
/// </summary>
public static class AgentImageDefaults
{
    /// <summary>Image name (sans registry, sans tag) of the sandbox carrier image published by this project's CI.</summary>
    public const string SandboxAgentImageName = "codeably-sandbox-agent";

    /// <summary>Default container registry for the sandbox agent image when neither codeably.yml nor per-project config specifies one.</summary>
    public const string DefaultRegistry = "ghcr.io/codeably-ai"; // 2026-12-02-01f0a: Docker Hub receives nothing new

    /// <summary>
    /// 2026-12-02-cd21: the registry an image is pulled from — the first NAMED layer, else
    /// <see cref="DefaultRegistry"/>. A blank is "not set": a cleared Settings field stores "",
    /// and a reference formed without a registry is pulled from docker.io/library, where
    /// nothing of ours exists. The one place that decides it, for both images and the projection.
    /// </summary>
    public static string Registry(params string?[] layers) =>
        layers.FirstOrDefault(l => !string.IsNullOrWhiteSpace(l))?.Trim() ?? DefaultRegistry;

    /// <summary>
    /// The version the in-process backend registers so an image reference can still be
    /// FORMED where no image is ever pulled. Not a release, so nothing may judge it as one.
    /// </summary>
    public const string InProcessVersion = "in-process";
}
