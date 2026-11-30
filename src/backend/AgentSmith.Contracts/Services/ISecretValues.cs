namespace AgentSmith.Contracts.Services;

/// <summary>
/// 2026-10-01-7f7aa: the credential values the configuration holds NOW, looked up at the
/// moment of use. A resolved record carries a secret's NAME and asks here for the value, so
/// nothing that caches a record ever holds a token; the masker asks here for every value, so
/// a secret added after startup is masked like one known at boot.
/// </summary>
public interface ISecretValues
{
    /// <summary>The value of the named secret, or null when it is unknown or empty.</summary>
    string? Resolve(string name);

    /// <summary>
    /// 2026-11-18-78efb: why the named secret's stored value cannot be opened, naming no value; null when it opened,
    /// when the environment holds a value, or when nothing is stored.
    /// </summary>
    string? Unreadable(string name);

    /// <summary>
    /// Every credential value currently configured — secrets and registry tokens. The same
    /// list instance is returned until the values change, so a caller can cache work on it.
    /// </summary>
    IReadOnlyList<string> All();

    /// <summary>
    /// 2026-11-30-9f35a: the values <paramref name="project"/> stores itself — masked only in that project's runs (the
    /// run mask frame names the project), never in <see cref="All"/>. Empty where no project value is known.
    /// </summary>
    IReadOnlyList<string> ProjectValues(string project) => [];

    /// <summary>2026-11-30-9f35a: every project's own values — what a flow outside any run's frame masks.</summary>
    IReadOnlyList<string> AllProjectValues() => [];

    /// <summary>
    /// 2026-11-30-9f35b: the value a PROJECT-OWNED site (a registry token, the machine's auth, a sandbox ${NAME}) of
    /// <paramref name="project"/> resolves <paramref name="name"/> to — the project's own value (names upper case), else
    /// the installation's. A project value that exists but does not open resolves to nothing, never to the installation's.
    /// Shared things (trackers, connections, agents) call <see cref="Resolve"/> and never see a project value.
    /// </summary>
    string? ResolveIn(string project, string name) => Resolve(name);

    /// <summary>2026-11-30-9f35b: where <see cref="ResolveIn"/> takes <paramref name="name"/> from, naming no value.</summary>
    Models.SecretSourceAnswer SourceIn(string project, string name) =>
        Resolve(name) is not null ? new(Models.SecretSource.Installation, false)
        : Unreadable(name) is not null ? new(Models.SecretSource.Unreadable, false) : Models.SecretSourceAnswer.Missing;
}
