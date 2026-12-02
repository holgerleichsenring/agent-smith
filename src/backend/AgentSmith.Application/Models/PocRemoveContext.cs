using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Application.Models;

/// <summary>2026-12-02-765fb: context for the PocRemove step — the poc- project and the seeds the remove route sent.</summary>
public sealed record PocRemoveContext(PipelineContext Pipeline, ResolvedProject Project, PocSeeds Seeds) : ICommandContext;
