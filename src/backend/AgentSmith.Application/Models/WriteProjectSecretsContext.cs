using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Application.Models;

/// <summary>2026-11-30-9f35a: context for the WriteProjectSecrets step — the run's project and its pipeline, whose seed
/// names what to write.</summary>
public sealed record WriteProjectSecretsContext(PipelineContext Pipeline, ResolvedProject Project) : ICommandContext;
