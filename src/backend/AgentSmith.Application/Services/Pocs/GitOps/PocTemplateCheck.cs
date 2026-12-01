using AgentSmith.Application.Services.Pocs.Pipeline;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Providers;
using AgentSmith.Contracts.Services;
using Microsoft.Extensions.Logging;
using YamlDotNet.Core;

namespace AgentSmith.Application.Services.Pocs.GitOps;

/// <summary>
/// 2026-12-01-ebf3c: Check template — the unsaved target's GitOps repo resolved against the saved repos and connections,
/// its template read at the default branch head and filled for an example PoC (<see cref="PocTemplateExample"/>) by the
/// render a deploy uses, then checked item by item (<see cref="PocTemplateChecklist"/>). Read-only. It never refuses: a
/// repo that does not resolve, a template that cannot be read or filled, or a host error answers no files and one ⚠
/// item saying why.
/// </summary>
public sealed class PocTemplateCheck(
    PocsConfigSource config, PocTargetRepos repos, ISourceProviderFactory sources, PocTemplateRead read, PocAppRender render,
    PocTemplateExample example, PocTemplateChecklist checklist, ILogger<PocTemplateCheck> logger) : IPocTemplateCheck
{
    public async Task<PocTemplateCheckReport> RunAsync(PocTemplateCheckRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var target = request.Target;
        try
        {
            var all = config.All();
            var (repo, unresolved) = repos.GitOps(all, target);
            if (repo is null) return Broken(unresolved!);
            var provider = sources.Create(repo);
            var branch = await provider.GetDefaultBranchAsync(cancellationToken);
            var (template, unreadable) = await read.ReadAsync(provider, branch, target, all.Pocs.Gitops.MaxFolderFiles, cancellationToken);
            if (template is null) return Broken(unreadable!);
            var input = example.For(target);
            var (rendered, refused) = render.Render(template, input);
            if (rendered is null) return Broken(refused!);
            return new([.. rendered.Files.Select(f => new PocTemplateCheckFile(f.Name, f.Content))], checklist.Check(template, rendered, input));
        }
        catch (Exception ex) when (ex is HttpRequestException or InvalidOperationException or YamlException or ArgumentException)
        {
            logger.LogInformation(ex, "The template of PoC target {Target} could not be checked", target.Name);
            return Broken(ex.Message);
        }
    }

    private static PocTemplateCheckReport Broken(string why) =>
        new([], [new PocTemplateCheckItem("template", false, $"The template could not be filled: {why}")]);
}
