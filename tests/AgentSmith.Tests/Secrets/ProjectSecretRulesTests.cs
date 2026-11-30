using AgentSmith.Application.Services.Admin;
using AgentSmith.Application.Services.Pocs.Variables;
using AgentSmith.Application.Services.Secrets;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Services;
using AgentSmith.Server.Services.ProjectSecrets;
using FluentAssertions;
using Moq;

namespace AgentSmith.Tests.Secrets;

/// <summary>2026-11-30-9f35a: the project scope's text and kind, the one name rule shared with PoC variables, the
/// project write's rule, and SecretWrite in a project's scope.</summary>
public sealed class ProjectSecretRulesTests
{
    private const string Value = "a-secret-value-9f35a";
    private readonly ProjectSecretRules _rules = new(new SecretNameRule());

    [Fact]
    public void SecretScope_Project_RoundTripsThroughParseAndFitsTheColumn()
    {
        var scope = SecretScope.Project(long.MaxValue);

        SecretScope.Parse(scope.Text).Should().Be(scope);
        scope.Text.Length.Should().BeLessThanOrEqualTo(SecretScope.MaxLength);
        (scope.Kind, scope.ProjectEntityId, scope.PocId).Should().Be((SecretScopeKind.Project, long.MaxValue, (long?)null));
        SecretScope.Parse("project:x").Should().BeNull();
    }

    [Fact]
    public void SecretScope_Project_IsNotInstallation()
    {
        SecretScope.Project(7).IsInstallation.Should().BeFalse();
        SecretScope.Project(7).Should().NotBe(SecretScope.Poc(7));
        SecretScope.Installation.IsInstallation.Should().BeTrue();
    }

    [Fact]
    public void SecretNameRule_SharedByPocAndProject_NamesTheRuleNotTheValue()
    {
        var project = _rules.Problems([new ProjectSecretEntry("db_url", new SecretInput(Value))], []);
        var poc = new PocVariableRules(new SecretNameRule())
            .Problems([new PocVariableEntry("db_url", PocVariableKinds.Secret, new SecretInput(Value))], [], new PocVariablesConfig());

        project.Should().ContainSingle().Which.Should().Contain("'db_url' is no project secret name").And.Contain(SecretNameRule.Pattern).And.NotContain(Value);
        poc.Should().ContainSingle().Which.Should().Contain("'db_url' is no PoC variable name").And.Contain(SecretNameRule.Pattern);
    }

    [Fact]
    public void ProjectSecretRules_ShortValueTwiceNamedAndAbsentDelete_AreEachNamed()
    {
        var problems = _rules.Problems(
            [new ProjectSecretEntry("SHORT", new SecretInput("12345")), new ProjectSecretEntry("TWICE", new SecretInput(Value)),
             new ProjectSecretEntry("TWICE", null), new ProjectSecretEntry("GONE", null)], ["TWICE"]);

        problems.Should().HaveCount(3);
        problems.Should().Contain(p => p.Contains("SHORT must be at least 6 characters"))
            .And.Contain(p => p.Contains("TWICE is named 2 times")).And.Contain(p => p.Contains("no secret GONE to delete"));
        _rules.Problems([new ProjectSecretEntry("DB_URL", new SecretInput(Value))], []).Should().BeEmpty();
        _rules.Problems([], []).Should().ContainSingle();
    }

    [Fact]
    public void ProjectSecretEntries_Of_SetsThenDeletes_AndNamesNoValue()
    {
        var entries = new ProjectSecretEntries().Of(new ProjectSecretsRequest([new ProjectSecretInput("DB_URL", Value)], ["OLD"]));

        entries.Select(e => (e.Name, e.IsDelete)).Should().Equal(("DB_URL", false), ("OLD", true));
        entries[0].Value!.Reveal().Should().Be(Value);
        string.Join(",", entries).Should().NotContain(Value);
        new ProjectSecretWrite(3, entries, "ann").ToString().Should().NotContain(Value);
        new ProjectSecretEntries().Of(null).Should().BeEmpty();
        new ProjectSecretEntries().Of(new ProjectSecretsRequest([null!], null)).Single().Name.Should().BeEmpty("a null entry is refused by the rule, never a 500");
    }

    [Fact]
    public async Task NoProjectConfigRows_AndTheStepsBuilder_NameNoRowAndCarryTheSeed()
    {
        (await new NoProjectConfigRows().IdOfAsync("alpha", default)).Should().BeNull();
        var pipeline = new AgentSmith.Contracts.Commands.PipelineContext();

        var context = new AgentSmith.Application.Services.Builders.WriteProjectSecretsContextBuilder()
            .Build(null!, new ResolvedProject { Name = "alpha" }, pipeline);

        context.Should().BeOfType<AgentSmith.Application.Models.WriteProjectSecretsContext>()
            .Which.Should().Match<AgentSmith.Application.Models.WriteProjectSecretsContext>(c => c.Pipeline == pipeline && c.Project.Name == "alpha");
    }

    [Fact]
    public async Task SecretWrite_ProjectScope_NeverAddsACatalogSecret()
    {
        var vault = new Mock<ISecretVault>();
        var store = new Mock<IConfigStore>();
        store.Setup(s => s.GetSecrets()).Returns([]);

        var report = await new SecretWrite(vault.Object, store.Object).RunAsync(
            new SecretWriteRequest("DB_URL", SecretWriteRequest.Set, new SecretInput(Value), "ann", SecretScope.Project(3)), "run-1", default);

        report.Written.Should().BeTrue();
        report.Line.Should().NotContain(Value);
        store.Verify(s => s.UpsertSecret(It.IsAny<SecretEntity>(), It.IsAny<ChangeAttribution>()), Times.Never);
        vault.Verify(v => v.SetAsync(SecretScope.Project(3), "DB_URL", It.IsAny<SecretInput>(), "ann", It.IsAny<CancellationToken>()));
    }
}
