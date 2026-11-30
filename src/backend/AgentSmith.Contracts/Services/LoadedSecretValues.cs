using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Contracts.Services;

/// <summary>
/// 2026-10-01-7f7aa: the secret values of ONE loaded configuration, fixed for its lifetime.
/// The CLI's answer — its configuration is a file read once per process, so there is nothing
/// to follow — and the snapshot <c>CurrentSecretValues</c> replaces whenever the server's
/// config store changes. Names match under <see cref="ConfigNames.Comparer"/>, the rule every
/// catalog reference is resolved by. 2026-11-30-9f35a: each project's own values are held apart —
/// never answered by <see cref="Resolve"/> nor listed in <see cref="All"/>; 2026-11-30-9f35b: a project-owned site
/// asks <see cref="ResolveIn"/>, project first, and a registry token taken from a project value stays out of All().
/// </summary>
public sealed class LoadedSecretValues : ISecretValues
{
    private readonly Dictionary<string, string> _byName = new(ConfigNames.Comparer);
    private readonly Dictionary<string, string> _unreadable = new(ConfigNames.Comparer);
    private readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> _projects;
    private readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> _projectUnreadable;
    private readonly Dictionary<string, IReadOnlyList<string>> _byProject = new(ConfigNames.Comparer);
    private readonly IReadOnlyList<string> _all;
    private readonly IReadOnlyList<string> _allProjects;

    public LoadedSecretValues(AgentSmithConfig config)
    {
        foreach (var (name, value) in config.Secrets) _byName.TryAdd(name, value);
        foreach (var (name, reason) in config.UnreadableSecrets) _unreadable.TryAdd(name, reason);
        (_projects, _projectUnreadable) = (ConfigNames.KeyedByName(config.ProjectSecrets), ConfigNames.KeyedByName(config.ProjectUnreadableSecrets));
        foreach (var (project, values) in _projects) _byProject.TryAdd(project, [.. values.Values]);
        _all = config.Secrets.Values
            .Concat(config.Projects.Values.SelectMany(InstallationTokens)) // 2026-11-25-9992d
            .Where(v => !string.IsNullOrEmpty(v))
            .ToList();
        _allProjects = [.. _byProject.Values.SelectMany(v => v)];
    }

    public string? Resolve(string name) =>
        _byName.TryGetValue(name, out var value) && !string.IsNullOrEmpty(value) ? value : null;

    public string? Unreadable(string name) => _unreadable.GetValueOrDefault(name);

    public IReadOnlyList<string> All() => _all;

    public IReadOnlyList<string> ProjectValues(string project) => _byProject.GetValueOrDefault(project) ?? [];

    public IReadOnlyList<string> AllProjectValues() => _allProjects;

    public string? ResolveIn(string project, string name) => SourceIn(project, name).Source switch
    {
        SecretSource.Project => _projects[project][name.ToUpperInvariant()],
        SecretSource.Installation => Resolve(name),
        _ => null,
    };

    public SecretSourceAnswer SourceIn(string project, string name)
    {
        var key = name.ToUpperInvariant();
        var shadows = Resolve(name) is not null;
        if (Own(_projects, project, key) is { Length: > 0 }) return new SecretSourceAnswer(SecretSource.Project, shadows);
        if (Own(_projectUnreadable, project, key) is not null) return new SecretSourceAnswer(SecretSource.Unreadable, shadows);
        if (shadows) return new SecretSourceAnswer(SecretSource.Installation, false);
        return Unreadable(name) is not null ? new SecretSourceAnswer(SecretSource.Unreadable, false) : SecretSourceAnswer.Missing;
    }

    private static string? Own(IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> map, string project, string key) =>
        map.TryGetValue(project, out var names) ? names.GetValueOrDefault(key) : null;

    // 2026-11-30-9f35b: a registry token taken from its project's own value is masked by that project's run frame only.
    private IEnumerable<string> InstallationTokens(ResolvedProject project)
    {
        var own = _byProject.GetValueOrDefault(project.Name) ?? [];
        return project.Registries.Select(r => r.Token).Where(token => !own.Contains(token, StringComparer.Ordinal));
    }
}
