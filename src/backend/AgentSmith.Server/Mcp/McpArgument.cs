namespace AgentSmith.Server.Mcp;

/// <summary>
/// 2026-11-29-c7c2b: how one value reaches a bound route. A named argument carries the caller's value under
/// <see cref="Key"/>; a fixed one (no name) always sends <see cref="FixedValue"/>, because it is part of what the enum
/// value means; a flag is a named boolean that sends the fixed value when true and nothing otherwise.
/// </summary>
internal sealed record McpArgument(string? Name, McpArgumentSource Source, string Key, string? FixedValue = null)
{
    public bool IsFixed => Name is null;

    public bool IsFlag => Name is not null && FixedValue is not null;

    public static McpArgument Path(string name, string? key = null) => new(name, McpArgumentSource.Path, key ?? name);

    public static McpArgument Query(string name, string? key = null) => new(name, McpArgumentSource.Query, key ?? name);

    public static McpArgument Body(string name, string? key = null) => new(name, McpArgumentSource.Body, key ?? name);

    public static McpArgument WholeBody(string name) => new(name, McpArgumentSource.WholeBody, name);

    public static McpArgument Fixed(McpArgumentSource source, string key, string value) => new(null, source, key, value);

    public static McpArgument Flag(string name, string key, string value) => new(name, McpArgumentSource.Query, key, value);
}
