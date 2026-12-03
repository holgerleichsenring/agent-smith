using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using AgentSmith.Server.Extensions;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.SpecDialog;
using AgentSmith.Tests.Architecture;
using AgentSmith.Tests.TestHelpers;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AgentSmith.Tests.Server;

/// <summary>
/// p0503a: every route the server maps states which permission a caller needs, and a
/// route that states nothing fails here.
/// <para>
/// The assertion is a GOLDEN, not a count: a count is satisfied by the wrong permission
/// on the right route, so the table pins verb, pattern and permission list and a route
/// moving between permissions is a visible diff. Regenerate with
/// CODEABLY_WRITE_ROUTE_BASELINE=1 — and read the diff, because that is the review.
/// </para>
/// <para>
/// The environment is PINNED rather than inherited: DashboardApiExtensions.IsEnabled
/// reads CODEABLY_UI_API_ENABLED from the process on every call and caches nothing, so
/// a run that happened to see the dashboard API switched off would pass vacuously over
/// the unconditional routes alone. Hence the explicit set and the env-var collection.
/// </para>
/// </summary>
[Trait("TestProcess", "env-3")]
[Collection(EnvVarCollection.Name)]
public sealed class RoutePermissionGuardTests
{
    private const string GateEnvVar = "CODEABLY_UI_API_ENABLED";
    private const string BaselineFile = "route-permission-baseline.tsv";
    private const string WriteFlag = "CODEABLY_WRITE_ROUTE_BASELINE";

    private static readonly string[] EntityBasePaths =
    [
        "agents", "trackers", "repos", "projects", "mcp-servers", "secrets", "connections",
    ];

    [Fact]
    public void RouteGuard_EveryMappedRoute_DeclaresAPermissionOrAnAnonymousReason()
    {
        var undeclared = Undeclared(WholeTable());

        undeclared.Should().BeEmpty(
            "a route that states nothing is a route nobody can authorize. Chain "
            + ".Needs(...) or .Anonymous(reason) onto the map call.\n  "
            + string.Join("\n  ", undeclared));
    }

    [Fact]
    public void RouteGuard_TheRouteTable_MatchesTheGoldenMethodPathAndPermissionList()
    {
        var rows = Rows(WholeTable());
        if (Environment.GetEnvironmentVariable(WriteFlag) == "1")
        {
            File.WriteAllText(BaselinePath(), string.Join("\n", rows) + "\n");
            return;
        }

        rows.Should().Equal(
            Golden(),
            "the route table IS the permission table. A route that moved between "
            + $"permissions shows up here; regenerate {BaselineFile} deliberately.");
    }

    [Fact]
    public void RouteGuard_ARouteAddedWithoutADeclaration_Fails()
    {
        var withAStowaway = Enumerate(app =>
        {
            MapAsTheHostDoes(app);
            app.MapGet("/api/runs/{runId}/stowaway", () => Results.Ok());
        });

        Undeclared(withAStowaway).Should().ContainSingle()
            .Which.Should().Contain("/api/runs/{runId}/stowaway");
    }

    // 2026-10-25-0099a: the coarse gate opens an AcrossProjects route on a hold in ANY project and leaves the
    // filtering to the handler, so a handler that does not even take the caller's scope lists every project.
    [Fact]
    public void RouteGuard_EveryAcrossProjectsRoute_HandlerTakesTheCallerScope()
    {
        var unscoped = UnscopedAcrossRoutes(WholeTable());

        unscoped.Should().BeEmpty(
            "an AcrossProjects route lists for a caller bound to some projects only. Take CallerProjectScope "
            + "(or ProjectScopedCatalog) in the handler and filter before grouping.\n  " + string.Join("\n  ", unscoped));
    }

    [Fact]
    public void RouteGuard_AnAcrossProjectsRouteWithoutTheScope_IsNamed()
    {
        var withAStowaway = Enumerate(app =>
        {
            MapAsTheHostDoes(app);
            app.MapGet("/api/runs/stowaway-list", () => Results.Ok())
                .Needs(Permissions.RunsRead).InProject(ProjectFrom.AcrossProjects);
        });

        UnscopedAcrossRoutes(withAStowaway).Should().ContainSingle()
            .Which.Should().Be("GET /api/runs/stowaway-list");
    }

