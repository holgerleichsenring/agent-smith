using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Sandbox;
using AgentSmith.Sandbox.Wire;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Application.Services.Sandbox;

/// <summary>
/// p0411: the committing identity of a repo sandbox — a framework-owned fact,
/// established ONCE per sandbox at checkout. Run 1b4b spent 52 `git config user.*`
/// calls on it: OUR waste, not the model's — every mid-run checkpoint (p0360) ran
/// ConfigureUser twice per repo (StageAll, then CommitAndPushStaged) and wrote an
/// identity that had never changed. Configured at checkout, the repeats become one
/// side-effect-free probe.
/// <para>
/// Non-destructive: a sandbox that already resolves an identity — a bind-mounted
/// local repo carrying the operator's own git config — keeps it. The commit path
/// calls this too, so a sandbox created outside the checkout seam still commits.
/// </para>
/// </summary>
public sealed class SandboxGitIdentity(ILogger<SandboxGitIdentity> logger)
{
    public const string Name = "codeably";
    public const string Email = "codeably@noreply.local";

    /// <summary>2026-11-30-de1ed: the email the framework committed under before; its commits stay ours for good —
    /// commits are history on branches nobody rewrites.</summary>
    public const string RetiredEmail = "agent-smith@noreply.local";
    private const int TimeoutSeconds = 60;

    /// <summary>
    /// Ensures the sandbox can commit. Returns true when THIS call set the identity,
    /// false when git already resolved one (or the probe could not run).
    /// </summary>
    public Task<bool> EnsureConfiguredAsync(ISandbox sandbox, CancellationToken cancellationToken) =>
        EnsureConfiguredAsync(sandbox, null, cancellationToken);

    /// <summary>
    /// 2026-11-25-9992h: with the repository's machine identity, the clone commits as the machine — written into the clone's
    /// own config whatever the image resolves, because the machine's commits must carry it. Without one, as before.
    /// </summary>
    public async Task<bool> EnsureConfiguredAsync(ISandbox sandbox, MachineIdentity? machine, CancellationToken cancellationToken)
    {
        if (machine is null && await HasIdentityAsync(sandbox, cancellationToken)) return false;
        await SetAsync(sandbox, "user.email", machine?.Email ?? Email, cancellationToken);
        await SetAsync(sandbox, "user.name", machine?.Name ?? Name, cancellationToken);
        logger.LogDebug("Configured the git identity {Name} in sandbox {JobId}", machine?.Name ?? Name, sandbox.JobId);
        return true;
    }

    /// <summary>2026-11-25-9992h: whether a commit email is the framework's — the repository's machine email or the framework's
    /// own, which every commit made before a machine identity was configured carries (2026-11-30-de1ed: current or retired).</summary>
    public static bool IsOurs(string? email, string? machineEmail) =>
        string.Equals(email, Email, StringComparison.OrdinalIgnoreCase)
        || string.Equals(email, RetiredEmail, StringComparison.OrdinalIgnoreCase)
        || (!string.IsNullOrWhiteSpace(machineEmail) && string.Equals(email, machineEmail, StringComparison.OrdinalIgnoreCase));

    // `git config --get user.email` resolves local, global and system config, so an
    // operator's own identity in a bind-mounted repo is found and left alone.
    private static async Task<bool> HasIdentityAsync(ISandbox sandbox, CancellationToken ct)
    {
        var result = await sandbox.RunStepAsync(
            BuildStep(new[] { "config", "--get", "user.email" }), null, ct);
        return result.ExitCode == 0 && !string.IsNullOrWhiteSpace(result.OutputContent);
    }

    private static async Task SetAsync(ISandbox sandbox, string key, string value, CancellationToken ct)
    {
        var result = await sandbox.RunStepAsync(BuildStep(new[] { "config", key, value }), null, ct);
        if (result.ExitCode != 0)
            throw new InvalidOperationException(
                $"git config {key} failed (exit {result.ExitCode}): {result.ErrorMessage}");
    }

    private static Step BuildStep(IReadOnlyList<string> args) =>
        new(Step.CurrentSchemaVersion, Guid.NewGuid(), StepKind.Run,
            Command: "git", Args: args, TimeoutSeconds: TimeoutSeconds);
}
