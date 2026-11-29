namespace AgentSmith.Server.Mcp;

/// <summary>2026-11-29-c7c2b: what the bound route answered — its status, media type and body text.</summary>
internal sealed record McpRouteAnswer(int Status, string? MediaType, string Body)
{
    public bool IsSuccess => Status is >= 200 and < 300;
}
