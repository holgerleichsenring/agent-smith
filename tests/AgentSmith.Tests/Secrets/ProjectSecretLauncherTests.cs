using AgentSmith.Application.Services.Secrets;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using AgentSmith.Domain.Models;
using AgentSmith.Infrastructure.Core.Services.Configuration;
using AgentSmith.Server.Services.Acts;
using AgentSmith.Server.Services.ProjectSecrets;
using AgentSmith.Server.Services.Tickets;
using AgentSmith.Tests.Server.Auth;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Moq;

namespace AgentSmith.Tests.Secrets;

/// <summary>2026-11-30-9f35a: what the route checks before a project-secrets run starts — the config row, the rule, the
/// master key, and that the configuration resolves the project — none of which runs anything.</summary>
public sealed class ProjectSecretLauncherTests
{
    private const string Value = "a-secret-value-9f35a";
    private readonly Mock<IActRun> _runs = new();
    private readonly Mock<ISecretVault> _vault = new();
    private readonly Mock<IProjectConfigRows> _rows = new();
    private readonly StartupFindings _findings = new();
    private IReadOnlyList<ProjectSecretEntry> Set { get; } = [new("DB_URL", new SecretInput(Value))];

    public ProjectSecretLauncherTests()
    {
        _rows.Setup(r => r.IdOfAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(3);
        _vault.Setup(v => v.StatesAsync(It.IsAny<SecretScope>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
    }

    [Fact]
    public async Task ProjectSecretsRoute_NoMasterKey_Answers503WithoutRunning()
    {
        _vault.Setup(v => v.Unavailable).Returns("No master key is configured: set AGENTSMITH_SECRET_MASTER_KEY.");

        var (_, refusal) = await Launcher("alpha").RunAsync("alpha", Set, "ann", default);

        (refusal!.Status, refusal.Reason.Contains("AGENTSMITH_SECRET_MASTER_KEY")).Should().Be((StatusCodes.Status503ServiceUnavailable, true));
        Ran().Should().BeFalse();
    }

    [Fact]
    public async Task ProjectSecretsRoute_DroppedProject_Answers409NamingTheFinding()
    {
        _findings.Record(new StartupFinding(StartupSubsystems.Configuration, StartupFindingSeverity.Blocking,
            "Project 'gamma' names tracker 'gone', which no tracker defines.", Project: "gamma"));

        var (_, refusal) = await Launcher("alpha").RunAsync("gamma", Set, "ann", default);

        refusal!.Status.Should().Be(StatusCodes.Status409Conflict);
        refusal.Reason.Should().Contain("does not resolve project 'gamma'").And.Contain("names tracker 'gone'");
        Ran().Should().BeFalse();
    }

    [Fact]
    public async Task ProjectSecretsRoute_NoConfigRowOrABadName_RunsNothing()
    {
        _rows.Setup(r => r.IdOfAsync("nope", It.IsAny<CancellationToken>())).ReturnsAsync((long?)null);

        (await Launcher("alpha").RunAsync("nope", Set, "ann", default)).Refusal!.Status.Should().Be(StatusCodes.Status404NotFound);
        var (_, bad) = await Launcher("alpha").RunAsync("alpha", [new ProjectSecretEntry("db-url", new SecretInput(Value))], "ann", default);
        (bad!.Status, bad.Reason.Contains(Value)).Should().Be((StatusCodes.Status400BadRequest, false));
        Ran().Should().BeFalse();
    }

    [Fact]
    public async Task ProjectSecretsRoute_ARouteNameInAnotherCase_LooksUpTheConfiguredSpelling()
    {
        _rows.Setup(r => r.IdOfAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync((long?)null);
        _rows.Setup(r => r.IdOfAsync("Alpha", It.IsAny<CancellationToken>())).ReturnsAsync(3);
        _vault.Setup(v => v.Unavailable).Returns("no key");

        var (_, refusal) = await Launcher("Alpha").RunAsync("ALPHA", Set, "ann", default);

        refusal!.Status.Should().Be(StatusCodes.Status503ServiceUnavailable, "the row was found under the configured spelling");
        Spelling("Alpha").Of("alpha").Should().Be("Alpha");
        Spelling("Alpha").Of("other").Should().Be("other");
    }

    private bool Ran() => _runs.Invocations.Count > 0;

    private ProjectSecretLauncher Launcher(params string[] configured) => new(
        _runs.Object, new ProjectSecretRules(new SecretNameRule()), _vault.Object, _rows.Object, Spelling(configured), _findings);

    internal static ProjectSpelling Spelling(params string[] configured) => new(
        new TicketProjects(new ProjectScopeUnderTest.FixedLoader(ProjectScopeUnderTest.Configured(configured)), new ServerContext("x.yml")));
}
