using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Net.Http.Headers;

namespace AgentSmith.Server.Mcp;

/// <summary>
/// 2026-11-29-c7c2b: a 401 on /api/mcp names the protected-resource document in <c>resource_metadata</c>, beside the
/// error the bearer handler already found, so an MCP client can sign in. Every other path keeps the challenge it had.
/// </summary>
internal sealed class McpResourceChallenge(McpResourceMetadata metadata)
{
    public void Write(JwtBearerChallengeContext context)
    {
        if (!context.Request.Path.StartsWithSegments(McpResourceMetadata.EndpointPath)) return;
        if (metadata.DocumentUrl() is not { } url) return;
        context.HandleResponse();
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        context.Response.Headers.Append(HeaderNames.WWWAuthenticate, Header(url, context));
    }

    private static string Header(string url, JwtBearerChallengeContext context)
    {
        var parts = new List<string> { $"resource_metadata=\"{url}\"" };
        if (!string.IsNullOrEmpty(context.Error)) parts.Add($"error=\"{context.Error}\"");
        if (!string.IsNullOrEmpty(context.ErrorDescription)) parts.Add($"error_description=\"{context.ErrorDescription}\"");
        return $"{JwtBearerDefaults.AuthenticationScheme} {string.Join(", ", parts)}";
    }
}
