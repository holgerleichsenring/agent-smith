using AgentSmith.Contracts.Models.Access;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Pocs.Makers;
using AgentSmith.Tests.Server.Auth;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;

namespace AgentSmith.Tests.Pocs.Makers;

/// <summary>
/// 2026-12-01-9351b: the people a PoC can be shared with are the observed callers whose roles hold pocs.write — by an app
/// role on the role claim, a mapped group, a person grant on the name claim or the environment admin grant; anyone else is
/// left out, and unenforced everyone seen is listed.
/// </summary>
public sealed class PocMakerCandidatesTests
{
    private static readonly TokenAuthorityConfig Auth = new() { Enforce = true, NameClaim = "preferred_username" };

    [Fact]
    public async Task ListAsync_RoleGroupPersonGrantOrAdminGrant_AreCandidates_AReaderIsNot()
    {
        var candidates = Candidates(Auth, grant: "sub:sub-env-admin");

        var people = (await candidates.ListAsync(default)).Select(p => p.Principal).ToList();

        people.Should().BeEquivalentTo(["sub-role", "sub-group", "sub-person", "sub-env-admin"]);
    }

    [Fact]
    public async Task ListAsync_NothingEnforced_EveryoneSeen() =>
        (await Candidates(new TokenAuthorityConfig { NameClaim = "preferred_username" }).ListAsync(default)).Should().HaveCount(5);

    private static PocMakerCandidates Candidates(TokenAuthorityConfig auth, string? grant = null)
    {
        var mapping = new RoleMappingConfig
        {
            RoleClaim = "roles", GroupClaim = "groups",
            GroupRoles = new() { ["makers"] = [BuiltInRoles.Poc], ["readers"] = [BuiltInRoles.Reader] },
            PersonGrants = [new() { Claim = "preferred_username", Value = "pat", Roles = [BuiltInRoles.Poc] }],
        };
        var source = new RoleMappingSource(new StoredMappingStub(mapping), auth);
        var access = ProjectScopeUnderTest.Access(auth, ResolverUnderTest.Over(auth, new StoredMappingStub(mapping)));
        return new PocMakerCandidates(new Observed(), source, ResolverUnderTest.Grant(grant), access, NullLogger<PocMakerCandidates>.Instance);
    }

    private sealed class Observed : IObservedCallerStore
    {
        private static readonly DateTimeOffset At = DateTimeOffset.UnixEpoch;

        public Task UpsertAsync(IReadOnlyList<ObservedCaller> callers, CancellationToken ct) => Task.CompletedTask;

        public Task<IReadOnlyList<ObservedCaller>> AllAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<ObservedCaller>>(
        [
            Caller("sub-role", "rita", roles: [BuiltInRoles.Poc]), Caller("sub-group", "gus", groups: ["makers"]),
            Caller("sub-person", "pat"), Caller("sub-env-admin", "eve"), Caller("sub-reader", "rob", groups: ["readers"]),
        ]);

        public Task<bool> RemoveAsync(string subject, CancellationToken ct) => Task.FromResult(false);

        public Task<int> RemoveSeenBeforeAsync(DateTimeOffset cut, CancellationToken ct) => Task.FromResult(0);

        private static ObservedCaller Caller(string sub, string name, string[]? roles = null, string[]? groups = null) =>
            new(sub, "preferred_username", name, roles ?? [], groups ?? [], false, At, At);
    }
}
