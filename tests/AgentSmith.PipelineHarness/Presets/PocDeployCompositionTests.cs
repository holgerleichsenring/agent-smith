using System.IO.Compression;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Persistence;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.PipelineHarness.Composition;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Pocs.Import;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;

namespace AgentSmith.PipelineHarness.Presets;

/// <summary>
/// 2026-11-23-933db, real server composition: a person without a project uploads a PoC ZIP and starts it as a new PoC —
/// the server writes their binding and their poc- project through the real configuration store, the Poc row and its
/// revision, and queues poc-deploy; the run, built from the queued seeds, takes the archive in to a validated revision
/// with its port and files; 2026-11-23-933dc: then scans it and commits it to the source repo; 2026-11-23-933dd: and the
/// host's pipeline (faked) builds, scans and pushes it; 2026-11-23-c81eb: and its GitOps commit puts the
/// rendered deploy folder onto main; 2026-11-23-c81ec: and it follows the rollout on Argo CD (faked from main) to ready.
/// </summary>
[Trait("Category", "PipelineHarness")]
public sealed class PocDeployCompositionTests
{
    private const string LeesProject = "poc-lee";
    private const string Dockerfile = "FROM python:3.12-slim\nCOPY . .\nEXPOSE 8000\nCMD [\"python\", \"app.py\"]\n";

    [Fact]
    public async Task FirstImport_ProvisionsTheProject_AndPocDeployValidatesTheRevision()
    {
        await using var repo = await PocHarnessRepo.CreateAsync(); // 2026-11-23-933dc: the run now scans and commits
        if (repo is null) return;
        var queued = repo.Queued;
        await using var harness = RealCompositionHarness.Build(repo.Fixture(), repo.Override);
        await using var scope = harness.Services.CreateAsyncScope();
        var sp = scope.ServiceProvider;

        var (upload, refused) = await sp.GetRequiredService<PocUploadAdmission>().AdmitAsync(Lee, new PocUpload("todo.zip", Zip(), null), default);
        upload.Should().NotBeNull(refused?.Reason);
        var (started, notStarted) = await sp.GetRequiredService<PocImportLauncher>()
            .ImportAsync(Lee, upload!.UploadId, new PocImportRequest("new", null, "todo", "todo", null, false), default);
        started.Should().NotBeNull(notStarted?.Reason);

        sp.GetRequiredService<IConfigStore>().GetProjects().Should().ContainSingle(p => p.Id == "poc-lee")
            .Which.Repos.Should().Equal("poc-src");
        sp.GetRequiredService<RoleMappingSource>().Current().Mapping.ProjectBindings.Should().ContainSingle(b => b.Project == "poc-lee");
        var request = JsonSerializer.Deserialize<PipelineRequest>(JsonSerializer.Serialize(queued.Single()))!;
        (request.ProjectName, request.PipelineName).Should().Be(("poc-lee", PipelinePresets.PocDeployName));

        var runner = new PipelineRunner(harness.Services) { RepoOverride = repo.Repo };
        foreach (var (key, value) in request.Context!) runner.RequestContext[key] = value;
        var result = await runner.RunAsync(PipelinePresets.PocDeployName);

        result.IsSuccess.Should().BeTrue(result.Message);
        var revision = await sp.GetRequiredService<AgentSmithDbContext>().Set<PocRevision>().AsNoTracking().SingleAsync(r => r.PocId == started!.PocId);
        (revision.State, revision.Port).Should().Be((PocRevisionStates.Built, 8000), "933dd: the run ends after the image is pushed");
        revision.ManifestJson.Should().Contain("app.py");
        var pocKey = $"{started!.PocId}-todo"; // 2026-12-01-b518d: the technical key minted from the id and the title
        revision.CommitSha.Should().Be(await repo.OriginAsync("rev-parse", $"poc/main/poc-lee/{pocKey}"),
            "933dc: a clean revision is committed; 2026-12-01-ebf3a: on the PoC's own branch");
        repo.Build.Starts.Single().Ref.Should().Be($"poc/main/poc-lee/{pocKey}", "2026-12-01-ebf3a: the pipeline runs on the PoC's branch");
        revision.Digest.Should().Be(PocHarnessBuildHost.Digest, "933dd: the pushed digest the push job reported");
        repo.Build.Starts.Single().Inputs["sha"].Should().Be(revision.CommitSha);
        // 2026-12-01-3515a: a PoC without secret variables seals nothing — codeably delivers no pull secret.
        var seal = runner.LastContext!.Get<PocSealResult>(ContextKeys.PocSeal);
        (seal.Files.Count, seal.SealFingerprint).Should().Be((0, null));
        // 2026-11-23-c81eb: and commits the rendered PoC onto main (2026-12-01-f674: one file); a second run commits nothing.
        var head = await repo.OriginAsync("rev-parse", "main");
        (await repo.OriginAsync("show", $"main:deploy/{pocKey}.yaml")).Should().Contain($"@{PocHarnessBuildHost.Digest}").And.Contain("replicas: 1")
            .And.Contain("kind: HTTPRoute").And.NotContain("kind: SealedSecret");
        runner.LastContext!.Get<string>(ContextKeys.PocCommitSha).Should().Be(head);
        var poc = await sp.GetRequiredService<AgentSmithDbContext>().Set<Poc>().AsNoTracking().SingleAsync(p => p.Id == started!.PocId);
        (poc.Revision, poc.ImageDigest, poc.SealFingerprint).Should().Be((1, PocHarnessBuildHost.Digest, seal.SealFingerprint));
        // 2026-11-23-c81ec: and follows the rollout until the live Deployment carries this render — the PoC is ready.
        poc.State.Should().Be(PocStates.Ready);
        var rolled = await sp.GetRequiredService<AgentSmithDbContext>().Set<PocRevision>().AsNoTracking().SingleAsync(r => r.PocId == started!.PocId);
        (rolled.RolloutState, rolled.RolloutCommitSha).Should().Be((PocRolloutStates.Healthy, head));
        var reads = repo.Argo.Reads;
        var again = new PipelineRunner(harness.Services) { RepoOverride = repo.Repo };
        foreach (var (key, value) in request.Context!) again.RequestContext[key] = value;
        var second = await again.RunAsync(PipelinePresets.PocDeployName);
        second.IsSuccess.Should().BeTrue(second.Message);
        (await repo.OriginAsync("rev-parse", "main")).Should().Be(head, "the folder already holds the revision");
        (repo.Argo.Reads - reads).Should().Be(2, "a retried run commits nothing and settles on its first poll (the refresh, then one read)");
    }

