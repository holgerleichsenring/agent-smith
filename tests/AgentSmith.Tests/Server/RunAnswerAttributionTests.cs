using System.Security.Claims;
using AgentSmith.Contracts.Dialogue;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Series;
using AgentSmith.Contracts.Services;
using AgentSmith.Server.Extensions;
using AgentSmith.Server.Services.Series;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Moq;

namespace AgentSmith.Tests.Server;

/// <summary>2026-11-29-c7c2c: a run's answer names who gave it — the caller's actor, a personal token's label included.</summary>
public sealed class RunAnswerAttributionTests
{
    [Theory]
    [InlineData(null, "ada")]
    [InlineData("agent", "ada (token agent)")]
    public async Task RunAnswer_RecordsTheCallersActor(string? tokenLabel, string expected)
    {
        var transport = new Mock<IDialogueTransport>();
        var checkpoints = new Mock<IRunCheckpointStore>();
        checkpoints.Setup(c => c.GetByRunIdAsync("r-1", It.IsAny<CancellationToken>())).ReturnsAsync(new RunCheckpointRecord(
            "r-1", "alpha", "42", null, "code", "job-1", "q-1", "{}", "[]", "{}", 1, DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow.AddHours(1), null));
        var claims = new List<Claim> { new("sub", "ada") };
        if (tokenLabel is not null) claims.Add(new("agentsmith_token_label", tokenLabel));
        var scheme = tokenLabel is null ? "Bearer" : "PersonalAccessToken"; // a label is read only off a token's identity
        var ctx = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(claims, scheme, "sub", "roles")) };

        await RunControlEndpoints.AnswerAsync("r-1", new RunControlEndpoints.AnswerRequest("yes"), checkpoints.Object,
            transport.Object, new SeriesLedRun(Mock.Of<ISeriesRunStore>(), new AgentSmithConfig()), ctx,
            new AgentSmith.Application.Services.Secrets.SecretAnswer(new AgentSmith.Application.Services.Secrets.NoProjectSecretStates()), default);

        transport.Verify(t => t.PublishAnswerAsync("job-1",
            It.Is<DialogAnswer>(a => a.AnsweredBy == expected && a.Answer == "yes"), It.IsAny<CancellationToken>()), Times.Once);
    }
}