    // The twenty-eight routes MapEntity generates are the ones a hurried implementer
    // never touches, so they are named rather than counted "all covered".
    [Fact]
    public void RouteGuard_GeneratedEntityRoutes_AreTwentyEightAcrossTheSevenBasePaths()
    {
        var generated = WholeTable()
            .Where(fact => EntityBasePaths.Any(
                entity => fact.Pattern == $"/api/config/{entity}"
                          || fact.Pattern == $"/api/config/{entity}/{{id}}"))
            .ToList();

        generated.Should().HaveCount(28);
        generated.Should().OnlyContain(fact => fact.Permissions.Count == 1);
        generated.Select(fact => fact.Method).Distinct().Should()
            .BeEquivalentTo(["GET", "POST", "PUT", "DELETE"]);
    }

    [Fact]
    public void RouteGuard_TheSecretsEntityRoutes_CarryTheSecretsPermissions()
    {
        var secrets = WholeTable()
            .Where(fact => fact.Pattern.StartsWith("/api/config/secrets", StringComparison.Ordinal))
            .ToList();

        secrets.Should().HaveCount(4);
        secrets.Should().OnlyContain(fact =>
            fact.Permissions.Single() == Permissions.SecretsRead
            || fact.Permissions.Single() == Permissions.SecretsWrite);
        secrets.Should().NotContain(fact => fact.Permissions.Contains(Permissions.ConfigRead));
        secrets.Should().NotContain(fact => fact.Permissions.Contains(Permissions.ConfigWrite));
    }

    // 2026-10-13-9a59a: a regrouping of run rows, like /api/pull-requests — no new permission.
    [Fact]
    public void RoutePermission_TicketRoutes_NeedRunsRead()
    {
        Declaration("GET", "/api/tickets").Should().Equal(Permissions.RunsRead);
        Declaration("GET", "/api/tickets/{project}/{ticketId}").Should().Equal(Permissions.RunsRead);
    }

    // 2026-10-13-8762l: the review rounds are run records of the ticket's attempts and its approval.
    [Fact]
    public void RoutePermission_TicketReviews_NeedsRunsRead() =>
        Declaration("GET", "/api/tickets/{project}/{ticketId}/reviews").Should().Equal(Permissions.RunsRead);

    // 2026-10-13-8762p: reading the defaults is ticket state; deciding them starts work, like Retry.
    [Fact]
    public void RoutePermission_DefaultsRoutes_ReadAndControl()
    {
        Declaration("GET", "/api/tickets/{project}/{ticketId}/defaults").Should().Equal(Permissions.RunsRead);
        Declaration("POST", "/api/tickets/{project}/{ticketId}/defaults/verdicts").Should().Equal(Permissions.RunsControl);
    }

    // 2026-10-14-dbcei: a by-hand landing wakes and may start every ticket that requires it, like a Retry.
    [Fact]
    public void RoutePermissionGuard_LandedByHand_NeedsRunsControl() =>
        Declaration("POST", "/api/tickets/{project}/{ticketId}/landed-by-hand").Should().Equal(Permissions.RunsControl);

    // 2026-11-24-9dc0e: Try again on a refused refresh starts a refresh-base run, like a Retry.
    [Fact]
    public void RoutePermissionGuard_TicketRefreshBase_NeedsRunsControl() =>
        Declaration("POST", "/api/tickets/{project}/{ticketId}/refresh-base").Should().Equal(Permissions.RunsControl);

    // 2026-10-15-114fa: a close may close pull requests and tracker tickets, and a reopen undoes it.
    [Fact]
    public void RoutePermissionGuard_TicketCloseAndReopen_NeedRunsControl()
    {
        Declaration("POST", "/api/tickets/{project}/{ticketId}/close").Should().Equal(Permissions.RunsControl);
        Declaration("POST", "/api/tickets/{project}/{ticketId}/reopen").Should().Equal(Permissions.RunsControl);
    }

    // 2026-10-14-dbcen: a ticket's requires are ticket state, read like the list (2026-11-23-849e: the graph route is gone).
    [Fact]
    public void RoutePermissionGuard_TicketRequires_NeedRunsRead()
    {
        Declaration("GET", "/api/tickets/{project}/{ticketId}/requires").Should().Equal(Permissions.RunsRead);
    }

    // 2026-10-13-8762r: a mock is the conversation's own material, like its uploads.
    [Fact]
    public void RoutePermission_MockShot_NeedsDialogWrite() =>
        Declaration("GET", "/api/spec-dialog/conversations/{sessionId}/mocks/{specId}/{version:int}/shot").Should().Equal(Permissions.DialogWrite);

