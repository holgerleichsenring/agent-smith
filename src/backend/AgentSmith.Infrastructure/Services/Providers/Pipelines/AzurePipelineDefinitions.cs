using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using AgentSmith.Contracts.Providers;

namespace AgentSmith.Infrastructure.Services.Providers.Pipelines;

/// <summary>
/// 2026-12-01-ebf3b: Azure DevOps pipeline definitions over the REST API with the repository's token. Find lists by name
/// and reads each definition for its repository and YAML file; create goes through the pipelines API (no agent queue
/// needed); update is a GET and a PUT of the whole build definition JSON, so its revision and every property the
/// operator set stay as they are.
/// </summary>
public sealed class AzurePipelineDefinitions(PipelineHttp http, string projectApi, string repository) : IPipelineDefinitions
{
    private const string Version = "api-version=7.1";

    public async Task<IReadOnlyList<HostPipelineDefinition>> FindAsync(string name, CancellationToken cancellationToken)
    {
        var list = await http.GetAsync($"{projectApi}/build/definitions?name={Uri.EscapeDataString(name)}&{Version}", cancellationToken);
        var found = new List<HostPipelineDefinition>();
        foreach (var item in list.GetProperty("value").EnumerateArray())
            found.Add(Of(await http.GetAsync(Definition(item.GetProperty("id").GetInt32()), cancellationToken)));
        return found;
    }

    public async Task<string> RepositoryIdAsync(CancellationToken cancellationToken) =>
        PipelineHttp.Text(await http.GetAsync($"{projectApi}/git/repositories/{repository}?{Version}", cancellationToken), "id")
        ?? throw new HttpRequestException($"Azure DevOps named no id for the repository '{repository}'");

    public async Task<int> CreateAsync(string name, string yamlPath, string repositoryId, CancellationToken cancellationToken)
    {
        var body = new
        {
            folder = "\\", name,
            configuration = new { type = "yaml", path = "/" + yamlPath, repository = new { id = repositoryId, type = "azureReposGit" } },
        };
        using var created = await http.SendAsync(HttpMethod.Post, $"{projectApi}/pipelines?{Version}", body, cancellationToken)
            ?? throw new HttpRequestException($"Azure DevOps created the pipeline '{name}' without answering it");
        return created.RootElement.GetProperty("id").GetInt32();
    }

    public async Task UpdateAsync(int id, string yamlPath, IReadOnlyDictionary<string, string> secrets, CancellationToken cancellationToken)
    {
        var definition = JsonNode.Parse((await http.GetAsync(Definition(id), cancellationToken)).GetRawText())!.AsObject();
        (definition["process"] ??= new JsonObject())["yamlFilename"] = yamlPath;
        var variables = definition["variables"] as JsonObject ?? [];
        foreach (var (name, value) in secrets)
            variables[name] = new JsonObject { ["value"] = value, ["isSecret"] = true, ["allowOverride"] = false };
        definition["variables"] = variables;
        using var _ = await http.SendAsync(HttpMethod.Put, Definition(id), definition, cancellationToken);
    }

    public async Task<IReadOnlyList<string>> VariablesAsync(int id, CancellationToken cancellationToken)
    {
        var definition = await http.GetAsync(Definition(id), cancellationToken);
        return definition.TryGetProperty("variables", out var variables) && variables.ValueKind == JsonValueKind.Object
            ? [.. variables.EnumerateObject().Select(v => v.Name)]
            : [];
    }

    private string Definition(int id) => $"{projectApi}/build/definitions/{id.ToString(CultureInfo.InvariantCulture)}?{Version}";

    private static HostPipelineDefinition Of(JsonElement d)
    {
        var yaml = d.TryGetProperty("process", out var process) ? PipelineHttp.Text(process, "yamlFilename") : null;
        var repository = d.TryGetProperty("repository", out var repo) ? PipelineHttp.Text(repo, "id") : null;
        return new HostPipelineDefinition(d.GetProperty("id").GetInt32(), PipelineHttp.Text(d, "name") ?? string.Empty,
            PipelineHttp.Text(d, "path") ?? "\\", repository, yaml?.TrimStart('/'));
    }
}
