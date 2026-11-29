namespace AgentSmith.Server.Mcp;

/// <summary>
/// 2026-11-29-c7c2b: a tool as a record — its name, description and arguments, and the routes it calls. A tool with
/// a <see cref="Selector"/> (aspect, kind or action) has one binding per enum value; one without has a single binding.
/// </summary>
internal sealed record McpTool(
    string Name,
    string Description,
    string? Selector,
    IReadOnlyList<McpParameter> Parameters,
    IReadOnlyList<McpBinding> Bindings,
    McpToolEffect Effect = McpToolEffect.Read)
{
    /// <summary>The enum values of the selector, in binding order.</summary>
    public IReadOnlyList<string> Values => [.. Bindings.Select(b => b.Value).OfType<string>()];

    /// <summary>The binding for this selector value; the only binding of a tool without a selector.</summary>
    public McpBinding? BindingFor(string? value) =>
        Selector is null ? Bindings.SingleOrDefault() : Bindings.FirstOrDefault(b => b.Value == value);
}
