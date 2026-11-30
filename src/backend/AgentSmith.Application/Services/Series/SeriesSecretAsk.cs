using AgentSmith.Application.Services.Secrets;
using AgentSmith.Application.Services.Tools;

namespace AgentSmith.Application.Services.Series;

/// <summary>
/// 2026-11-30-9f35d: the series master's secret question — a valid variable name, no choices, no merge — whose text tells
/// the operator to store the value on the question card, and whose name the series keeps so its runs receive the value.
/// </summary>
public static class SeriesSecretAsk
{
    /// <summary>Why the master may not ask this; null when it may.</summary>
    public static string? Refusal(string? secretName, IReadOnlyList<HumanToolHost.AskHumanChoice>? choices, string? mergeOf)
    {
        if (secretName is null) return null;
        if (new SecretNameRule().Problem(secretName, "project secret") is { } problem) return $"Not asked: {problem}";
        if (!string.IsNullOrWhiteSpace(mergeOf)) return "Not asked: a merge question asks for no secret.";
        return choices is { Count: > 0 } ? "Not asked: a question with secret_name takes no choices; the answer is the stored value." : null;
    }

    /// <summary>The question's text, naming where the value goes; never a value.</summary>
    public static string Text(string question, string? secretName) => secretName is null ? question
        : $"{question}\n\nStore {secretName} as a project secret on this question's card. Don't paste the value into the conversation: a message is never the value.";

    /// <summary>The series' asked names with <paramref name="secretName"/>, once.</summary>
    public static IReadOnlyList<string> Remembered(IReadOnlyList<string> asked, string? secretName) =>
        secretName is null || asked.Contains(secretName, StringComparer.Ordinal) ? asked : [.. asked, secretName];
}
