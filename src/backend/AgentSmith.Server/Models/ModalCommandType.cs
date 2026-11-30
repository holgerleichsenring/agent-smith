namespace AgentSmith.Server.Models;

/// <summary>
/// The available command types in the codeably Slack modal.
/// </summary>
public enum ModalCommandType
{
    FixBug,
    FixBugNoTests,
    AddFeature,
    SecurityReview,
    MadDiscussion,
    ListTickets,
    CreateTicket,
    InitProject
}
