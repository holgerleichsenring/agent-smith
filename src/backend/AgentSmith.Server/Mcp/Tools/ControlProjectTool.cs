namespace AgentSmith.Server.Mcp.Tools;

/// <summary>2026-11-29-c7c2c: a project's acts — init, deploy, deleting a memory.</summary>
internal sealed class ControlProjectTool : IMcpToolDefinition
{
    public McpTool Tool { get; } = new(
        "control_project",
        "Starts the init run of a project, deploys a context to an environment, or deletes a memory. read_project "
        + "lists deployments and memories.",
        "action",
        [
            McpToolParameters.Action,
            McpToolParameters.Project,
            new("refresh_principles", McpParameterType.Boolean, "init: recompose principles.md."),
            new("context", McpParameterType.String, "deploy: required."),
            new("environment", McpParameterType.String, "deploy: required."),
            new("version", McpParameterType.String, "deploy: left out, it promotes."),
            new("context_repo", McpParameterType.String, "deploy: the context repository."),
            new("ticket_id", McpParameterType.String, "deploy: the ticket it is for."),
            new("slug", McpParameterType.String, "delete_memory: its slug."),
        ],
        [
            McpBinding.Post("init", "/api/projects/{name}/init", McpArgument.Path("project", "name"),
                McpArgument.Body("refresh_principles", "refreshPrinciples")),
            McpBinding.Post("deploy", "/api/projects/{project}/deployments", McpArgument.Path("project"),
                McpArgument.Body("context"), McpArgument.Body("environment"), McpArgument.Body("version"),
                McpArgument.Body("context_repo", "contextRepo"), McpArgument.Body("ticket_id", "ticketId")),
            McpBinding.Delete("delete_memory", "/api/projects/{name}/memories/{slug}", McpArgument.Path("project", "name"),
                McpArgument.Path("slug")),
        ],
        McpToolEffect.Act);
}
