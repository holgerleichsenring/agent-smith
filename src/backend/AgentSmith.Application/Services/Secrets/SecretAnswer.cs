using AgentSmith.Contracts.Services;

namespace AgentSmith.Application.Services.Secrets;

/// <summary>
/// 2026-11-30-9f35d: the ONE rule a question naming a project secret is answered by. Its only answer is the fixed text
/// "&lt;NAME&gt; is set as a project secret of &lt;project&gt; (by &lt;person&gt;)", and only once the project's scope holds a
/// value of NAME that opens and was stored after the question was asked — read from the store, so every replica agrees. A
/// value stored for another use before does not answer: a person stores it for this question (Replace), so asking never
/// hands out a secret by itself. Whatever a person typed (a pasted value included) never becomes the answer.
/// </summary>
public sealed class SecretAnswer(IProjectSecretStates states)
{
    /// <summary>The fixed answer; null while the project holds no readable value under <paramref name="secretName"/>.</summary>
    public async Task<string?> FixedTextAsync(string project, string secretName, DateTimeOffset askedAt, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(secretName);
        var state = await states.StateAsync(project, secretName, ct);
        return state is { Readable: true } && state.SetAt >= askedAt
            ? $"{secretName.ToUpperInvariant()} is set as a project secret of {project} (by {state.SetBy})."
            : null;
    }

    /// <summary>Why a question asking for <paramref name="secretName"/> cannot be answered now; null for any other question or
    /// once the project holds the value.</summary>
    public async Task<string?> RefusalAsync(string project, string? secretName, DateTimeOffset askedAt, CancellationToken ct) =>
        secretName is not null && await FixedTextAsync(project, secretName, askedAt, ct) is null ? NotYet(project, secretName) : null;

    /// <summary>What a person reads when the value is not stored yet: where to store it.</summary>
    public static string NotYet(string project, string secretName) =>
        $"{secretName.ToUpperInvariant()} is not stored for this question in project {project} yet: store it on the question "
        + "card in the dashboard (it is kept as a project secret); a value typed as an answer is never stored or passed on.";
}
