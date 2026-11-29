using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using Microsoft.AspNetCore.SignalR;

namespace AgentSmith.Server.Security;

/// <summary>
/// 2026-11-29-6a82: a SignalR connection authenticates once, at its handshake, so a token revoked while the socket is
/// open would keep invoking for the life of the connection. For a principal that came from a personal token this
/// filter reads the token's row on EVERY invocation and, once the token is revoked or expired, refuses the invocation
/// and closes the connection. A JWT's connection meets no lookup. Silent while the enforce switch is off, like
/// <see cref="HubPermissionFilter"/>, because then nothing is refused anywhere.
/// </summary>
internal sealed class PersonalTokenHubFilter(TokenAuthorityConfig auth, IPersonalTokenStore store, TimeProvider clock)
    : IHubFilter
{
    internal const string Refusal = "This personal access token was revoked or has expired; the connection is closed.";

    public async ValueTask<object?> InvokeMethodAsync(
        HubInvocationContext invocation, Func<HubInvocationContext, ValueTask<object?>> next)
    {
        if (auth.Enforce && invocation.Context.User?.PersonalTokenId() is { } id && !await IsLiveAsync(id, invocation))
        {
            invocation.Context.Abort();
            throw new HubException(Refusal);
        }
        return await next(invocation);
    }

    private async Task<bool> IsLiveAsync(string id, HubInvocationContext invocation) =>
        await store.FindAsync(id, invocation.Context.ConnectionAborted) is { } record && record.IsLiveAt(clock.GetUtcNow());
}
