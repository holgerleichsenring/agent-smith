using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Persistence;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Server.Services.Admin.Read;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Moq;

namespace AgentSmith.Tests.Admin;

/// <summary>
/// 2026-11-29-c7c2d: the readers now return values the routes answer; the text the assistant's tools hand the model is
/// pinned as it was before, character for character.
/// </summary>
public sealed class AdminReadToolTextTests : IDisposable
{
    private static readonly DateTimeOffset At = new(2026, 11, 29, 10, 0, 0, TimeSpan.Zero);
    private readonly SqliteConnection _connection = MigratedStoreTemplate.OpenCopy();
    private readonly AgentSmithDbContext _db;
    private readonly AdminReadSettings _settings;

    public AdminReadToolTextTests()
    {
        _db = MigratedStoreTemplate.Context(_connection);
        var loader = new Mock<IConfigurationLoader>();
        loader.Setup(l => l.LoadConfig(It.IsAny<string>())).Returns(new AgentSmithConfig
        {
            Dialogue = new DialogueGlobalConfig { AdminReadLimit = 10, AdminResultMaxChars = 10_000 },
        });
        _settings = new AdminReadSettings(loader.Object, new ServerContext("x"));
    }

    [Fact]
    public async Task AdminRead_TheAssistantsToolText_IsUnchanged()
    {
        await SeedAsync();

        var list = await new AdminRunTools(_db, _settings).ListRuns();
        var run = await new AdminRunTools(_db, _settings).ReadRun("r1");
        var events = await new AdminEventTools(_db, _settings).ReadRunEvents("r1");
        var calls = await new AdminCallTools(_db, _settings).ReadLlmCalls("r1");

        list.Should().Be(ExpectedList);
        run.Should().Be(ExpectedRun);
        events.Should().Be(ExpectedEvents);
        calls.Should().Be(ExpectedCalls);
    }

    // Captured from the readers before 2026-11-29-c7c2d; the payload's quotes stay escaped as the tool always wrote them.
    private const string ExpectedList =
        """
        [{"id":"r1","project":"p","pipeline":"code","ticketId":"T-1","status":"success","startedAt":"2026-11-29T10:00:00+00:00","finishedAt":"2026-11-29T10:05:00+00:00","costTotalUsd":1.25,"tokensIn":100,"tokensOut":20,"summary":"done"}]
        """;
    private const string ExpectedRun =
        """
        {"id":"r1","project":"p","pipeline":"code","ticketId":"T-1","status":"success","summary":"done","startedAt":"2026-11-29T10:00:00+00:00","finishedAt":"2026-11-29T10:05:00+00:00","costTotalUsd":1.25,"tokensIn":100,"tokensOut":20,"steps":[{"stepIndex":0,"commandName":"Plan","status":"success","resultMessage":"ok","llmMs":0}],"decisions":[{"stepIndex":0,"category":"Scope","name":"kept","reason":"small"}]}
        """;
    private const string ExpectedEvents =
        """
        [{"seq":1,"type":"StepCompleted","step":0,"timestamp":"2026-11-29T10:00:00+00:00","payload":"{\u0022a\u0022:1}"}]
        """;
    private const string ExpectedCalls =
        """
        {"calls":[{"id":1,"stepIndex":0,"role":"planner","model":"m","tokensIn":100,"tokensOut":20,"cacheRead":0,"cacheWrite":0,"costUsd":1.25,"durationMs":900}],"byRole":[{"key":"planner","calls":1,"tokensIn":100,"tokensOut":20,"cacheRead":0,"cacheWrite":0,"costUsd":1.25}],"byModel":[{"key":"m","calls":1,"tokensIn":100,"tokensOut":20,"cacheRead":0,"cacheWrite":0,"costUsd":1.25}],"total":{"key":"all","calls":1,"tokensIn":100,"tokensOut":20,"cacheRead":0,"cacheWrite":0,"costUsd":1.25}}
        """;

    private async Task SeedAsync()
    {
        _db.Runs.Add(new Run
        {
            Id = "r1", Project = "p", Pipeline = "code", TicketId = "T-1", Status = "success", StartedAt = At,
            FinishedAt = At.AddMinutes(5), CostTotalUsd = 1.25m, TokensIn = 100, TokensOut = 20, Summary = "done",
        });
        _db.RunSteps.Add(new RunStep { RunId = "r1", StepIndex = 0, StepName = "Plan", CommandName = "Plan", Status = "success", ResultMessage = "ok" });
        _db.RunDecisions.Add(new RunDecision { RunId = "r1", StepIndex = 0, Category = "Scope", Name = "kept", Reason = "small" });
        _db.RunEvents.Add(new RunEvent { RunId = "r1", Seq = 1, Type = "StepCompleted", StepIndex = 0, Timestamp = At, PayloadJson = "{\"a\":1}" });
        _db.RunLlmCalls.Add(new RunLlmCall { RunId = "r1", Role = "planner", Model = "m", TokensIn = 100, TokensOut = 20, CostUsd = 1.25m, DurationMs = 900, StepIndex = 0 });
        await _db.SaveChangesAsync();
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }
}
