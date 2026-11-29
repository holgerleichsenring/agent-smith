namespace AgentSmith.Server.Mcp;

/// <summary>
/// 2026-11-29-c7c2b: one route a tool calls — for a tool with an aspect, kind or action enum, the route of one enum
/// <see cref="Value"/>. Method and template name a mapped route exactly; every path parameter of the template is an
/// argument or fixed.
/// </summary>
internal sealed record McpBinding(
    string? Value, string Method, string Template, IReadOnlyList<McpArgument> Arguments, McpPaging Paging = McpPaging.Route)
{
    public static McpBinding Get(string? value, string template, params McpArgument[] arguments) =>
        new(value, HttpMethods.Get, template, arguments);

    public static McpBinding GetPaged(string? value, string template, params McpArgument[] arguments) =>
        new(value, HttpMethods.Get, template, arguments, McpPaging.Offset);

    /// <summary>2026-11-29-c7c2c: an act route's binding.</summary>
    public static McpBinding Post(string? value, string template, params McpArgument[] arguments) =>
        new(value, HttpMethods.Post, template, arguments);

    public static McpBinding Delete(string? value, string template, params McpArgument[] arguments) =>
        new(value, HttpMethods.Delete, template, arguments);

    /// <summary>The argument names a caller may pass to this binding.</summary>
    public IReadOnlyList<string> Takes =>
    [
        .. Arguments.Where(a => !a.IsFixed).Select(a => a.Name!),
        .. Paging == McpPaging.Offset ? McpOffsetPaging.Parameters.Select(p => p.Name) : [],
    ];
}
