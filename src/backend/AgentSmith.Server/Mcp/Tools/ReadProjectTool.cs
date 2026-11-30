namespace AgentSmith.Server.Mcp.Tools;

/// <summary>2026-11-29-c7c2b: a project's own pages — init, bootstrap, memories and deployment bindings. 2026-11-30-9f35a:
/// and its secrets — names, who set them and when, never a value.</summary>
internal sealed class ReadProjectTool : IMcpToolDefinition
{
    public McpTool Tool { get; } = new(
        "read_project",
        "Reads one project: init state, whether its repositories are bootstrapped, its memories, the environments "
        + "it deploys to, and its secrets' names and setters (never a value). find kind=project gives the names.",
        "aspect",
        [McpToolParameters.Aspect, McpToolParameters.Project],
        [
            McpBinding.Get("init", "/api/projects/{name}/init", McpArgument.Path("project", "name")),
            McpBinding.Get("bootstrap", "/api/projects/{name}/bootstrap", McpArgument.Path("project", "name")),
            McpBinding.GetPaged("memories", "/api/projects/{name}/memories", McpArgument.Path("project", "name")),
            McpBinding.GetPaged("deployments", "/api/projects/{project}/deployments", McpArgument.Path("project")),
            McpBinding.Get("secrets", "/api/projects/{name}/secrets", McpArgument.Path("project", "name")), // 2026-11-30-9f35a
        ]);
}
