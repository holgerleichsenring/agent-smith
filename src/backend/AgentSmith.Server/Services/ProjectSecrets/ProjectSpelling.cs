using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Server.Services.Tickets;

namespace AgentSmith.Server.Services.ProjectSecrets;

/// <summary>2026-11-30-9f35a: a route's project name in the configuration's spelling — the config row is keyed by it, and
/// the route's own check compares case-insensitively; a project the configuration does not name keeps the route's.</summary>
internal sealed class ProjectSpelling(TicketProjects projects)
{
    public string Of(string name) => projects.All().Keys.FirstOrDefault(k => ConfigNames.AreSame(k, name)) ?? name;

    public bool IsConfigured(string name) => projects.All().Keys.Any(k => ConfigNames.AreSame(k, name));
}
