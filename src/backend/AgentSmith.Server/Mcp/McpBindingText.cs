using System.Text.RegularExpressions;

namespace AgentSmith.Server.Mcp;

/// <summary>
/// 2026-11-29-c7c2g: one binding as text — the route with its fixed path values filled in, and every argument's
/// binding (the caller's name, where it travels and under which key, each fixed value), in declaration order. The
/// tool hash covers it and the pin file shows it, so a rebound value is a diff line of its own.
/// </summary>
internal sealed class McpBindingText
{
    /// <summary>The route this binding reaches, its fixed path values filled in, whatever form the parameter takes.</summary>
    public string Route(McpBinding binding) =>
        binding.Arguments.Where(IsFixedPath).Aggregate(binding.Template, (route, fixedValue) =>
            Regex.Replace(route, @"\{\**" + Regex.Escape(fixedValue.Key) + @"(\?|=[^}]*|:[^}]*)?\}", _ => fixedValue.FixedValue!));

    /// <summary>
    /// Every argument's binding except the fixed path values <see cref="Route"/> shows, then offset paging; "-" for none.
    /// </summary>
    public string Arguments(McpBinding binding) =>
        string.Join(" ", binding.Arguments.Where(a => !IsFixedPath(a)).Select(Of)
            .Concat(binding.Paging == McpPaging.Offset ? ["paged:offset"] : [])) is { Length: > 0 } text ? text : "-";

    private static bool IsFixedPath(McpArgument argument) => argument.IsFixed && argument.Source == McpArgumentSource.Path;

    private static string Of(McpArgument argument)
    {
        var target = $"{argument.Source.ToString().ToLowerInvariant()}:{argument.Key}";
        if (argument.IsFixed) return $"{target}={argument.FixedValue}";
        return argument.IsFlag ? $"{argument.Name}?{target}={argument.FixedValue}" : $"{argument.Name}>{target}";
    }
}
