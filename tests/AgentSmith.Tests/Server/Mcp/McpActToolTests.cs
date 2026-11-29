using System.Text.Json;
using AgentSmith.Server.Mcp;
using AgentSmith.Server.Mcp.Tools;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using static AgentSmith.Tests.Server.Mcp.McpCallResolverTests;

namespace AgentSmith.Tests.Server.Mcp;

/// <summary>
/// 2026-11-29-c7c2c: the act tools as a client is offered them and the requests they make — each the request the
/// dashboard's control sends to the same route.
/// </summary>
[Trait("TestProcess", "env-3")]
[Collection(EnvVarCollection.Name)]
public sealed class McpActToolTests
{
    private static readonly Uri Server = new("http://127.0.0.1:5000/");

    private static readonly string[] Acts =
        ["send_message", "answer", "work_it_out", "control_run", "control_series", "merge", "control_ticket", "control_project"];

    private readonly McpToolSchema _schema = new();

    [Fact]
    public void McpAct_EveryActTool_IsAnnotatedDestructive()
    {
        var acts = OperatorCatalog.Composed().Tools.Where(t => t.Effect == McpToolEffect.Act).ToList();

        acts.Select(t => t.Name).Should().Equal(Acts);
        foreach (var described in acts.Select(_schema.Describe))
        {
            described.Annotations!.DestructiveHint.Should().BeTrue($"{described.Name} can start runs, land code or end work");
            described.Annotations.ReadOnlyHint.Should().BeFalse();
        }
    }

    // Every act value with every argument it takes, and the request the dashboard's control sends for it.
    public static TheoryData<string, string, string, string, string?> EveryActValue => new()
    {
        { "send_message", """{"dialog_id":"d","text":"hi"}""", "POST", "/api/spec-dialog/messages", """{"dialogId":"d","text":"hi"}""" },
        { "answer", """{"kind":"run_question","run_id":"r","text":"a","comment":"c"}""", "POST", "/api/runs/r/answer", """{"answer":"a","comment":"c"}""" },
        { "answer", """{"kind":"proposal","dialog_id":"d","text":"reject","proposal_id":"p"}""", "POST", "/api/spec-dialog/messages", """{"dialogId":"d","text":"reject","proposalId":"p"}""" },
        { "answer", """{"kind":"series_question","dialog_id":"d","text":"a"}""", "POST", "/api/spec-dialog/messages", """{"dialogId":"d","text":"a"}""" },
        { "work_it_out", """{"action":"open","dialog_id":"d","text":"t","project":"p","ticket_id":"7"}""", "POST", "/api/spec-dialog/messages", """{"dialogId":"d","text":"t","project":"p","ticketId":"7"}""" },
        { "work_it_out", """{"action":"resume","session_id":"s","dialog_id":"d"}""", "POST", "/api/spec-dialog/conversations/s/resume", """{"dialogId":"d"}""" },
        { "work_it_out", """{"action":"delete","session_id":"s"}""", "DELETE", "/api/spec-dialog/conversations/s", null },
        { "work_it_out", """{"action":"ratify_mock","session_id":"s","spec_id":"x","version":2}""", "POST", "/api/spec-dialog/conversations/s/mocks/x/ratify", """{"version":2}""" },
        { "control_run", """{"action":"cancel","run_id":"r"}""", "POST", "/api/runs/r/cancel", null },
        { "control_run", """{"action":"retry","run_id":"r"}""", "POST", "/api/runs/r/retry", null },
        { "control_run", """{"action":"judge","run_id":"r","criterion":"c","machine_status":"met","human_status":"unmet","reason":"w"}""", "POST", "/api/runs/r/judgements", """{"criterion":"c","machineStatus":"met","humanStatus":"unmet","reason":"w"}""" },
        { "control_run", """{"action":"withdraw_judgement","run_id":"r","criterion":"c"}""", "DELETE", "/api/runs/r/judgements?criterion=c", null },
        { "control_series", """{"action":"pause","dialog_id":"d"}""", "POST", "/api/spec-dialog/d/series/pause", null },
        { "control_series", """{"action":"resume","dialog_id":"d"}""", "POST", "/api/spec-dialog/d/series/resume", null },
        { "control_series", """{"action":"start_ticket","series_id":"s","ticket_id":"7"}""", "POST", "/api/series-runs/s/tickets/7/start", null },
        { "merge", """{"series_id":"s","ticket_id":"7"}""", "POST", "/api/series-runs/s/tickets/7/merge", null },
        { "control_ticket", """{"action":"close","project":"p","ticket_id":"7","note":"n","close_pull_requests":true,"close_on_tracker":false}""", "POST", "/api/tickets/p/7/close", """{"note":"n","closePullRequests":true,"closeOnTracker":false}""" },
        { "control_ticket", """{"action":"reopen","project":"p","ticket_id":"7"}""", "POST", "/api/tickets/p/7/reopen", null },
        { "control_ticket", """{"action":"derive_specs","project":"p","ticket_id":"7","mode":"preview"}""", "POST", "/api/tickets/p/7/derive-specs", """{"mode":"preview"}""" },
        { "control_ticket", """{"action":"refresh_base","project":"p","ticket_id":"7","url":"u"}""", "POST", "/api/tickets/p/7/refresh-base", """{"url":"u"}""" },
        { "control_ticket", """{"action":"follow_up","project":"p","ticket_id":"7","run_id":"r","spec_id":"x","index":1}""", "POST", "/api/tickets/p/7/follow-ups", """{"runId":"r","specId":"x","index":1}""" },
        { "control_ticket", """{"action":"landed_by_hand","project":"p","ticket_id":"7","note":"n"}""", "POST", "/api/tickets/p/7/landed-by-hand", """{"note":"n"}""" },
        { "control_ticket", """{"action":"default_verdicts","project":"p","ticket_id":"7","verdicts":[{"id":1,"verdict":"keep"}]}""", "POST", "/api/tickets/p/7/defaults/verdicts", """[{"id":1,"verdict":"keep"}]""" },
        { "control_project", """{"action":"init","project":"p","refresh_principles":true}""", "POST", "/api/projects/p/init", """{"refreshPrinciples":true}""" },
        { "control_project", """{"action":"deploy","project":"p","context":"c","environment":"e","version":"1","context_repo":"r","ticket_id":"7"}""", "POST", "/api/projects/p/deployments", """{"context":"c","environment":"e","version":"1","contextRepo":"r","ticketId":"7"}""" },
        { "control_project", """{"action":"delete_memory","project":"p","slug":"m"}""", "DELETE", "/api/projects/p/memories/m", null },
    };

