using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Application.Services.Pocs.GitOps;

/// <summary>
/// 2026-11-23-c81eb: the app template as the branch head holds it — &lt;template_path&gt;/app/ listed with the bounded
/// recursive listing (a truncated one is refused: a template is a handful of manifests), its *.yaml and *.yml files read
/// in path order, every other file skipped. 2026-12-01-d644a: read from the job's sparse clone (<see cref="IPocGitOpsTree"/>), not the host's API.
/// </summary>
public sealed class PocTemplateRead
{
    public static string Folder(PocTargetConfig target) => $"{target.TemplatePath.TrimEnd('/')}/{PocManifestNames.AppFolder}";

    /// <summary>2026-12-01-d644a: the sparse-clone path of the template folder.</summary>
    public static string Pattern(PocTargetConfig target) => Folder(target) + "/";

    public async Task<(PocTemplate? Template, string? Refusal)> ReadAsync(
        IPocGitOpsTree tree, PocTargetConfig target, int maxFiles, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(tree);
        ArgumentNullException.ThrowIfNull(target);
        var folder = Folder(target);
        var listing = await tree.ListFilesUnderAsync(folder, maxFiles, ct);
        if (listing.Truncated)
            return (null, $"the app template holds more than {maxFiles} files (pocs.gitops.max_folder_files): a template is a handful of manifests");
        if (listing.Files.Count == 0)
            return (null, $"{folder}/ holds no app template on `{tree.Branch}`; run the target's Install (poc-target-install) first");
        var files = new List<PocTemplateFile>();
        var skipped = new List<string>();
        foreach (var path in listing.Files.Order(StringComparer.Ordinal))
        {
            var name = path[(folder.Length + 1)..];
            if (!IsYaml(name)) { skipped.Add(name); continue; }
            if (await tree.TryReadFileAsync(path, ct) is not { } text)
                return (null, $"{path} was listed but could not be read on `{tree.Branch}`");
            files.Add(new PocTemplateFile(name, text));
        }
        return (new PocTemplate(files, skipped), null);
    }

    private static bool IsYaml(string name) =>
        name.EndsWith(".yaml", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".yml", StringComparison.OrdinalIgnoreCase);
}
