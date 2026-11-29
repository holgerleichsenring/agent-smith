using AgentSmith.Contracts.Models.Access;
using AgentSmith.Contracts.Services;

namespace AgentSmith.Server.Services.Access;

/// <summary>
/// 2026-11-29-6a82: the token store of a graph with no relational persistence — the CLI composition and the route-table
/// guard. It holds no token, so every presented one is unknown, and it says why none can be issued.
/// </summary>
internal sealed class EmptyPersonalTokenStore : IPersonalTokenStore
{
    public string? Unavailable => "This server keeps no database, so it cannot keep a personal access token.";

    public Task AddAsync(PersonalTokenRecord record, string secret, CancellationToken ct) =>
        throw new InvalidOperationException(Unavailable);

    public Task<PersonalTokenLookup> VerifyAsync(string id, string secret, CancellationToken ct) =>
        Task.FromResult(new PersonalTokenLookup(PersonalTokenVerdict.Unknown, null));

    public Task<PersonalTokenRecord?> FindAsync(string id, CancellationToken ct) =>
        Task.FromResult<PersonalTokenRecord?>(null);

    public Task<IReadOnlyList<PersonalTokenRecord>> AllAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<PersonalTokenRecord>>([]);

    public Task<bool> RevokeAsync(string id, string by, DateTimeOffset at, CancellationToken ct) => Task.FromResult(false);

    public Task<int> RevokeOwnedByAsync(IReadOnlySet<string> owners, string by, DateTimeOffset at, CancellationToken ct) =>
        Task.FromResult(0);

    public Task TouchAsync(string id, DateTimeOffset at, CancellationToken ct) => Task.CompletedTask;

    public Task<PersonalTokenKeyCounts> KeyCountsAsync(DateTimeOffset now, CancellationToken ct) => Task.FromResult(new PersonalTokenKeyCounts(0, 0));
}
