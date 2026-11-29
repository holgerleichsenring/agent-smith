namespace AgentSmith.Server.Mcp.Tools.Admin;

/// <summary>2026-11-29-c7c2e: a pull request's state as its host answers now, read with the installation's credentials.</summary>
internal sealed class ReadLivePullRequestTool : IMcpToolDefinition
{
    public McpTool Tool { get; } = new(
        "read_live_pull_request",
        "Reads a pull request's state from its host now (its state and CI checks), with the installation's "
        + "credentials. The operator server's find kind=pull_request gives repository and url; read_run overview of its run gives the project.",
        Selector: null,
        [
            new("project", McpParameterType.String, "Project name of the pull request."),
            new("repo", McpParameterType.String, "The repository's name, as find kind=pull_request lists it."),
            new("url", McpParameterType.String, "The pull request's url."),
        ],
        [
            McpBinding.Get(null, "/api/admin/pull-requests/live", McpArgument.Query("project"), McpArgument.Query("repo"),
                McpArgument.Query("url")),
        ]);
}
