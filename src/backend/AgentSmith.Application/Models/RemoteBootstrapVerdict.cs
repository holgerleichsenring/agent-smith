namespace AgentSmith.Application.Models;

/// <summary>
/// 2026-10-13-0b82b: what a read of a repository through its host says about its bootstrap, before
/// any sandbox exists. Unknown is its own answer — an absent branch or an unreachable host is not
/// proof the repository is uninitialised, so a caller that acts on Incomplete never acts on it.
/// </summary>
/// <param name="WholeRepository">2026-11-30-de1eb: an Incomplete answer about the repository as a whole — it still
/// carries the retired methodology directory — that replaces the per-file list.</param>
public sealed record RemoteBootstrapVerdict(
    RemoteBootstrapState State, IReadOnlyList<MissingBootstrapFile> Missing, string? Reason = null,
    string? WholeRepository = null)
{
    public static RemoteBootstrapVerdict Complete { get; } = new(RemoteBootstrapState.Complete, []);

    public static RemoteBootstrapVerdict Unknown(string reason) => new(RemoteBootstrapState.Unknown, [], reason);

    /// <summary>2026-11-30-de1eb: Incomplete for the whole repository, with the one sentence that says why.</summary>
    public static RemoteBootstrapVerdict Refused(string wholeRepository) =>
        new(RemoteBootstrapState.Incomplete, [], WholeRepository: wholeRepository);

    /// <summary>What is wrong, in words: the whole-repository reason alone, or one line per missing file.</summary>
    public IReadOnlyList<string> Problems() =>
        WholeRepository is { } whole ? [whole] : [.. Missing.Select(m => m.Describe())];

    public static RemoteBootstrapVerdict Of(IReadOnlyList<ContextProbeResult> contexts) =>
        contexts.All(c => c.Complete)
            ? Complete
            : new RemoteBootstrapVerdict(RemoteBootstrapState.Incomplete, [.. contexts.SelectMany(c => c.Missing())]);
}
