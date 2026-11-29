using System.Security.Claims;
using AgentSmith.Contracts.Models.Access;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Server.Hubs;
using AgentSmith.Server.Security;
using FluentAssertions;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Tests.Server.Auth.PersonalTokens;

/// <summary>
/// 2026-11-29-6a82: a socket authenticates once, so the filter reads a token's row on every invocation and closes the
/// connection once the token is revoked or expired. A JWT's invocation meets no lookup.
/// </summary>
public sealed class PersonalTokenHubFilterTests : IDisposable
{
    private const string Secret = "hub-secret";
    private readonly PersonalTokenStoreHarness _harness = new();
    private readonly string _key = PersonalTokenStoreHarness.NewKey();

    [Fact]
    public async Task PersonalToken_RevokedWhileAHubConnectionIsOpen_RefusesTheNextInvocation()
    {
        var store = _harness.Store(_key);
        await store.AddAsync(PersonalTokenStoreHarness.Record("aaaaaaaaaaaaaaaa"), Secret, CancellationToken.None);
        var filter = new PersonalTokenHubFilter(new TokenAuthorityConfig { Enforce = true }, store, TimeProvider.System);
        var caller = new Caller(Principal("aaaaaaaaaaaaaaaa"));

        var before = await Record.ExceptionAsync(() => InvokeAsync(filter, caller));
        await store.RevokeAsync("aaaaaaaaaaaaaaaa", "owner", DateTimeOffset.UtcNow, CancellationToken.None);
        var after = await Record.ExceptionAsync(() => InvokeAsync(filter, caller));

        before.Should().BeNull();
        after.Should().BeOfType<HubException>().Which.Message.Should().Be(PersonalTokenHubFilter.Refusal);
        caller.Aborted.Should().BeTrue("the connection closes with the token");
    }

    [Fact]
    public async Task InvokeMethodAsync_AJwtOrEnforceOff_MeetsNoLookup()
    {
        var store = _harness.Store(_key);
        var enforcing = new PersonalTokenHubFilter(new TokenAuthorityConfig { Enforce = true }, store, TimeProvider.System);
        var silent = new PersonalTokenHubFilter(new TokenAuthorityConfig { Enforce = false }, store, TimeProvider.System);

        var jwt = await Record.ExceptionAsync(() => InvokeAsync(enforcing, new Caller(
            ResolverUnderTest.Caller(new TokenAuthorityConfig(), ("sub", "someone")))));
        var unknownTokenEnforceOff = await Record.ExceptionAsync(() => InvokeAsync(silent, new Caller(Principal("zzzzzzzzzzzzzzzz"))));

        jwt.Should().BeNull();
        unknownTokenEnforceOff.Should().BeNull("nothing is refused while the switch is off");
    }

    private static Task InvokeAsync(IHubFilter filter, HubCallerContext caller) => filter.InvokeMethodAsync(
        new HubInvocationContext(caller, new ServiceCollection().BuildServiceProvider(), new NoHub(),
            typeof(JobsHub).GetMethod(nameof(JobsHub.SubscribeOverview))!, []),
        _ => ValueTask.FromResult<object?>(null)).AsTask();

    private static ClaimsPrincipal Principal(string id) => new(new ClaimsIdentity(
        [new Claim("sub", "owner"), new Claim(PersonalTokenClaims.TokenId, id)], PersonalTokenClaims.Scheme));

    public void Dispose() => _harness.Dispose();

    private sealed class NoHub : Hub;

    private sealed class Caller(ClaimsPrincipal user) : HubCallerContext
    {
        public bool Aborted { get; private set; }
        public override string ConnectionId => "6a82";
        public override string? UserIdentifier => null;
        public override ClaimsPrincipal? User => user;
        public override IDictionary<object, object?> Items { get; } = new Dictionary<object, object?>();
        public override IFeatureCollection Features { get; } = new FeatureCollection();
        public override CancellationToken ConnectionAborted => CancellationToken.None;
        public override void Abort() => Aborted = true;
    }
}