    [Theory]
    [MemberData(nameof(EveryActValue))]
    public void McpAct_EveryActValue_BuildsTheRequestItsRouteReads(string tool, string arguments, string method, string path, string? body)
    {
        var request = new McpRequestBuilder().Build(new McpCallResolver().Resolve(OperatorCatalog.Composed().Find(tool)!,
            JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(arguments)).Call!, Server);

        request.Method.Method.Should().Be(method);
        request.RequestUri!.PathAndQuery.Should().Be(path);
        (request.Content is null ? null : Body(request)).Should().Be(body);
    }

    [Fact]
    public void McpAct_EveryActValue_IsInTheRequestTable()
    {
        var covered = EveryActValue.Select(row => (string)row[0] + "/" + (JsonSerializer.Deserialize<Dictionary<string, JsonElement>>((string)row[1])!
            .Where(a => a.Key is "kind" or "action").Select(a => a.Value.GetString()).SingleOrDefault() ?? ""));
        var values = OperatorCatalog.Composed().Tools.Where(t => t.Effect == McpToolEffect.Act)
            .SelectMany(t => t.Selector is null ? [t.Name + "/"] : t.Values.Select(v => $"{t.Name}/{v}"));

        covered.Should().BeEquivalentTo(values);
    }

    [Fact]
    public void McpAct_ControlSeriesPause_FixesTheActSegment()
    {
        var tool = new ControlSeriesTool().Tool;

        Build(tool, new { action = "pause", dialog_id = "d-1" }).RequestUri!.PathAndQuery.Should().Be("/api/spec-dialog/d-1/series/pause");
        Build(tool, new { action = "resume", dialog_id = "d-1" }).RequestUri!.PathAndQuery.Should().Be("/api/spec-dialog/d-1/series/resume");
        new McpCallResolver().Resolve(tool, Args(new { action = "pause", dialog_id = "d-1", act = "stop" })).Refusal
            .Should().Be("control_series action=pause takes no act; it takes dialog_id.");
    }