    // 2026-11-23-c81ec: two PoCs deployed at once both land on main and both runs settle healthy, although each commit
    // moves the branch the other's follow reads — the follow judges its own folder's Deployment, never the sync revision.
    [Fact]
    public async Task TwoPocsDeployedAtOnce_BothLandOnMain_AndBothSettleHealthy()
    {
        await using var repo = await PocHarnessRepo.CreateAsync();
        if (repo is null) return;
        await using var harness = RealCompositionHarness.Build(repo.Fixture(), repo.Override);
        await using var scope = harness.Services.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var started = new List<long>();
        foreach (var name in new[] { "todo", "shop" })
        {
            var (upload, _) = await sp.GetRequiredService<PocUploadAdmission>().AdmitAsync(Lee, new PocUpload($"{name}.zip", Zip(), null), default);
            var (import, refused) = await sp.GetRequiredService<PocImportLauncher>()
                .ImportAsync(Lee, upload!.UploadId, new PocImportRequest("new", null, name, name, null, false), default);
            import.Should().NotBeNull(refused?.Reason);
            started.Add(import!.PocId);
        }
        var runs = repo.Queued.Select(request =>
        {
            var runner = new PipelineRunner(harness.Services) { RepoOverride = repo.Repo };
            foreach (var (key, value) in request.Context!) runner.RequestContext[key] = value;
            return runner.RunAsync(PipelinePresets.PocDeployName);
        }).ToList();

        var results = await Task.WhenAll(runs);

        results.Should().OnlyContain(r => r.IsSuccess, string.Join(" | ", results.Select(r => r.Message)));
        (await repo.OriginAsync("ls-tree", "--name-only", "main", "deploy/")).Should().Contain($"deploy/{started[0]}-todo.yaml").And.Contain($"deploy/{started[1]}-shop.yaml");
        var db = sp.GetRequiredService<AgentSmithDbContext>();
        (await db.Set<Poc>().AsNoTracking().Where(p => started.Contains(p.Id)).Select(p => p.State).ToListAsync()).Should().Equal(PocStates.Ready, PocStates.Ready);
    }

