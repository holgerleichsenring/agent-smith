using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Runs;

namespace AgentSmith.Application.Services.Secrets;

/// <summary>
/// 2026-11-30-9f35a: the ONE rule a project secret write is held to, checked by the route before the run starts and again
/// by the run: each name by <see cref="SecretNameRule"/> and named once, a set value at least as long as the masker masks,
/// and a delete only of a name the project holds. No count or size limit. A problem names the name, never a value.
/// </summary>
public sealed class ProjectSecretRules(SecretNameRule names)
{
    private const string What = "project secret";

    public IReadOnlyList<string> Problems(IReadOnlyList<ProjectSecretEntry> entries, IEnumerable<string> existing)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var held = new HashSet<string>(existing, StringComparer.Ordinal);
        var problems = entries.SelectMany(entry => EntryProblems(entry, held)).ToList();
        foreach (var twice in entries.GroupBy(e => e.Name, StringComparer.Ordinal).Where(g => g.Count() > 1))
            problems.Add($"The {What} {twice.Key} is named {twice.Count()} times in one write; name it once.");
        if (entries.Count == 0) problems.Add("The write names no project secret to set or delete.");
        return problems;
    }

    private IEnumerable<string> EntryProblems(ProjectSecretEntry entry, HashSet<string> held)
    {
        if (names.Problem(entry.Name, What) is { } name) yield return name;
        if (entry.Value is { } value && value.Length < SecretMasker.MinimumMaskedLength)
            yield return $"The {What} {entry.Name} must be at least {SecretMasker.MinimumMaskedLength} characters: "
                + "a shorter one would not be masked in what runs record.";
        if (entry.IsDelete && !held.Contains(entry.Name))
            yield return $"The project holds no secret {entry.Name} to delete.";
    }
}
