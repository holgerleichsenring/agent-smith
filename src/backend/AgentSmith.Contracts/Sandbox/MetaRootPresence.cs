namespace AgentSmith.Contracts.Sandbox;

/// <summary>
/// 2026-11-30-de1eb: which methodology directory a repository declares its contexts under, as its host serves it —
/// the current one (or none at all), only the retired one, or both. Anything but <see cref="Current"/> refuses a run
/// and a filing until init has moved the retired directory.
/// </summary>
public enum MetaRootPresence
{
    Current,
    RetiredOnly,
    Both,
}
