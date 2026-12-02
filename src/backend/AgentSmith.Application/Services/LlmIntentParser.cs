using System.Text.Json;
using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Json;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Events;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Providers;
using AgentSmith.Contracts.Services;
using AgentSmith.Domain.Exceptions;
using AgentSmith.Domain.Models;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using AgentSmith.Contracts.Naming;

namespace AgentSmith.Application.Services;

/// <summary>
/// Parses free-text user input (Slack, Teams) into a PipelineRequest via LLM.
/// Uses the configured Reasoning task type (typically Haiku) for cheap intent
/// classification. Also implements IIntentParser for backward compatibility.
/// </summary>
public sealed class LlmIntentParser(
    IChatClientFactory chatClientFactory,
    IConfigurationLoader configLoader,
    AgentConfig haikusConfig,
    IRunContextAccessor runContext,
    ILogger<LlmIntentParser> logger) : IIntentParser
{
    private const string SystemPrompt = """
        You are an intent parser for codeably, an AI orchestration framework.
        Parse the user's message into a structured command.

        Respond with valid JSON only, no markdown, no explanation.
        {
          "pipeline": "one of the available pipelines named in the user message",
          "project": "project-name",
          "ticket_id": "123 or null if not applicable",
          "confidence": 0.0-1.0
        }

        If you cannot determine the pipeline or project, set confidence to 0.
        """;

    public async Task<PipelineRequest> ParseToPipelineRequestAsync(
        string userInput,
        string configPath,
        CancellationToken cancellationToken)
    {
        var config = configLoader.LoadConfig(configPath);
        var projectNames = string.Join(", ", config.Projects.Keys);
        var pipelineNames = string.Join(", ", PipelinePresets.Names);

        var userPrompt = $"""
            Available projects: {projectNames}
            Available pipelines: {pipelineNames}

            User message: {userInput}
            """;

        var chat = chatClientFactory.Create(haikusConfig, TaskType.Reasoning);
        var maxTokens = chatClientFactory.GetMaxOutputTokens(haikusConfig, TaskType.Reasoning);
        var messages = new List<ChatMessage>
        {
            new(ChatRole.System, SystemPrompt),
            new(ChatRole.User, userPrompt),
        };
        using var _scope = runContext.BeginCallScope(
            "intent-parser", SkillExecutionPhase.Investigate.ToString());
        var response = await chat.GetResponseAsync(messages,
            new ChatOptions { MaxOutputTokens = maxTokens }, cancellationToken);

        return ParseResponse(response.Text ?? string.Empty, userInput);
    }

    /// <summary>
    /// Legacy IIntentParser implementation. Extracts ticket + project only.
    /// </summary>
    public async Task<ParsedIntent> ParseAsync(
        string userInput, CancellationToken cancellationToken)
    {
        var request = await ParseToPipelineRequestAsync(userInput, ProductConfigFile.RelativeDefault, cancellationToken);

        var ticketId = request.TicketId ?? throw new ConfigurationException(
            $"Could not extract ticket ID from input: '{userInput}'");

        return new ParsedIntent(ticketId, new ProjectName(request.ProjectName));
    }

    private PipelineRequest ParseResponse(string response, string originalInput)
    {
        try
        {
            // 2026-10-26-cb25d: the object wherever it sits in the answer; none is the same failure as bad JSON.
            return JsonAnswerReader.ReadObject(response, root => Request(root, originalInput))
                ?? throw new JsonException("The answer carries no JSON object.");
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to parse LLM intent response");
            throw new ConfigurationException(
                $"Could not parse intent from '{originalInput}'. LLM response was not valid JSON.");
        }
    }

    private PipelineRequest Request(JsonElement root, string originalInput)
    {
        var pipeline = root.GetProperty("pipeline").GetString() ?? PipelinePresets.CodeName;
        var project = root.GetProperty("project").GetString() ?? "";
        var ticketStr = root.TryGetProperty("ticket_id", out var tid) ? tid.GetString() : null;
        var confidence = JsonValueReader.Double(root, "confidence");

        if (confidence < 0.5)
        {
            logger.LogWarning("Low confidence ({Confidence}) parsing '{Input}'", confidence, originalInput);
        }

        var ticketId = !string.IsNullOrWhiteSpace(ticketStr) && ticketStr != "null"
            ? new TicketId(ticketStr) : null;

        logger.LogInformation(
            "LLM intent: pipeline={Pipeline}, project={Project}, ticket={Ticket}, confidence={Confidence}",
            pipeline, project, ticketStr ?? "none", confidence);

        return new PipelineRequest(project, pipeline, ticketId, Headless: true);
    }
}
