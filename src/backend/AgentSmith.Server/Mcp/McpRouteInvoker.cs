using Microsoft.Net.Http.Headers;

namespace AgentSmith.Server.Mcp;

/// <summary>
/// 2026-11-29-c7c2b: sends a resolved call to this server's own route with the caller's Authorization header, so
/// authentication, permissions, project scope, validation and refusals are the route's — the dashboard's path by
/// construction. The client has no timeout of its own; the MCP request's cancellation ends the call.
/// </summary>
internal sealed class McpRouteInvoker(IHttpClientFactory clients, McpServerAddress address, McpRequestBuilder requests)
{
    internal const string ClientName = "mcp-route";

    public async Task<McpRouteAnswer> SendAsync(McpCall call, string? authorization, CancellationToken cancellationToken)
    {
        using var request = requests.Build(call, address.Base());
        if (!string.IsNullOrEmpty(authorization))
            request.Headers.TryAddWithoutValidation(HeaderNames.Authorization, authorization);
        using var response = await clients.CreateClient(ClientName).SendAsync(request, cancellationToken);
        return new McpRouteAnswer((int)response.StatusCode, MediaTypeOf(response.Content.Headers.ContentType),
            await response.Content.ReadAsStringAsync(cancellationToken));
    }

    private static string? MediaTypeOf(System.Net.Http.Headers.MediaTypeHeaderValue? type) => type?.MediaType;
}