    [Fact]
    public async Task Import_ACriticalInTheImage_EndsBlockedAtTheImageStage()
    {
        await using var repo = await PocHarnessRepo.CreateAsync();
        if (repo is null) return;
        repo.Build.CriticalInImage = true;
        await using var harness = RealCompositionHarness.Build(repo.Fixture(), repo.Override);
        await using var scope = harness.Services.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var (upload, _) = await sp.GetRequiredService<PocUploadAdmission>().AdmitAsync(Lee, new PocUpload("todo.zip", Zip(), null), default);
        var (started, _) = await sp.GetRequiredService<PocImportLauncher>()
            .ImportAsync(Lee, upload!.UploadId, new PocImportRequest("new", null, "todo", "todo", null, false), default);
        var runner = new PipelineRunner(harness.Services) { RepoOverride = repo.Repo };
        foreach (var (key, value) in repo.Queued.Single().Context!) runner.RequestContext[key] = value;

        var result = await runner.RunAsync(PipelinePresets.PocDeployName);

        result.IsSuccess.Should().BeFalse();
        var revision = await sp.GetRequiredService<AgentSmithDbContext>().Set<PocRevision>().AsNoTracking().SingleAsync(r => r.PocId == started!.PocId);
        (revision.State, revision.BlockedStage).Should().Be((PocRevisionStates.Blocked, PocScanStages.Image));
        PocScanVerdict.FromJson(revision.ImageVerdictJson)!.Blocks.Should().ContainSingle(b => b.Id == "trivy:CVE-2024-933|openssl|3.0.1");
        (await sp.GetRequiredService<AgentSmithDbContext>().Set<Poc>().AsNoTracking().SingleAsync(p => p.Id == started!.PocId)).State
            .Should().Be(PocStates.Blocked);
    }

    [Fact]
    public async Task ActRun_AGivenRunId_IsTheRunsId_AndAnotherPresetIsRefusedInThePocProject()
    {
        await using var repo = await PocHarnessRepo.CreateAsync(); // 2026-11-23-933dc: the run now scans and commits
        if (repo is null) return;
        var queued = repo.Queued;
        await using var harness = RealCompositionHarness.Build(repo.Fixture(), repo.Override);
        await using var scope = harness.Services.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var (upload, _) = await sp.GetRequiredService<PocUploadAdmission>().AdmitAsync(Lee, new PocUpload("todo.zip", Zip(), null), default);
        var (started, _) = await sp.GetRequiredService<PocImportLauncher>()
            .ImportAsync(Lee, upload!.UploadId, new PocImportRequest("new", null, "todo", "todo", null, false), default);
        var acts = sp.GetRequiredService<AgentSmith.Server.Services.Acts.IActRun>();

        var deployed = await acts.RunAsync(LeesProject, PipelinePresets.PocDeployName, queued.Single().Context!, runId: started!.RunId);
        var code = await acts.RunAsync(LeesProject, PipelinePresets.CodeName, new Dictionary<string, object>());

        deployed.IsSuccess.Should().BeTrue(deployed.Message);
        var revision = await sp.GetRequiredService<AgentSmithDbContext>().Set<PocRevision>().AsNoTracking().SingleAsync(r => r.PocId == started.PocId);
        revision.RunId.Should().Be(started.RunId, "the run ran under the id the gate claimed");
        code.IsSuccess.Should().BeFalse();
        code.Message.Should().Contain("poc- projects run only the PoC presets");
    }

    private static ClaimsPrincipal Lee => new(new ClaimsIdentity(
        [new Claim("sub", "lee-sub"), new Claim(ClaimTypes.Name, "lee-sub"), new Claim("preferred_username", "lee")], "test"));

    private static byte[] Zip()
    {
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (path, text) in new[] { ("todo/Dockerfile", Dockerfile), ("todo/app.py", "print('hi')\n") })
            {
                using var entry = zip.CreateEntry(path).Open();
                entry.Write(Encoding.UTF8.GetBytes(text));
            }
        }
        return buffer.ToArray();
    }
}
