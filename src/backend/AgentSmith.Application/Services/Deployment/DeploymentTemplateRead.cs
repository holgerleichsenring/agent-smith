using AgentSmith.Application.Services.Specs;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Sandbox;
using AgentSmith.Contracts.Services;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Application.Services.Deployment;

/// <summary>
/// 2026-11-18-3863c: reads a deployment binding's declaration out of its template at the bound revision, through the
/// same read-only template scope a coding run opens — the checkout-free branch read cannot reach a tag on every host.
/// The scope is disposed when the read ends.
/// </summary>
public sealed class DeploymentTemplateRead(
    ProjectTemplateScopes scopes, ISandboxFileReaderFactory files, DeploymentDeclarationParser parser,
    ILogger<DeploymentTemplateRead> logger)
{
    /// <summary>The declaration and the sha it was read at, or null with the reason.</summary>
    public async Task<(DeploymentDeclaration? Declaration, string? Sha, string? Error)> ReadAsync(
        ResolvedProject project, ProjectTemplate binding, CancellationToken cancellationToken)
    {
        var path = PathUnder(ProjectMetaPaths.Contexts, binding);
        await using var scope = scopes.Open(project, TemplateScopeName.For(binding), binding);
        (string? Text, bool Retired) read;
        try
        {
            read = await ReadTextAsync(scope, path, binding, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "The deployment template {Repo} could not be read", binding.Repo.Name);
            return (null, null, $"the deployment template `{binding.Repo.Name}` at '{binding.Revision ?? "its default branch"}' could not be read: {ex.Message}");
        }
        var at = $"`{path}` of `{binding.Repo.Name}` at {scope.ResolvedSha ?? binding.Revision ?? "its default branch"}";
        if (read.Text is null)
            return (null, scope.ResolvedSha, $"the template has no {at}" + (read.Retired ? $". {MetaRootTexts.RetiredOnly}" : ""));
        var (declaration, error) = parser.Parse(read.Text);
        return declaration is null ? (null, scope.ResolvedSha, $"{at} is refused: {error}") : (declaration, scope.ResolvedSha, null);
    }

    // 2026-11-30-de1eb: a template init has not moved yet says so instead of "not found".
    private async Task<(string? Text, bool Retired)> ReadTextAsync(
        ISourceScopeSandbox scope, string path, ProjectTemplate binding, CancellationToken ct)
    {
        await scope.MaterializeAsync(ct);
        var reader = files.Create(scope);
        var text = await reader.TryReadAsync(ContainedPath.Absolute(scope.WorkDirectory(), path), ct);
        var retired = text is null && await reader.TryReadAsync(
            ContainedPath.Absolute(scope.WorkDirectory(), PathUnder(ProjectMetaPaths.ContextsUnderRetiredRoot, binding)), ct) is not null;
        return (text, retired);
    }

    private static string PathUnder(string contexts, ProjectTemplate binding) =>
        $"{contexts}/{binding.TemplateContext}/{ProjectMetaPaths.DeploymentFile}";
}
