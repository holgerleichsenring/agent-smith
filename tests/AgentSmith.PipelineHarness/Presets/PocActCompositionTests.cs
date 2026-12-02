using System.IO.Compression;
using System.Security.Claims;
using System.Text;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.PipelineHarness.Composition;
using AgentSmith.Server.Services.Pocs.Import;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.PipelineHarness.Presets;

/// <summary>
/// 2026-11-23-c81ed, real server composition: after poc-deploy put a PoC on main and it settled ready, poc-stop commits
/// replicas 0 to the deploy folder and the faked Argo (read from main) settles it stopped; poc-start commits replicas 1
/// and it settles ready again; poc-delete removes the folder, the Application goes and the PoC is undeployed with its address
/// kept (2026-12-02-765fb); a rollback deploys revision 1 again; poc-remove removes the file and deletes the PoC's rows.
/// Each act is one commit on main; the source folder stays.
/// </summary>
[Trait("Category", "PipelineHarness")]
public sealed class PocActCompositionTests
{
    [Fact]
    public async Task StopStartDeleteRedeployRemove_EachIsOneCommit_AndEachSettles()
    {
        await using var repo = await PocHarnessRepo.CreateAsync();
        if (repo is null) return;
        await using var harness = RealCompositionHarness.Build(repo.Fixture(), repo.Override);
        await using var scope = harness.Services.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var pocId = await DeployAsync(sp, harness.Services, repo);
        var key = $"{pocId}-todo"; // 2026-12-01-b518d: the technical key minted from the id and the title

        await ActAsync(harness.Services, repo, PipelinePresets.PocStopName, pocId);
        (await repo.OriginAsync("show", $"main:deploy/{key}.yaml")).Should().Contain("replicas: 0");
        (await RowAsync(sp, pocId)).State.Should().Be(PocStates.Stopped);

        await ActAsync(harness.Services, repo, PipelinePresets.PocStartName, pocId);
        (await repo.OriginAsync("show", $"main:deploy/{key}.yaml")).Should().Contain("replicas: 1");
        (await RowAsync(sp, pocId)).State.Should().Be(PocStates.Ready);

        var head = await repo.OriginAsync("rev-parse", "main");
        await ActAsync(harness.Services, repo, PipelinePresets.PocDeleteName, pocId);
        (await repo.OriginAsync("rev-list", "--count", $"{head}..main")).Trim().Should().Be("1", "a delete is one commit");
        (await repo.OriginAsync("ls-tree", "-r", "--name-only", "main")).Should().NotContain($"deploy/{key}");
        // 2026-12-01-ebf3a: the source lives on the PoC's branch; a local repository's branches are not deleted by codeably.
        (await repo.OriginAsync("ls-tree", "-r", "--name-only", $"poc/main/{key}")).Should().Contain("app.py");
        var deleted = await RowAsync(sp, pocId);
        (deleted.State, deleted.LiveName, deleted.Revision).Should().Be((PocStates.Undeployed, deleted.Address, (int?)null));

        await ActAsync(harness.Services, repo, PipelinePresets.PocRollbackName, pocId, revision: 1); // 2026-12-02-765fb: the redeploy
        var redeployed = await RowAsync(sp, pocId);
        (redeployed.State, redeployed.Revision, redeployed.Replicas).Should().Be((PocStates.Ready, 1, 1));

        await ActAsync(harness.Services, repo, PipelinePresets.PocRemoveName, pocId);
        (await repo.OriginAsync("ls-tree", "-r", "--name-only", "main")).Should().NotContain($"deploy/{key}");
        var db = sp.GetRequiredService<AgentSmithDbContext>();
        (await db.Set<Poc>().AsNoTracking().AnyAsync(p => p.Id == pocId)).Should().BeFalse();
        (await db.Set<PocRevision>().AsNoTracking().AnyAsync(r => r.PocId == pocId)).Should().BeFalse();
        (await db.Set<PocAuditEntry>().AsNoTracking().AnyAsync(e => e.PocId == pocId)).Should().BeFalse();
    }

    private static async Task ActAsync(IServiceProvider services, PocHarnessRepo repo, string preset, long pocId, int? revision = null)
    {
        var before = await repo.OriginAsync("rev-parse", "main");
        var runner = new PipelineRunner(services) { RepoOverride = repo.Repo };
        runner.RequestContext[ContextKeys.PocId] = pocId.ToString(System.Globalization.CultureInfo.InvariantCulture);
        runner.RequestContext[ContextKeys.PocActor] = "lee-sub";
        if (revision is { } n) runner.RequestContext[ContextKeys.PocRevision] = n.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var result = await runner.RunAsync(preset);
        result.IsSuccess.Should().BeTrue($"{preset}: {result.Message}");
        (await repo.OriginAsync("rev-list", "--count", $"{before}..main")).Trim().Should().Be("1", $"{preset} is one commit on main");
    }

    internal static async Task<long> DeployAsync(IServiceProvider sp, IServiceProvider services, PocHarnessRepo repo)
    {
        var (upload, _) = await sp.GetRequiredService<PocUploadAdmission>().AdmitAsync(Lee, new PocUpload("todo.zip", Zip(), null), default);
        var (started, refused) = await sp.GetRequiredService<PocImportLauncher>()
            .ImportAsync(Lee, upload!.UploadId, new PocImportRequest("new", null, "todo", "todo", null, false), default);
        started.Should().NotBeNull(refused?.Reason);
        var runner = new PipelineRunner(services) { RepoOverride = repo.Repo };
        foreach (var (key, value) in repo.Queued.Single().Context!) runner.RequestContext[key] = value;
        var result = await runner.RunAsync(PipelinePresets.PocDeployName);
        result.IsSuccess.Should().BeTrue(result.Message);
        (await RowAsync(sp, started!.PocId)).State.Should().Be(PocStates.Ready);
        return started.PocId;
    }

    private static Task<Poc> RowAsync(IServiceProvider sp, long pocId) =>
        sp.GetRequiredService<AgentSmithDbContext>().Set<Poc>().AsNoTracking().SingleAsync(p => p.Id == pocId);

    private static ClaimsPrincipal Lee => new(new ClaimsIdentity(
        [new Claim("sub", "lee-sub"), new Claim(ClaimTypes.Name, "lee-sub"), new Claim("preferred_username", "lee")], "test"));

    private static byte[] Zip()
    {
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (path, text) in new[] { ("todo/Dockerfile", "FROM python:3.12-slim\nCOPY . .\nEXPOSE 8000\nCMD [\"python\", \"app.py\"]\n"), ("todo/app.py", "print('hi')\n") })
            {
                using var entry = zip.CreateEntry(path).Open();
                entry.Write(Encoding.UTF8.GetBytes(text));
            }
        }
        return buffer.ToArray();
    }
}
