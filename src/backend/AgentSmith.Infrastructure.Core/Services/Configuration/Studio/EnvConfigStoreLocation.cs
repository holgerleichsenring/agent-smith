using AgentSmith.Contracts.Services;
using AgentSmith.Contracts.Naming;

namespace AgentSmith.Infrastructure.Core.Services.Configuration.Studio;

/// <summary>
/// Default file-store location: the same CONFIG_PATH the server resolves at
/// startup, falling back to the in-container default (2026-12-02-ab71b: codeably.yml, else agentsmith.yml).
/// </summary>
public sealed class EnvConfigStoreLocation : IConfigStoreLocation
{
    public string ConfigPath { get; } = ProductConfigFile.ForServer().Path;
}