    [Fact]
    public void McpAct_AnswerProposal_Approve_DecidesThatProposal()
    {
        var request = Build(new AnswerTool().Tool, new { kind = "proposal", dialog_id = "d-1", text = "approve", proposal_id = "p-7" });

        request.Method.Should().Be(HttpMethod.Post);
        request.RequestUri!.PathAndQuery.Should().Be("/api/spec-dialog/messages");
        Body(request).Should().Be("""{"dialogId":"d-1","text":"approve","proposalId":"p-7"}""",
            "the body the dashboard's Approve posts: the decision word and the proposal it decides");
    }

    [Fact]
    public void McpAct_AnswerRunQuestion_SendsTheAnswerField()
    {
        var request = Build(new AnswerTool().Tool, new { kind = "run_question", run_id = "r-1", text = "15 minutes" });

        request.RequestUri!.PathAndQuery.Should().Be("/api/runs/r-1/answer");
        Body(request).Should().Be("""{"answer":"15 minutes"}""");
    }

    [Fact]
    public void McpAct_WorkItOutOpen_SendsTheProjectAndTicket()
    {
        var request = Build(new WorkItOutTool().Tool, new { action = "open", dialog_id = "d-new", text = "a widget", project = "alpha", ticket_id = "7" });

        Body(request).Should().Be("""{"dialogId":"d-new","text":"a widget","project":"alpha","ticketId":"7"}""");
    }

    [Fact]
    public void McpAct_DefaultVerdicts_SendsTheArrayAsTheWholeBody()
    {
        var tool = new ControlTicketTool().Tool;

        var request = Build(tool, new { action = "default_verdicts", project = "alpha", ticket_id = "7",
            verdicts = new object[] { new { id = 3, verdict = "keep" } } });

        request.RequestUri!.PathAndQuery.Should().Be("/api/tickets/alpha/7/defaults/verdicts");
        Body(request).Should().Be("""[{"id":3,"verdict":"keep"}]""");
        Build(tool, new { action = "default_verdicts", project = "alpha", ticket_id = "7" }).Content.Should().BeNull();
    }

    [Fact]
    public void McpAct_ABodyRouteCalledWithoutFields_SendsAnEmptyObject()
    {
        var request = Build(new ControlTicketTool().Tool, new { action = "landed_by_hand", project = "alpha", ticket_id = "7" });

        Body(request).Should().Be("{}", "the route reads a body, so one is sent");
        Build(new ControlTicketTool().Tool, new { action = "reopen", project = "alpha", ticket_id = "7" }).Content.Should().BeNull();
    }

    [Fact]
    public void McpAct_WithdrawJudgement_SendsTheCriterionAsQuery()
    {
        var request = Build(new ControlRunTool().Tool, new { action = "withdraw_judgement", run_id = "r-1", criterion = "a b" });

        request.Method.Should().Be(HttpMethod.Delete);
        request.RequestUri!.PathAndQuery.Should().Be("/api/runs/r-1/judgements?criterion=a%20b");
    }

    [Fact]
    public void Describe_AnArrayParameter_OffersObjectItems_AndTheSelectorCarriesOnlyItsEnum()
    {
        var properties = _schema.Describe(new ControlTicketTool().Tool).InputSchema.GetProperty("properties");

        properties.GetProperty("verdicts").GetProperty("type").GetString().Should().Be("array");
        properties.GetProperty("verdicts").GetProperty("items").GetProperty("type").GetString().Should().Be("object");
        properties.GetProperty("action").TryGetProperty("description", out _).Should().BeFalse();
    }

    [Fact]
    public void Render_AnEmptySuccess_SaysTheStatus()
    {
        var result = new McpResultRenderer(new McpJsonCompactor(), new McpArrayPager())
            .Render(new McpRouteAnswer(202, null, ""), new McpCall(McpBinding.Post(null, "/"), new Dictionary<string, JsonElement>()));

        result.IsError.Should().NotBe(true);
        result.Content.OfType<ModelContextProtocol.Protocol.TextContentBlock>().Single().Text.Should().Be("The route answered 202.");
    }

    private static string Body(HttpRequestMessage request) => request.Content!.ReadAsStringAsync().Result;

    private static HttpRequestMessage Build(McpTool tool, object arguments) =>
        new McpRequestBuilder().Build(new McpCallResolver().Resolve(tool, Args(arguments)).Call!, Server);
}
