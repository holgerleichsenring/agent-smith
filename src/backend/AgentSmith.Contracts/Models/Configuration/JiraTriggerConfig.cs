namespace AgentSmith.Contracts.Models.Configuration;

/// <summary>
/// Configures automatic pipeline triggering when a Jira issue is assigned to the framework's Jira user.
/// Inherits shared trigger config (status gate, pipeline_from_label, done_status, comment keyword).
/// </summary>
public sealed class JiraTriggerConfig : WebhookTriggerConfig
{
    /// <summary>2026-11-30-de1ed: <c>codeably</c> for a tracker that names none; every Jira tracker stored before then
    /// carries <c>Agent Smith</c> from <c>database migrate</c>'s name pin.</summary>
    public string AssigneeName { get; set; } = "codeably";
    public string? Secret { get; set; }

    public JiraTriggerConfig()
    {
        TriggerStatuses = ["Open"];
    }
}
