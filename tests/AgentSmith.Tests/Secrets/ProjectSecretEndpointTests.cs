using System.Net;
using AgentSmith.Contracts.Models;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using static AgentSmith.Tests.Secrets.ProjectSecretsFixture;

namespace AgentSmith.Tests.Secrets;

/// <summary>
/// 2026-11-30-9f35a, over HTTP on an enforcing server: a person bound to alpha with a role carrying secrets.write writes
/// alpha's values through a project-secrets run of alpha with no global grant; a binding of another project answers the
/// empty 404; a binding of alpha without secrets.write answers 403; GET names names, never values; no answer, run line
/// or log line carries a value.
/// </summary>
[Trait("TestProcess", "env-1")]
[Collection(EnvVarCollection.Name)]
public sealed class ProjectSecretEndpointTests(ProjectSecretsFixture fixture) : IClassFixture<ProjectSecretsFixture>
{
    private const string Value = "sk-project-value-9f35a";

    [Fact]
    public async Task ProjectSecretsRoute_BindingWithSecretsWriteInProject_Writes()
    {
        var alpha = await fixture.ProjectRowAsync("alpha");

        var put = await fixture.CallAsync(AlphaOwners, HttpMethod.Put, "/api/projects/alpha/secrets",
            new { set = new[] { new { name = "DB_URL", value = Value } } });

        var answer = await put.Content.ReadAsStringAsync();
        put.StatusCode.Should().Be(HttpStatusCode.OK, answer);
        answer.Should().Contain("DB_URL (set)").And.Contain("runId").And.NotContain(Value);
        (await fixture.ReadAsync(db => db.Set<StoredSecret>().AsNoTracking().CountAsync(s => s.Scope == SecretScope.Project(alpha).Text && s.Name == "DB_URL")))
            .Should().Be(1);
        var ran = System.Text.Json.JsonDocument.Parse(answer).RootElement;
        AgentSmith.Application.Services.RunIdGenerator.CanonicalRegex.IsMatch(ran.GetProperty("runId").GetString()!)
            .Should().BeTrue("the write ran as a project-secrets run of alpha, named on its line");
        ran.GetProperty("line").GetString().Should().StartWith("The secrets of project 'alpha' were written by");
        fixture.Logs.Entries.Should().NotContain(e => e.Message.Contains(Value));
    }

    [Fact]
    public async Task ProjectSecretsRoute_Get_AnswersNamesNeverValues()
    {
        await fixture.ProjectRowAsync("alpha");
        (await fixture.CallAsync(AlphaOwners, HttpMethod.Put, "/api/projects/alpha/secrets",
            new { set = new[] { new { name = "READ_ME", value = Value } } })).EnsureSuccessStatusCode();

        var get = await fixture.CallAsync(AlphaOwners, HttpMethod.Get, "/api/projects/alpha/secrets");

        var shown = await get.Content.ReadAsStringAsync();
        get.StatusCode.Should().Be(HttpStatusCode.OK, shown);
        shown.Should().Contain("READ_ME").And.Contain("setBy").And.NotContain(Value);
    }

    [Fact]
    public async Task ProjectSecretsRoute_BindingInAnotherProject_Answers404()
    {
        await fixture.ProjectRowAsync("alpha");

        var put = await fixture.CallAsync(BetaOwners, HttpMethod.Put, "/api/projects/alpha/secrets",
            new { set = new[] { new { name = "DB_URL", value = Value } } });
        var get = await fixture.CallAsync(BetaOwners, HttpMethod.Get, "/api/projects/alpha/secrets");

        (put.StatusCode, get.StatusCode).Should().Be((HttpStatusCode.NotFound, HttpStatusCode.NotFound));
    }

    [Fact]
    public async Task ProjectSecretsRoute_OperatorBindingWithoutSecretsWrite_Answers403()
    {
        await fixture.ProjectRowAsync("alpha");

        var put = await fixture.CallAsync(AlphaOperators, HttpMethod.Put, "/api/projects/alpha/secrets",
            new { set = new[] { new { name = "DB_URL", value = Value } } });

        put.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    // 2026-11-30-9f35d: every answer path resolves the inbox that answers a secret question only with the fixed text.
    [Fact]
    public void AnswerInbox_TheServersComposition_IsTheSecretAnswerInbox() =>
        Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions
            .GetRequiredService<AgentSmith.Contracts.Services.IDialogueAnswerInbox>(fixture.Server.Services)
            .Should().BeOfType<AgentSmith.Server.Services.Dialogue.SecretAnswerInbox>();

    [Fact]
    public async Task ProjectSecretsRoute_InstallationSecretRoute_StaysClosedToAProjectBinding()
    {
        var get = await fixture.CallAsync(AlphaOwners, HttpMethod.Get, "/api/config/secret-values");

        get.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
}