    [Fact]
    public void RoutePermission_MockHtml_NeedsDialogWrite() =>
        Declaration("GET", "/api/spec-dialog/conversations/{sessionId}/mocks/{specId}/{version:int}/html").Should().Equal(Permissions.DialogWrite);

    // 2026-10-13-8762s: ratifying a mock is the approve answer's act, so it needs the approve answer's permission.
    [Fact]
    public void RoutePermission_MockRatify_NeedsDialogWrite() =>
        Declaration("POST", "/api/spec-dialog/conversations/{sessionId}/mocks/{specId}/ratify").Should().Equal(Permissions.DialogWrite);

    // The config/secrets split holds for direct entity CRUD and leaks here: the change
    // feed carries the secret's id and changed field names, revert takes no type filter
    // at all, export serializes the secret entities, and import writes them.
    [Fact]
    public void RouteGuard_TheChangeFeedRevertExportAndImport_CarryBothPermissions()
    {
        Declaration("GET", "/api/config/changes").Should()
            .Equal(Permissions.ConfigRead, Permissions.SecretsRead);
        Declaration("POST", "/api/config/changes/{id}/revert").Should()
            .Equal(Permissions.ConfigWrite, Permissions.SecretsWrite);
        Declaration("GET", "/api/config/export.yml").Should()
            .Equal(Permissions.ConfigExport, Permissions.SecretsRead);
        Declaration("POST", "/api/config/import").Should()
            .Equal(Permissions.ConfigImport, Permissions.SecretsWrite);
    }

    // 2026-10-02-5f89b: the draft names any saved secret and any host; probe alone would let a
    // caller send an admin-held token to a host of their choosing.
    [Fact]
    public void Routes_DraftChecks_NeedConfigWriteAndDiagnosticsProbe()
    {
        Declaration("POST", "/api/config/connections/check").Should()
            .Equal(Permissions.ConfigWrite, Permissions.DiagnosticsProbe);
        Declaration("POST", "/api/config/trackers/check").Should()
            .Equal(Permissions.ConfigWrite, Permissions.DiagnosticsProbe);
    }

    // 2026-10-02-5f89c: Refresh now is an outbound call with the installation's credentials.
    [Fact]
    public void Routes_DiscoveryRefresh_NeedsDiagnosticsProbe()
    {
        Declaration("POST", "/api/config/connections/{id}/discovery/refresh").Should()
            .Equal(Permissions.DiagnosticsProbe);
        Declaration("GET", "/api/config/connections/{id}/repos").Should().Equal(Permissions.ConfigRead);
    }

    // 2026-10-15-4a4dd: the project names a caller may read — a list, filtered by caller.
    [Fact]
    public void RoutePermissionGuard_ProjectList_NeedsRunsRead() =>
        Declaration("GET", "/api/projects").Should().Equal(Permissions.RunsRead);

    // 2026-10-25-0099b: a period of ticket work is a regrouping of run rows, like the ticket list.
    [Fact]
    public void RoutePermissionGuard_Delivery_NeedsRunsRead() =>
        Declaration("GET", "/api/delivery").Should().Equal(Permissions.RunsRead);

    // 2026-10-02-5f89d: the init button's read of the live run is a run read — any viewer of
    // runs may see it; starting one still needs projects.init.
    [Fact]
    public void Routes_ProjectInitState_NeedsRunsRead()
    {
        Declaration("GET", "/api/projects/{name}/init").Should().Equal(Permissions.RunsRead);
        Declaration("POST", "/api/projects/{name}/init").Should().Equal(Permissions.ProjectsInit);
    }

    [Fact]
    public void RouteGuard_TheAnonymousRoutes_AreExactlyTheDeclaredSet()
    {
        var anonymous = WholeTable().Where(fact => fact.AnonymousReason is not null).ToList();

        anonymous.Select(fact => fact.Pattern).Should().BeEquivalentTo([
            "/health", "/health/live", "/health/ready", "/api/config/findings", "/api/openapi.json", // 747db: + live
            // 2026-08-27-729e: which build this installation runs, read by an operator
            // whose authority, database or configuration is the thing not answering.
            "/api/config/installation",
            // 2026-08-25-4530: what the server expects of a caller, read by a caller who
            // has nothing to present — which is the state this route explains.
            "/api/auth/requirements",
            "/slack/events", "/slack/interact", "/slack/commands", "/slack/options",
            "/api/teams/messages",
            "/webhook", "/webhook/github", "/webhook/gitlab", "/webhook/jira",
            // 2026-11-29-c7c2b: where an MCP client signs in, read before it holds a token.
            "/api/mcp/oauth-protected-resource",
            // 2026-12-03-2ab4b: the installation's look and logo, read by the shell before sign-in.
            "/api/theme", "/api/theme/logo",
        ]);
        anonymous.Should().OnlyContain(fact => fact.AnonymousReason!.Length > 0);
        anonymous.Should().OnlyContain(fact => fact.Permissions.Count == 0);
    }

