using System.Text.Encodings.Web;
using AgentSmith.Contracts.Models.Access;
using AgentSmith.Contracts.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace AgentSmith.Server.Security;

/// <summary>
/// 2026-11-29-6a82: authenticates a personal access token. The row is read on EVERY request — no cache — so a
/// revocation holds on the next request on every replica. The secret is verified before anything about the row is
/// said, and each refusal is recorded so <c>GET /api/auth/requirements</c> names it; the token itself is never logged.
/// The ticket expires with the token, which is what closes a hub connection at that moment.
/// </summary>
internal sealed class PersonalTokenHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory loggers, UrlEncoder encoder,
    IPersonalTokenStore store, PersonalTokenPrincipal principals, RefusedToken refused, TimeProvider clock)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, loggers, encoder)
{
    // The observation buffer's window: a token in use is written at most this often.
    private static readonly TimeSpan TouchInterval = TimeSpan.FromMinutes(5); // not a limit: how often a last use is written

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (PresentedCredential.Read(Context) is not { IsPersonal: true } credential) return AuthenticateResult.NoResult();
        if (PersonalTokenText.Parse(credential.Token) is not { } text) return Refuse(TokenRefusals.Malformed);
        var lookup = await store.VerifyAsync(text.Id, text.Secret, Context.RequestAborted);
        var now = clock.GetUtcNow();
        if (Reason(lookup, now) is { } reason) return Refuse(reason);
        var record = lookup.Record!;
        await TouchAsync(record, now);
        var properties = new AuthenticationProperties { ExpiresUtc = record.Expires, IssuedUtc = record.Created };
        return AuthenticateResult.Success(new AuthenticationTicket(principals.Build(record), properties, Scheme.Name));
    }

    private static string? Reason(PersonalTokenLookup lookup, DateTimeOffset now) => lookup.Verdict switch
    {
        PersonalTokenVerdict.Unknown => TokenRefusals.PersonalUnknown,
        PersonalTokenVerdict.WrongSecret => TokenRefusals.PersonalSecret,
        PersonalTokenVerdict.RetiredKey => TokenRefusals.PersonalRetiredKey,
        _ when lookup.Record!.RevokedAt is not null => TokenRefusals.PersonalRevoked,
        _ when lookup.Record!.Expires <= now => TokenRefusals.PersonalExpired,
        _ => null,
    };

    private AuthenticateResult Refuse(string reason)
    {
        refused.Record(Context, reason);
        return AuthenticateResult.Fail(reason);
    }

    // Best effort: a last-used time nobody could write is a stale column, never a refused caller.
    private async Task TouchAsync(PersonalTokenRecord record, DateTimeOffset now)
    {
        if (record.LastUsed is { } last && now - last < TouchInterval) return;
        try
        {
            await store.TouchAsync(record.Id, now, Context.RequestAborted);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Logger.LogWarning(ex, "The last use of personal token {TokenId} could not be recorded", record.Id);
        }
    }
}
