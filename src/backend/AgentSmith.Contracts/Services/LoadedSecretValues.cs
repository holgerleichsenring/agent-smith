using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Contracts.Services;

/// <summary>
/// 2026-10-01-7f7aa: the secret values of ONE loaded configuration, fixed for its lifetime.
/// The CLI's answer — its configuration is a file read once per process, so there is nothing
/// to follow — and the snapshot <c>CurrentSecretValues</c> replaces whenever the server's
/// config store changes. Names match under <see cref="ConfigNames.Comparer"/>, the rule every
/// catalog reference is resolved by. 2026-11-30-9f35a: each project's own values are held apart —
/// never answered by <see cref="Resolve"/> nor listed in <see cref="All"/>.
/// </summary>
public sealed class LoadedSecretValues : ISecretValues
{
    private readonly Dictionary<string, string> _byName = new(ConfigNames.Comparer);
    private readonly Dictionary<string, string> _unreadable = new(ConfigNames.Comparer);
    private readonly Dictionary<string, IReadOnlyList<string>> _byProject = new(ConfigNames.Comparer);
    private readonly IReadOnlyList<string> _all;
    private readonly IReadOnlyList<string> _allProjects;

    public LoadedSecretValues(AgentSmithConfig config)
    {
        foreach (var (name, value) in config.Secrets) _byName.TryAdd(name, value);
        foreach (var (name, reason) in config.UnreadableSecrets) _unreadable.TryAdd(name, reason);
        foreach (var (project, values) in config.ProjectSecrets) _byProject.TryAdd(project, [.. values.Values]);
        _all = config.Secrets.Values
            .Concat(config.Projects.Values.SelectMany(p => p.Registries).Select(r => r.Token)) // 2026-11-25-9992d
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
}
