using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Application.Models;

/// <summary>2026-12-03-2ab4d: context for the ReadThemeFromImages step — the run's seeds and the admin agent it calls.</summary>
public sealed record ReadThemeFromImagesContext(PipelineContext Pipeline, AgentConfig Agent) : ICommandContext;