    [Fact]
    public void RouteGuard_DashboardApiDisabled_EnumeratesOnlyTheUnconditionalRoutes()
    {
        var gated = WithGate("false", () => Enumerate(MapAsTheHostDoes));

        gated.Select(fact => fact.Pattern).Should().NotContain("/api/runs");
        gated.Select(fact => fact.Pattern).Should().Contain("/health");
        gated.Should().OnlyContain(fact => fact.AnonymousReason != null);
        gated.Should().HaveCount(15, // 2026-11-22-747db: + /health/live
            "everything left with the dashboard off is a machine caller, a probe, or a "
            + "read-out that must survive the subsystems it reports on");
    }

    // The seam resolves nothing: poisoning the configuration loader would throw for any
    // enumeration that built a handler's parameters, and /api/runs/{runId}/retry takes an
    // AgentSmithConfig. No database, no Redis and no spawner answer "what is mapped?".
    [Fact]
    public void RouteGuard_TheRouteTable_EnumeratesWithoutADatabaseOrARedis()
    {
        var facts = WithGate("true", () => ServerRouteTable.Facts(
            MapAsTheHostDoes,
            services =>
            {
                services.RemoveAll<IConfigurationLoader>();
                services.AddSingleton<IConfigurationLoader, ExplodingConfigurationLoader>();
            }));

        Rows(facts).Should().Equal(Golden());
    }

    private static void MapAsTheHostDoes(WebApplication app)
    {
        // Exactly what ServerHostFactory does, gate included.
        app.MapServerEndpoints();
        if (DashboardApiExtensions.IsEnabled) app.MapDashboardApi();
    }

    private static IReadOnlyList<RouteFact> WholeTable() =>
        WithGate("true", () => Enumerate(MapAsTheHostDoes));

    private static IReadOnlyList<RouteFact> Enumerate(Action<WebApplication> map) =>
        ServerRouteTable.Facts(map);

    private static IReadOnlyList<string> Declaration(string method, string pattern) =>
        WholeTable().Single(fact => fact.Method == method && fact.Pattern == pattern).Permissions;

    private static IReadOnlyList<string> Undeclared(IEnumerable<RouteFact> facts) =>
        [.. facts.Where(fact => !fact.IsDeclared).Select(fact => $"{fact.Method} {fact.Pattern}")
            .OrderBy(row => row, StringComparer.Ordinal)];

    private static IReadOnlyList<string> UnscopedAcrossRoutes(IEnumerable<RouteFact> facts) =>
        [.. facts.Where(fact => fact.Scope?.Wire == "across" && !TakesTheCallerScope(fact))
            .Select(fact => $"{fact.Method} {fact.Pattern}")
            .OrderBy(row => row, StringComparer.Ordinal)];

    private static bool TakesTheCallerScope(RouteFact fact) =>
        fact.Handler?.GetParameters().Any(p =>
            p.ParameterType == typeof(CallerProjectScope) || p.ParameterType == typeof(ProjectScopedCatalog)) == true;

    private static IReadOnlyList<string> Rows(IEnumerable<RouteFact> facts) =>
        [.. facts.Select(fact => fact.Row).OrderBy(row => row, StringComparer.Ordinal)];

    private static IReadOnlyList<string> Golden() =>
        [.. File.ReadAllLines(BaselinePath())
            .Where(line => line.Length > 0 && !line.StartsWith('#'))
            .OrderBy(line => line, StringComparer.Ordinal)];

    private static string BaselinePath() =>
        Path.Combine(ArchitectureSources.TestSourceRoot, "Server", BaselineFile);

    private static T WithGate<T>(string value, Func<T> read)
    {
        var previous = Environment.GetEnvironmentVariable(GateEnvVar);
        Environment.SetEnvironmentVariable(GateEnvVar, value);
        try { return read(); }
        finally { Environment.SetEnvironmentVariable(GateEnvVar, previous); }
    }

    private sealed class ExplodingConfigurationLoader : IConfigurationLoader
    {
        public ConfigFileReadFact? LastRead => null;

        public AgentSmithConfig LoadConfig(string configPath) =>
            throw new InvalidOperationException("the route table resolved a service");
    }
}
