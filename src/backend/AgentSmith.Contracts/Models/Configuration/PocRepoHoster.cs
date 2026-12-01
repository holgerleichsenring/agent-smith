namespace AgentSmith.Contracts.Models.Configuration;

/// <summary>2026-11-25-0873 (moved 2026-12-01-ebf3b): the host type of a PoC target's repo ref — a catalog name, or
/// connection/name of a configured connection, as PocTargetRepos resolves it; null when it names neither.</summary>
public static class PocRepoHoster
{
    public static RepoType? Of(AgentSmithConfig config, string reference)
    {
        ArgumentNullException.ThrowIfNull(config);
        if (config.Repos.FirstOrDefault(r => ConfigNames.Comparer.Equals(r.Key, reference)).Value is { } repo) return repo.Type;
        var slash = reference.IndexOf('/');
        return slash > 0 && config.Connections.FirstOrDefault(c => ConfigNames.Comparer.Equals(c.Key, reference[..slash])).Value is { } connection
            ? connection.Type : null;
    }
}
