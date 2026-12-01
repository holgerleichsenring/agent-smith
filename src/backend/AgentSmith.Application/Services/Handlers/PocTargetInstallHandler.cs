using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Pocs;
using AgentSmith.Application.Services.Pocs.GitOps;
using AgentSmith.Application.Services.Pocs.Pipeline;
using AgentSmith.Contracts.Commands;
using AgentSmith.Domain.Models;

namespace AgentSmith.Application.Services.Handlers;

/// <summary>
/// 2026-11-23-933dd: the step of a poc-target-install run — renders the build pipeline for the host of the target's
/// source repo and puts it on the default branch in one checkout-free write (<see cref="PocPipelineWrite"/>). The c81e
/// series extends this step with the app template and the ApplicationSet.
/// <para>2026-11-23-c81eb: then writes the default app template's absent files (<see cref="PocAppTemplateWrite"/>).</para>
/// <para>2026-11-23-c81ec: then upserted the target's ApplicationSet (retired by 2026-12-01-f674).</para>
/// <para>2026-12-01-ebf3a: the pipeline goes to the source repo; the app template is the
/// GitOps repo's (the source repo when gitops_repo is empty).</para>
/// <para>2026-12-01-f674: the ApplicationSet is retired — the operator's app-of-apps deploys each PoC's file — so Install
/// writes the pipeline and the app template only.</para>
/// <para>2026-12-01-ebf3b: on Azure DevOps the push credential is resolved before anything is written, and after the YAML
/// the pipeline poc-build-&lt;target&gt; is created or repointed and given it (<see cref="PocPipelineDefinition"/>).</para>
/// <para>2026-12-01-2e9e: a template folder in the deploy root appends the sync-scope warning (<see cref="PocTemplateSyncScope"/>).</para>
/// </summary>
public sealed class PocTargetInstallHandler(
    PocsConfigSource config, PocTargetRepos repos, PocPipelineTemplate template, PocPipelineWrite write, PocAppTemplateWrite appTemplate,
    PocPushCredential push, PocPipelineDefinition definition)
    : ICommandHandler<PocTargetInstallContext>
{
    public async Task<CommandResult> ExecuteAsync(PocTargetInstallContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        var all = config.All();
        if (all.Pocs.Targets.FirstOrDefault(t => string.Equals(t.Name, context.Target, StringComparison.OrdinalIgnoreCase)) is not { } target)
            return CommandResult.Fail($"A poc-target-install run needs a configured PoC target; '{context.Target}' is none of pocs.targets.");
        var (repo, unresolved) = repos.Source(all, target);
        if (repo is null) return CommandResult.Fail(unresolved!);
        var (gitops, unresolvedGitOps) = repos.GitOps(all, target);
        if (gitops is null) return CommandResult.Fail(unresolvedGitOps!);
        if (await appTemplate.RefusalAsync(gitops, target, all.Pocs.Gitops.MaxFolderFiles, cancellationToken) is { } noStarter)
            return CommandResult.Fail(noStarter); // 2026-12-01-ebf3c, d644b: before anything is written
        var pipeline = await PipelineAsync(repo, target, all.Pocs.Scan, cancellationToken);
        if (!pipeline.IsSuccess) return pipeline;
        var (written, said) = await appTemplate.WriteAsync(gitops, target, all.Pocs.Gitops, cancellationToken);
        if (PocTemplateSyncScope.Warning(target) is { } warning) said = $"{said} {warning}"; // 2026-12-01-2e9e
        return written ? CommandResult.Ok($"{pipeline.Message} {said}") : CommandResult.Fail($"{pipeline.Message} {said}");
    }

    // The pipeline file, then — on Azure DevOps — its definition with the push credential, resolved before any write.
    private async Task<CommandResult> PipelineAsync(
        Contracts.Models.Configuration.RepoConnection repo, Contracts.Models.Configuration.PocTargetConfig target,
        Contracts.Models.Configuration.PocScanConfig scan, CancellationToken ct)
    {
        IReadOnlyDictionary<string, string> secrets = new Dictionary<string, string>();
        if (repo.Type == Contracts.Models.Configuration.RepoType.AzureDevOps)
        {
            var (variables, missing) = push.Resolve(target);
            if (variables is null) return CommandResult.Fail($"The build pipeline of target '{target.Name}' was not written: {missing}.");
            secrets = variables;
        }
        var (file, refused) = template.Render(repo.Type, PocPipelineValues.Of(target, scan));
        if (file is null) return CommandResult.Fail($"The build pipeline of target '{target.Name}' was not written: {refused}.");
        var written = await write.WriteAsync(repo, target, file, ct);
        if (!written.IsSuccess) return written;
        var (ok, said) = await definition.EnsureAsync(repo, target, file.Path, secrets, ct);
        var message = said.Length == 0 ? written.Message : $"{written.Message} {said}";
        return ok ? CommandResult.Ok(message) : CommandResult.Fail(message);
    }
}
