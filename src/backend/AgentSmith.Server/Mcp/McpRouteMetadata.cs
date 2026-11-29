namespace AgentSmith.Server.Mcp;

/// <summary>
/// 2026-11-29-c7c2b: the server's own mapped routes, by method and template — the metadata of the route a binding
/// names, so what a tool needs is what its route declares, never a second copy, and the templates a call could land
/// on instead of its own.
/// </summary>
internal sealed class McpRouteMetadata(EndpointDataSource endpoints)
{
    private IReadOnlyDictionary<string, EndpointMetadataCollection>? _byRoute;

    public EndpointMetadataCollection? Of(McpBinding binding) =>
        Routes().GetValueOrDefault(Key(binding.Method, binding.Template));

    /// <summary>The templates mapped for this method.</summary>
    public IEnumerable<string> Templates(string method) =>
        Routes().Keys.Where(k => k.StartsWith(method.ToUpperInvariant() + " ", StringComparison.Ordinal))
            .Select(k => k[(k.IndexOf(' ') + 1)..]);

    // Read once the routes exist: the data source is empty until routing has run. Two first reads build the same table.
    private IReadOnlyDictionary<string, EndpointMetadataCollection> Routes()
    {
        if (_byRoute is { } known) return known;
        var read = endpoints.Endpoints.OfType<RouteEndpoint>()
            .SelectMany(e => (e.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? [])
                .Select(method => (Key: Key(method, e.RoutePattern.RawText ?? string.Empty), e.Metadata)))
            .GroupBy(r => r.Key, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First().Metadata, StringComparer.Ordinal);
        if (read.Count > 0) _byRoute = read;
        return read;
    }

    private static string Key(string method, string template) => $"{method.ToUpperInvariant()} {template}";
}
