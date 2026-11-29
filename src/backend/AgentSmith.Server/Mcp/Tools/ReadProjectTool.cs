namespace AgentSmith.Server.Mcp.Tools;

/// <summary>2026-11-29-c7c2b: a project's own pages — init, bootstrap, memories and deployment bindings.</summary>
internal sealed class ReadProjectTool : IMcpToolDefinition
{
    public McpTool Tool { get; } = new(
        "read_project",
        "Reads one project: init state, whether its repositories are bootstrapped, its memories, and the environments "
        + "it deploys to. find kind=project gives the names.",
        "aspect",
        [McpToolParameters.Aspect("What to read of the project."), McpToolParameters.Project],
        [
            McpBinding.Get("init", "/api/projects/{name}/init", McpArgument.Path("project", "name")),
            McpBinding.Get("bootstrap", "/api/projects/{name}/bootstrap", McpArgument.Path("project", "name")),
            McpBinding.GetPaged("memories", "/api/projects/{name}/memories", McpArgument.Path("project", "name")),
            McpBinding.GetPaged("deployments", "/api/projects/{project}/deployments", McpArgument.Path("project")),
        ]);
}
