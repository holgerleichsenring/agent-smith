using AgentSmith.Application.Services.Admin;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using AgentSmith.Domain.Exceptions;

namespace AgentSmith.Server.Services.Theme;

/// <summary>
/// 2026-12-03-2ab4d: whether the agent a theme read would run on can read screenshots — the agent dialogue.admin_agent
/// names, with supports_vision on. Asked before the upload is read, so a refusal costs nothing.
/// </summary>
public sealed class ThemeReadAgent(IConfigurationLoader configLoader, ServerContext serverContext)
{
    /// <summary>Null when the theme read can run; otherwise the sentence naming the agent and dialogue.admin_agent.</summary>
    public string? Refusal()
    {
        var config = configLoader.LoadConfig(serverContext.ConfigPath);
        try
        {
            var agent = InstallationProject.AdminAgent(config);
            return agent.SupportsVision ? null
                : $"The theme is read on the agent dialogue.admin_agent names, '{config.Dialogue.AdminAgent}', and its "
                  + "supports_vision is false. Pick an agent that reads images in Settings > Workflow > Dialogue.";
        }
        catch (ConfigurationException ex)
        {
            return ex.Message;
        }
    }
}
