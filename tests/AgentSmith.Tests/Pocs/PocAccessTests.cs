using System.Security.Claims;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Server.Security;
using AgentSmith.Tests.Server.Auth;
using FluentAssertions;
using static AgentSmith.Tests.Server.Auth.ProjectBindingTests;

namespace AgentSmith.Tests.Pocs;

/// <summary>
/// 2026-11-23-933da: who may act on a PoC. 2026-12-01-9351b: decided on the PoC — pocs.admin, or pocs.write plus being its
/// owner or a co-maker; a binding of its project alone admits nothing. Only the owner or an admin manages it (delete,
/// co-makers). An installation-wide reader reads every PoC and acts on none.
/// </summary>
public sealed class PocAccessTests
{
    private static readonly TokenAuthorityConfig Auth = new() { Enforce = true, NameClaim = "preferred_username" };
    private static readonly string[] Read = [Permissions.RunsRead];

    [Fact]
    public void HoldsByBindingIn_ConfiguredBinding_Holds_GoneProjectOrGlobalAlone_DoesNot()
    {
        var mapping = Mapping(Binding("poc-ann", groups: ["ann"]), Binding("poc-gone", groups: ["ann"]));
        mapping.GroupRoles["readers"] = [BuiltInRoles.Reader];
        var access = Access(mapping, "poc-ann");

        access.HoldsByBindingIn(Caller("ann"), Read, "POC-ANN").Should().BeTrue("project names fold case");
        access.HoldsByBindingIn(Caller("ann"), Read, "poc-gone").Should().BeFalse("the project left the configuration");
        access.HoldsByBindingIn(Caller("readers"), Read, "poc-ann").Should().BeFalse("a global hold is not a binding");
    }

    [Fact]
    public void MayAct_OwnerAndCoMaker_Act_ARemovedCoMakerOrABindingAlone_DoesNot()
    {
        var acts = new PocActAccess(Access(Makers(), "poc-ann", "poc-bob"));
        var poc = Shared("ann", "bob");

        acts.MayAct(Caller("ann"), poc).Should().BeTrue("the owner");
        acts.MayAct(Caller("bob"), poc).Should().BeTrue("a co-maker");
        poc.Makers.Clear();
        acts.MayAct(Caller("bob"), poc).Should().BeFalse("removed, bob is nobody to this PoC");
        acts.MayAct(Caller("ann"), Shared("cid")).Should().BeFalse("ann's binding of poc-ann does not make her a maker of cid's PoC there");
        acts.MayRead(Caller("ann"), Shared("cid")).Should().BeFalse();
    }

    [Fact]
    public void MayManage_OwnerOrAdmin_NotACoMaker()
    {
        var acts = new PocActAccess(Access(Makers(), "poc-ann"));
        var poc = Shared("ann", "bob");

        acts.MayManage(Caller("ann"), poc).Should().BeTrue();
        acts.MayManage(Caller("bob"), poc).Should().BeFalse("a co-maker neither deletes nor changes who makes it");
        acts.MayManage(Caller("admins"), poc).Should().BeTrue();
        acts.IsAdmin(Caller("ann")).Should().BeFalse();
    }

    [Fact]
    public void MayRead_AGlobalReader_ReadsEveryPoc_ActsOnNone()
    {
        var acts = new PocActAccess(Access(Makers(), "poc-ann"));

        acts.MayRead(Caller("readers"), Shared("cid")).Should().BeTrue();
        acts.MayAct(Caller("readers"), Shared("cid")).Should().BeFalse();
    }

    [Fact]
    public void MayAct_PocsAdmin_ActsEverywhere_NothingEnforced_EveryoneActs()
    {
        var mapping = Mapping();
        mapping.GroupRoles["admins"] = [BuiltInRoles.Admin];

        new PocActAccess(Access(mapping, "poc-ann")).MayAct(Caller("admins"), PocRows.Poc("todo", "poc-ann")).Should().BeTrue();
        new PocActAccess(ProjectScopeUnderTest.Access(new TokenAuthorityConfig(), null, "poc-ann"))
            .MayAct(new ClaimsPrincipal(), PocRows.Poc("todo", "poc-ann")).Should().BeTrue();
    }

    private static RoleMappingConfig Makers()
    {
        var mapping = Mapping(Binding("poc-ann", groups: ["ann"]), Binding("poc-bob", groups: ["bob"]));
        (mapping.GroupRoles["ann"], mapping.GroupRoles["bob"]) = ([BuiltInRoles.Poc], [BuiltInRoles.Poc]);
        (mapping.GroupRoles["readers"], mapping.GroupRoles["admins"]) = ([BuiltInRoles.Reader, BuiltInRoles.Poc], [BuiltInRoles.Admin]);
        return mapping;
    }

    // A PoC in poc-ann owned by the caller of <owner>'s group, with these co-makers.
    private static Poc Shared(string owner, params string[] coMakers)
    {
        var poc = PocRows.Poc("todo", "poc-ann");
        poc.Owner = $"{owner}-sub";
        poc.Makers = [.. coMakers.Select(m => new PocMaker { Principal = $"{m}-sub", Name = m })];
        return poc;
    }

    private static ProjectAccess Access(RoleMappingConfig mapping, params string[] configured) =>
        ProjectScopeUnderTest.Access(Auth, ResolverUnderTest.Over(Auth, new StoredMappingStub(mapping)), configured);

    private static ClaimsPrincipal Caller(string group) => ResolverUnderTest.Caller(Auth, ("groups", group), ("sub", $"{group}-sub"));
}
