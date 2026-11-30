using AgentSmith.Application.Services.Sandbox;
using AgentSmith.Contracts.Sandbox;
using AgentSmith.Contracts.Services;
using AgentSmith.Sandbox.Wire;

namespace AgentSmith.Application.Services.Handlers;

/// <summary>
/// 2026-11-30-de1eb: the sandbox-side half of moving a repository's methodology directory from
/// <see cref="ProjectMetaPaths.RetiredRoot"/> to <see cref="ProjectMetaPaths.Root"/> — what the checkout tracks, and the
/// move as its own commit: <c>git mv</c> entry by entry, so the pull request shows pure renames and a directory the
/// checkout already put under the new name (an untracked reference set) is joined, not nested; the lines of the root
/// <c>.gitattributes</c> and <c>.gitignore</c> that name the retired directory follow it, every other line is kept.
/// A MOVE, never a copy — the precedent is <see cref="BootstrapContextRetirement"/>.
/// </summary>
public sealed class MetaDirectoryMove(SandboxGitIdentity identity)
{
    /// <summary>The move commit's subject — read back by the init commit to say the move in its pull request.</summary>
    public const string CommitSubject = "chore: move " + ProjectMetaPaths.RetiredRoot + "/ to " + ProjectMetaPaths.Root + "/";

    private static readonly string[] FollowingFiles = [ProjectMetaPaths.GitAttributes, ".gitignore"];

    /// <summary>Which methodology directory the checkout tracks.</summary>
    public async Task<MetaRootPresence> ReadAsync(ISandbox sandbox, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(sandbox);
        var retired = await TracksAsync(sandbox, ProjectMetaPaths.RetiredRoot, ct);
        if (!retired) return MetaRootPresence.Current;
        return await TracksAsync(sandbox, ProjectMetaPaths.Root, ct) ? MetaRootPresence.Both : MetaRootPresence.RetiredOnly;
    }

    /// <summary>Moves the retired directory and commits the move; throws with git's words when a step fails.</summary>
    public async Task MoveAsync(ISandbox sandbox, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(sandbox);
        await identity.EnsureConfiguredAsync(sandbox, ct);
        var result = await sandbox.RunStepAsync(Run("sh", ["-c", Script()]), progress: null, ct);
        if (result.ExitCode != 0)
            throw new InvalidOperationException(
                $"moving {ProjectMetaPaths.RetiredRoot}/ to {ProjectMetaPaths.Root}/ failed (exit {result.ExitCode}): "
                + (result.ErrorMessage ?? result.OutputContent ?? "no output"));
    }

    private static async Task<bool> TracksAsync(ISandbox sandbox, string directory, CancellationToken ct)
    {
        var result = await sandbox.RunStepAsync(Run("git", ["ls-files", "--", directory]), progress: null, ct);
        if (result.ExitCode != 0)
            throw new InvalidOperationException($"git ls-files {directory} failed (exit {result.ExitCode}): {result.ErrorMessage}");
        return !string.IsNullOrWhiteSpace(result.OutputContent);
    }

    /// <summary>The move as one shell script, run at the repository root.</summary>
    internal static string Script()
    {
        const string from = ProjectMetaPaths.RetiredRoot, to = ProjectMetaPaths.Root;
        var move = $"set -e; mkdir -p '{to}'; git -c core.quotepath=off ls-tree --name-only HEAD -- '{from}/' | while IFS= read -r e; do "
            + "git mv -- \"$e\" '" + to + "/'\"${e#" + from + "/}\"; done; ";
        var follow = string.Concat(FollowingFiles.Select(f =>
            $"if [ -f '{f}' ] && grep -q '\\{from}/' '{f}'; then "
            + $"sed 's#\\{from}/#{to}/#g' '{f}' > '{f}.move' && mv '{f}.move' '{f}' && git add -- '{f}'; fi; "));
        return move + follow + $"git commit -q -m '{CommitSubject}'";
    }

    private static Step Run(string command, IReadOnlyList<string> args) =>
        new(Step.CurrentSchemaVersion, Guid.NewGuid(), StepKind.Run,
            Command: command, Args: args, TimeoutSeconds: SandboxGitOperations.GitTimeoutSeconds);
}
