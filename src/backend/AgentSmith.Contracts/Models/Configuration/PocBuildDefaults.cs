namespace AgentSmith.Contracts.Models.Configuration;

/// <summary>
/// 2026-12-01-ebf3b: the build pipeline's fixed names and timings, no longer configuration (the build block is retired):
/// written into the pipeline at Install and read by every build. The Azure DevOps pipeline is named per target, because
/// it carries that target's push credential as definition variables.
/// </summary>
public static class PocBuildDefaults
{
    public const string PipelinePrefix = "poc-build";
    public const string GithubEnvironment = "poc-push";
    public const string GitlabEnvironment = "poc-push";
    public const string PushUserVariable = "POC_REGISTRY_USER";
    public const string PushPasswordVariable = "POC_REGISTRY_PASSWORD";

    /// <summary>How long a run may wait for an agent before the follow asks whether it waits for an approval.</summary>
    public const int QueueMinutes = 3;

    public const int BuildTimeoutMinutes = 12;
    public const int ScanTimeoutMinutes = 5;
    public const int PushTimeoutMinutes = 3;

    /// <summary>How often a running build is read.</summary>
    public const int PollSeconds = 15;

    /// <summary>The largest scan report read back, in KB.</summary>
    public const int ReportKb = 1024;

    /// <summary>The longest one build may take, every job's timeout and the queue added: the step's deadline.</summary>
    public const int DeadlineMinutes = QueueMinutes + BuildTimeoutMinutes + ScanTimeoutMinutes + PushTimeoutMinutes;

    /// <summary>The Azure DevOps pipeline of <paramref name="target"/>: 'poc-build-&lt;target&gt;'.</summary>
    public static string PipelineName(string target) => $"{PipelinePrefix}-{target}";
}
