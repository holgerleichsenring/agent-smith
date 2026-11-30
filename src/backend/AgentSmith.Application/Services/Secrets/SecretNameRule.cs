using System.Text.RegularExpressions;
using AgentSmith.Contracts.Models;

namespace AgentSmith.Application.Services.Secrets;

/// <summary>
/// 2026-11-30-9f35a: the ONE name rule a PoC variable and a project secret are held to — an environment-variable name
/// (^[A-Z_][A-Z0-9_]*$), because a command reads it as one, of at most the stored name column's width. A problem names
/// the rule, never a value. Extracted from PocVariableRules (2026-11-23-933dg), which uses it.
/// </summary>
public sealed partial class SecretNameRule
{
    public const string Pattern = "^[A-Z_][A-Z0-9_]*$";

    /// <summary>Why <paramref name="name"/> is no name for a <paramref name="what"/> (e.g. "PoC variable"); null when it is one.</summary>
    public string? Problem(string name, string what)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (name.Length > SecretScope.NameMaxLength)
            return $"The {what} name {name[..20]}… is {name.Length} characters; at most {SecretScope.NameMaxLength} fit, "
                + "the width of the stored secret's name column (StoredSecrets.Name).";
        return Name().IsMatch(name) ? null : $"'{name}' is no {what} name: it must match {Pattern} "
            + "(upper-case letters, digits and '_', not starting with a digit), because a command reads it as an environment variable.";
    }

    [GeneratedRegex(Pattern)]
    private static partial Regex Name();
}
