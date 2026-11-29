using System.Security.Claims;
using AgentSmith.Contracts.Models.Access;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Server.Contracts;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Config;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;

namespace AgentSmith.Tests.Server.Auth.PersonalTokens;

/// <summary>
/// 2026-11-29-6a82: a token's scope only narrows. The resolver resolves the snapshot as for any bearer — the mapping,
/// person grants, project bindings, the admin grant — and then intersects global and per-project permissions with the
/// scope's bundle; identity.read stays.
/// </summary>
public sealed class PersonalTokenScopeTests
{
    private static readonly TokenAuthorityConfig Auth = new() { NameClaim = "sub" };

    [Fact]
    public void PersonalTokenScopes_AreTheBuiltInRoleBundles()
    {
        PersonalTokenScopes.All.Keys.Should().BeEquivalentTo(["read", "act", "admin"]);
        PersonalTokenScopes.All["read"].Should().Equal(BuiltInRoles.All[BuiltInRoles.Reader]);
        PersonalTokenScopes.All["act"].Should().Equal(BuiltInRoles.All[BuiltInRoles.Operator]);
        PersonalTokenScopes.All["admin"].Should().Equal(Permissions.All);
        PersonalTokenScopes.All["read"].Should().NotContain(Permissions.DialogWrite, "read reaches no conversation");
    }

    [Fact]
    public void PersonalToken_ReadScope_HoldsNoRunsControlThoughTheOwnerDoes()
    {
        var resolver = Resolver(new RoleMappingConfig());

        var owner = resolver.Resolve(ResolverUnderTest.Caller(Auth, ("sub", "o"), ("roles", BuiltInRoles.Operator)));
        var token = resolver.Resolve(Token(new RoleMappingConfig(), "read", [BuiltInRoles.Operator]));

        owner.Permissions.Should().Contain(Permissions.RunsControl);
        token.Permissions.Should().NotContain(Permissions.RunsControl)
            .And.Contain(Permissions.RunsRead).And.Contain(Permissions.IdentityRead);
    }

    [Fact]
    public void PersonalToken_AdminScope_NeverExceedsTheOwnersPermissions()
    {
        var resolver = Resolver(new RoleMappingConfig());

        var owner = resolver.Resolve(ResolverUnderTest.Caller(Auth, ("sub", "o"), ("roles", BuiltInRoles.Reader)));
        var token = resolver.Resolve(Token(new RoleMappingConfig(), "admin", [BuiltInRoles.Reader]));
        var unknownScope = resolver.Resolve(Token(new RoleMappingConfig(), "everything", [BuiltInRoles.Admin]));

        token.Permissions.Should().BeEquivalentTo(owner.Permissions, "a scope is intersected, never added");
        token.Permissions.Should().NotContain(Permissions.ConfigWrite);
        unknownScope.Permissions.Should().Equal(Permissions.IdentityRead);
    }

    [Fact]
    public void PersonalToken_ProjectBinding_IsNarrowedToo()
    {
        var mapping = ProjectBindingTests.Mapping(
            ProjectBindingTests.Binding("alpha", groups: ["alpha-team"], roles: [BuiltInRoles.Operator]));
        var resolver = Resolver(mapping);

        var token = resolver.Resolve(Token(mapping, "read", [], groups: ["alpha-team"]));

        token.ProjectPermissions["alpha"].Should().Contain(Permissions.RunsRead)
            .And.NotContain(Permissions.RunsControl).And.NotContain(Permissions.DialogWrite);
    }

    [Fact]
    public void PersonalToken_IsNotNotedAsAnObservation()
    {
        var observations = new Recorder();
        var resolver = ResolverUnderTest.Resolver(
            new RoleMappingSource(new StoredMappingStub(null), Auth), ResolverUnderTest.Grant(null), observations);

        resolver.Resolve(Token(new RoleMappingConfig(), "read", [BuiltInRoles.Reader]));

        observations.Noted.Should().BeEmpty("the owner was noted when they signed in");
    }

    [Fact]
    public void PersonalToken_Attribution_NamesTheTokenLabel()
    {
        var context = new DefaultHttpContext { User = Token(new RoleMappingConfig(), "act", []) };
        var signedIn = new DefaultHttpContext { User = ResolverUnderTest.Caller(Auth, ("sub", "owner")) };

        ConfigStudioWriteGuard.Attribution(context).Actor.Should().Be("owner (token ci agent)");
        ConfigStudioWriteGuard.Attribution(signedIn).Actor.Should().Be("owner");
    }

    [Fact]
    public void PersonalTokenClaims_OnAJwtIdentity_AreNotAToken()
    {
        var jwt = ResolverUnderTest.Caller(Auth, ("sub", "o"), (PersonalTokenClaims.Scope, "read"), (PersonalTokenClaims.Label, "x"));

        jwt.PersonalTokenScope().Should().BeNull("only the token handler's identity speaks for a token");
        jwt.PersonalTokenLabel().Should().BeNull();
        jwt.PersonalTokenId().Should().BeNull();
    }

    internal static ClaimsPrincipal Token(
        RoleMappingConfig mapping, string scope, string[] roles, string[]? groups = null) =>
        new PersonalTokenPrincipal(Auth, new RoleMappingSource(new StoredMappingStub(mapping), Auth)).Build(
            new PersonalTokenRecord("aaaaaaaaaaaaaaaa", "owner", "owner", "ci agent", scope, roles, groups ?? [], [],
                DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(1), null, null, null, "env:k"));

    private static CallerIdentityResolver Resolver(RoleMappingConfig mapping) =>
        ResolverUnderTest.Over(Auth, new StoredMappingStub(mapping));

    private sealed class Recorder : ICallerObservations
    {
        public List<ObservedCaller> Noted { get; } = [];

        public void Observe(ObservedCaller caller) => Noted.Add(caller);
    }
}
