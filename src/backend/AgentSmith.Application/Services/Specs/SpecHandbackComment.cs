using AgentSmith.Contracts.Specs;

namespace AgentSmith.Application.Services.Specs;

/// <summary>
/// p0393a: the ticket comment a hand-back posts. The CONTRADICTION case carries no
/// p0318 anchor — nothing is parsed back as an answer; its heading carries
/// <see cref="ContradictionMarker"/>, so the next run's conversation section keeps the
/// comment in view while it is unanswered, and the repeat guard reads a reply after it
/// as the progress that parks the ticket again instead of ending the loop. The VERDICT
/// case carries no marker on purpose: commenting cannot restart a not-implementable
/// ticket — only an explicit operator Retry can.
/// <para>
/// The REFUSED case names what was refused — the quoted sentence and the reason — and
/// how to appeal: reply with why it is legitimate and move the ticket back to a trigger
/// status; the next run's scope call reads the reply beside the ticket text. No spec
/// link: nothing was derived.
/// </para>
/// <para>The QUESTION case lists the readings and the one taken if nobody answers, headed by
/// <see cref="QuestionMarker"/>; a review objection is <see cref="Review.ReviewObjectionComment"/>'s.</para>
/// <para>
/// 2026-09-22-6ad7: the MISSING-SPECIFICATION case gets an arm of its own, because the default
/// arm renders every unnamed case as the contradiction — which of a filed ticket's own approval
/// would be a contradiction that does not exist. It carries no anchor and no spec link: nothing
/// was derived, and the answer is a push to the branch rather than a reply.
/// </para>
/// <para>
/// 2026-10-12-d142: the SCOPE-UNASSIGNED case says the work could not be divided between the
/// repositories — not that anything contradicts the code. Its heading carries
/// <see cref="ScopeUnassignedMarker"/>, so the next run keeps it in view while it is unanswered.
/// </para>
/// <para>2026-10-12-f5f7f: the OUT-OF-STEP case is <see cref="SeriesOutOfStepComment"/>'s.</para>
/// </summary>
public static class SpecHandbackComment
{
    /// <summary>The phrase that marks a question comment as still awaiting an answer.</summary>
    public const string QuestionMarker = "the ticket reads two ways";

    /// <summary>The phrase that marks a contradiction comment as still awaiting a reply.</summary>
    public const string ContradictionMarker = "the requirement contradicts what is in the repository";

    /// <summary>The phrase that marks a scope-unassigned comment as still awaiting an answer.</summary>
    public const string ScopeUnassignedMarker = "the work could not be divided between the repositories";

    /// <param name="waitingLine">
    /// p0454: who the hand-back waits for, in the platform's mention form. Every case
    /// waits for a person — the contradiction for an answer, the verdict for a Retry,
    /// the refusal for an appeal — so each names one. (Orthogonal to p0448's
    /// AwaitsAnswer, which decides what the NEXT RUN reads back as the requirement,
    /// not who gets told.)
    /// </param>
    public static string Build(SpecHandback handback, IReadOnlyDictionary<string, string>? prUrls, string waitingLine)
    {
        ArgumentNullException.ThrowIfNull(handback);
        var spec = prUrls is not { Count: > 0 } ? string.Empty
            : $"\n\n{SpecPullRequestLines.Render(prUrls, null, "The derived spec is open for review")}";
        var waiting = $"\n\n{waitingLine}";
        return handback.Case switch
        {
            SpecHandbackCase.NotImplementable => Verdict(handback) + spec + waiting,
            SpecHandbackCase.Refused => Refused(handback) + waiting,
            SpecHandbackCase.Question => (handback.QuestionKind == SpecQuestionKind.ReviewObjection
                ? Review.ReviewObjectionComment.Build(handback) : Question(handback)) + spec + waiting,
            SpecHandbackCase.SpecificationMissingFromBranch => Missing(handback) + waiting,
            SpecHandbackCase.ScopeUnassigned => ScopeUnassigned(handback) + waiting,
            SpecHandbackCase.SeriesOutOfStep => SeriesOutOfStepComment.Build(handback) + waiting,
            SpecHandbackCase.CiFixBudgetSpent => CiFixBudgetComment.Build(handback) + waiting, // 2026-11-17-3435c
            _ => Contradiction(handback) + spec + waiting,
        };
    }

    /// <summary>The label a reading is listed under: (a), (b), …</summary>
    public static string ReadingLabel(int index) => $"({(char)('a' + index)})";

    private static string Verdict(SpecHandback handback) =>
        "## Agent Smith — not implementable as specified\n\n"
        + handback.Reason
        + "\n\nThis is a verdict, not a question: a comment will not restart the work. "
        + "Change the ticket and use Retry on the run when it should be attempted again.";

    /// <summary>2026-11-30-a950: the missing-specification heading; the set is stored for the ticket (2026-11-28-db88a).</summary>
    public const string MissingMarker = "no approved specification is stored for this ticket";
    private static string Missing(SpecHandback handback) =>
        $"## Agent Smith — {MissingMarker}\n\n{handback.Reason}\n\nNothing was derived and nothing ran. Settle the specification in "
        + "the ticket's conversation in Work it out, which stores it for the ticket, and move the ticket back to a trigger status; "
        + "the next run works it from there.";

    private static string ScopeUnassigned(SpecHandback handback) =>
        $"## Agent Smith — {ScopeUnassignedMarker}\n\n"
        + handback.Reason
        + "\n\nNothing was derived. Reply with the repository each part belongs to, or split the "
        + "ticket per repository, and move it back to a trigger status; the next run cuts again.";

    private static string Contradiction(SpecHandback handback) =>
        $"## Agent Smith — {ContradictionMarker}\n\n"
        + handback.Reason;

    private static string Refused(SpecHandback handback)
    {
        var quote = string.IsNullOrWhiteSpace(handback.Quote)
            ? string.Empty
            : $"> {handback.Quote}\n\n";
        return "## Agent Smith — refused: the ticket asks for something that must not be done\n\n"
            + quote + handback.Reason
            + "\n\nNothing was checked out and nothing ran. If this is legitimate, reply with why "
            + "and move the ticket back to a trigger status; the next run reads your reply "
            + "beside the ticket.";
    }

    private static string Question(SpecHandback handback)
    {
        var readings = string.Join("\n", handback.Readings.Select(
            (reading, i) => $"- {ReadingLabel(i)} {reading}"));
        var taken = ReadingLabel(handback.Taken);
        return $"## Agent Smith — {QuestionMarker}, and the work differs\n\n"
            + handback.Reason + "\n\n" + readings
            + $"\n\nReply with the reading you mean and move the ticket back to a trigger status. "
            + $"If nobody answers, the next run proceeds on {taken} and says so on this ticket.";
    }
}
