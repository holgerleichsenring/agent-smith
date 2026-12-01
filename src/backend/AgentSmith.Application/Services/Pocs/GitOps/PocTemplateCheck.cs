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
/// render a deploy uses, then checked item by item (<see cref="PocTemplateChecklist"/>). 2026-12-01-f674: it answers the one file a
/// deploy would write, &lt;deploy_root&gt;/example.yaml, with the example's sealed document. Read-only. It never refuses: a
/// repo that does not resolve, a template that cannot be read or filled, or a host error answers no files and one ⚠
/// item saying why.
/// </summary>
public sealed class PocTemplateCheck(
    PocsConfigSource config, PocTargetRepos repos, ISourceProviderFactory sources, PocTemplateRead read, PocAppRender render,
    PocTemplateExample example, PocTemplateChecklist checklist, PocDeployFile file, PocSealedDocuments sealedDocuments,
    ILogger<PocTemplateCheck> logger) : IPocTemplateCheck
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
            var text = file.Compose(input.Name, rendered.Documents, Sealed(input, rendered));
            return new([new PocTemplateCheckFile(target.DeployFile(input.Name), text)], checklist.Check(template, rendered, input, text));
        }
        catch (Exception ex) when (ex is HttpRequestException or InvalidOperationException or YamlException or ArgumentException)
        {
            logger.LogInformation(ex, "The template of PoC target {Target} could not be checked", target.Name);
            return Broken(ex.Message);
        }
    }

    // 2026-12-01-6f93: a placed {sealed_variables} takes the example's ciphertext, and no SealedSecret is composed.
    private IReadOnlyList<YamlDotNet.RepresentationModel.YamlMappingNode> Sealed(PocRenderInput input, PocRendered rendered)
    {
        if (!rendered.Placements.HasSealed) return [.. input.Seal.Files.SelectMany(f => file.Documents(f.Content))];
        sealedDocuments.Placed(input.Seal, null, rendered.Placements);
        return [];
    }

    private static PocTemplateCheckReport Broken(string why) =>
        new([], [new PocTemplateCheckItem("template", false, $"The template could not be filled: {why}")]);
}
