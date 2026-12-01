using AgentSmith.Contracts.Services;
using AgentSmith.Server.Extensions;
using AgentSmith.Tests.Architecture;
using FluentAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Tests.ConfigStudio;

/// <summary>
/// p0510: the split of ConfigStudioEndpoints into per-surface files is behaviour-
/// preserving, so the routes it maps are the proof. This reads the mapped endpoints
/// straight off the route builder — no server, no store — and asserts the same
/// verb/path pairs the single file produced, plus what has been mapped beside them
/// since (2026-09-14-620e's template-context picker is the fortieth, 2026-09-30-62baa's
/// model price list the forty-first, 2026-10-02-5f89b's two draft checks the
/// forty-sixth and forty-seventh, 2026-10-02-5f89c's discovery refresh the forty-eighth). The two file-length
/// assertions hold the other half of the spec: the split files stay under the limit
/// and none of them buys its way into the ratchet baseline.
/// </summary>
public sealed class ConfigStudioRouteSplitTests
{
    private const int MaxLines = 120;

    private static readonly string[] SplitFiles =
    [
        "AgentSmith.Server/Extensions/ConfigStudioEndpoints.cs",
        "AgentSmith.Server/Extensions/ConfigEntityRoutes.cs",
        "AgentSmith.Server/Extensions/ConfigCapabilityEndpoints.cs",
        "AgentSmith.Server/Extensions/ConfigDraftCheckEndpoints.cs",
        "AgentSmith.Server/Extensions/ConnectionDiscoveryEndpoints.cs",
        "AgentSmith.Server/Extensions/ConfigTransferEndpoints.cs",
        "AgentSmith.Server/Extensions/ConfigChangeEndpoints.cs",
        "AgentSmith.Server/Extensions/ConfigSettingsEndpoints.cs",
        "AgentSmith.Server/Services/Config/ConfigStudioWriteGuard.cs",
    ];

    private static readonly string[] EntityRoutes =
        ["agents", "trackers", "repos", "projects", "mcp-servers", "secrets", "connections", "design-sources"];

    [Fact]
    public void ConfigStudio_MappedRoutes_AreTheSameThirtyNineAfterTheSplit() =>
        MappedRoutes().Should().HaveCount(57); // 2026-11-17-f3a8d: + the four secret-value routes; 933de: + registry check (3515a: removed); 933dg: + certificate fetch; c81ec: + argo check; 9bd1: + settings default; ebf3b: + build check; ebf3c: + template check

    [Fact]
    public void ConfigStudio_MappedRoutes_KeepTheirVerbsAndPaths() =>
        MappedRoutes().Should().BeEquivalentTo(ExpectedRoutes());

    [Fact]
    public void FileLengthRatchet_NoConfigStudioFile_IsInTheBaseline() =>
        SplitFiles.Where(Baseline().Contains).Should().BeEmpty(
            "a file at or under the limit must not sit in file-length-baseline.tsv");

    [Fact]
    public void FileLengthRatchet_EveryNewConfigStudioFile_IsUnderTheLimit() =>
        SplitFiles
            .Select(f => (File: f, Lines: LinesOf(f)))
            .Where(f => f.Lines > MaxLines)
            .Should().BeEmpty($"the config studio split exists to fit every file in {MaxLines} lines");

    private static IReadOnlyList<string> ExpectedRoutes() =>
        [
            .. EntityRoutes.SelectMany(r => new[]
            {
                $"GET /api/config/{r}",
                $"POST /api/config/{r}",
                $"PUT /api/config/{r}/{{id}}",
                $"DELETE /api/config/{r}/{{id}}",
            }),
            "GET /api/config/capabilities",
            "GET /api/config/model-prices",
            "POST /api/config/projects/validate",
            "POST /api/config/trackers/validate",
            "GET /api/config/connections/{id}/repos",
            "POST /api/config/connections/{id}/discovery/refresh",
            "POST /api/config/connections/check",
            "POST /api/config/trackers/check",
            "POST /api/config/pocs/sealed-secrets-cert/fetch", // 2026-11-23-933dg
            "POST /api/config/pocs/argo/check", // 2026-11-23-c81ec
            "POST /api/config/pocs/build/check", // 2026-12-01-ebf3b
            "POST /api/config/pocs/template/check", // 2026-12-01-ebf3c
            "GET /api/config/projects/{project}/contexts",
            "GET /api/config/export.yml",
            "POST /api/config/import",
            "GET /api/config/changes",
            "POST /api/config/changes/{id}/revert",
            "GET /api/config/settings",
            "GET /api/config/settings/{type}",
            "GET /api/config/settings/{type}/default", // 2026-11-28-9bd1
            "PUT /api/config/settings/{type}",
            "GET /api/config/secret-values", "PUT /api/config/secret-values/{name}", // 2026-11-17-f3a8d
            "DELETE /api/config/secret-values/{name}", "POST /api/config/secret-values/rewrap",
        ];

    // Maps the real endpoints onto a bare host and reads them back. Route mapping
    // inspects every handler's parameters, so IConfigStore must be a KNOWN service
    // type; it never has to answer, because no request is made.
    private static IReadOnlyList<string> MappedRoutes()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ContentRootPath = AppContext.BaseDirectory,
            Args = [],
        });
        builder.Services.AddSingleton<IConfigStore>(_ =>
            throw new NotSupportedException("This host maps the studio routes; it never serves them."));

        using var app = builder.Build();
        app.MapConfigStudioEndpoints();

        return [.. ((IEndpointRouteBuilder)app).DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Select(e =>
                $"{e.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods.Single()} {e.RoutePattern.RawText}")];
    }

    private static IReadOnlySet<string> Baseline()
    {
        var path = Path.Combine(ArchitectureSources.TestSourceRoot, "Architecture", "file-length-baseline.tsv");
        return File.ReadAllLines(path)
            .Where(l => l.Length > 0 && !l.StartsWith('#'))
            .Select(l => l.Split('\t')[1])
            .ToHashSet(StringComparer.Ordinal);
    }

    private static int LinesOf(string relativePath) =>
        File.ReadLines(Path.Combine(ArchitectureSources.BackendRoot, relativePath)).Count();
}
