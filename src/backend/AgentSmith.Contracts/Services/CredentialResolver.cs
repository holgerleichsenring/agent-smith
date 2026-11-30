using AgentSmith.Contracts.Exceptions;
using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Contracts.Services;

/// <summary>
/// 2026-10-02-5f89a: <see cref="ICredentialResolver"/> over <see cref="ISecretValues"/> — the
/// server's follows the config store, the CLI's is the file it loaded — so this class decides
/// only which secret an entity names and how its absence is said. While a configuration is being
/// materialized, its own secrets answer first (<see cref="IMaterializingSecrets"/>). The values
/// are reached through a function because the configuration they come from is itself built
/// through discovery, which asks here for its token.
/// <para>2026-11-25-9992h: a repository stamped with its project's machine identity answers the machine's token — a GitHub
/// App's installation token minted through <see cref="IMachineTokens"/> — so every act goes under the machine.</para>
/// </summary>
public sealed class CredentialResolver(
    Func<ISecretValues> secrets, IMaterializingSecrets inFlight, Func<string, string?>? environment = null,
    IMachineTokens? machineTokens = null)
    : ICredentialResolver
{
    private readonly Func<string, string?> _environment = environment ?? System.Environment.GetEnvironmentVariable;

    public CredentialResolver(ISecretValues secrets, Func<string, string?>? environment = null, IMachineTokens? machineTokens = null)
        : this(() => secrets, new MaterializingSecrets(), environment, machineTokens) { }

    public string For(RepoConnection repo) => repo.Machine is { } machine
        ? Machine(Target($"Repo '{repo.Name}'", repo.Url, machine), machine)
        : Resolve($"Repo '{repo.Name}'", repo.Auth);

    public string? MachineLogin(RepoConnection repo) =>
        repo.Machine is { IsGitHubApp: true } machine ? AppLogin(Target($"Repo '{repo.Name}'", repo.Url, machine), machine) : null;

    // 2026-11-25-d0e2: a GitHub App's installation token, a service principal's Entra token, or the bot's own secret.
    private string Machine(MachineTarget target, MachineIdentity machine)
    {
        var secret = MachineSecret(target, machine);
        if (machine.IsGitHubApp) return Tokens(target, machine).InstallationToken(target, machine, secret);
        return machine.IsAzurePrincipal ? Tokens(target, machine).PrincipalToken(target, machine, secret) : secret;
    }

    private string AppLogin(MachineTarget target, MachineIdentity machine) =>
        Tokens(target, machine).AppLogin(target, machine, MachineSecret(target, machine));

    // 2026-11-30-9f35b: a stamped machine is its project's, so its auth name resolves the project's own value first.
    private string MachineSecret(MachineTarget target, MachineIdentity machine) => machine.Project is { } project
        ? (string.IsNullOrWhiteSpace(machine.Auth) ? null : (inFlight.Current ?? secrets()).ResolveIn(project, machine.Auth))
          ?? throw new MissingCredentialException(target.Entity, machine.Auth)
        : Resolve(target.Entity, machine.Auth);

    private IMachineTokens Tokens(MachineTarget target, MachineIdentity machine) => machineTokens
        ?? throw new MachineCredentialException(target.Entity, machine.Auth, "this process mints no machine tokens");

    private static MachineTarget Target(string entity, string? url, MachineIdentity machine) =>
        new($"{entity} (machine identity '{machine.Name}')", url);

    public string For(ResolvedConnection connection) =>
        Resolve($"Connection '{connection.Name}'", connection.Auth);

    // 2026-11-25-0873: a tracker stamped with its project's machine writes under the machine, as a repository does.
    public string For(TrackerConnection tracker) => tracker.Machine is { } machine
        ? Machine(Target($"Tracker '{tracker.Name}'", tracker.Url, machine), machine)
        : Resolve($"Tracker '{tracker.Name}'", tracker.Auth);

    public string? MachineLogin(TrackerConnection tracker) => tracker.Machine is { IsGitHubApp: true } machine
        ? AppLogin(Target($"Tracker '{tracker.Name}'", tracker.Url, machine), machine)
        : null;

    public string? Named(string name) => Lookup(name).Value;

    public CredentialLookup Lookup(string name) => EnvironmentFirst.Lookup(name, _environment, inFlight.Current ?? secrets());

    private string Resolve(string entity, string secret) =>
        (string.IsNullOrWhiteSpace(secret) ? null : (inFlight.Current ?? secrets()).Resolve(secret))
        ?? throw new MissingCredentialException(entity, secret);
}
