using AgentSmith.Application.Models;
using AgentSmith.Application.Services;
using AgentSmith.Application.Services.Admin.Theme;
using AgentSmith.Application.Services.Handlers;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Events;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Providers;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Core.Services.Configuration.Theme;
using AgentSmith.Tests.Configuration.Theme;
using AgentSmith.Tests.TestHelpers;
using FluentAssertions;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;

namespace AgentSmith.Tests.Admin.Theme;

/// <summary>
/// 2026-12-03-2ab4d: the theme read's one step — a vision call on the admin agent, the theme rule over its answer, one
/// retry in the same conversation with the problems quoted, the draft published as an event and nothing else.
/// </summary>
public sealed class ReadThemeFromImagesHandlerTests
{
    private const string RunId = "run-theme-1";
    private static readonly DialogImage Shot = new("image/png", [0x89, 0x50, 0x4E, 0x47, 1, 2, 3]);

    private readonly RecordingEventPublisher _events = EventTestStubs.Recording();

    [Fact]
    public async Task Execute_AValidAnswer_PublishesOneEvent_AfterOneCall()
    {
        var model = new ScriptedModel(Valid);
        var pipeline = Pipeline();

        var result = await Handler(model).ExecuteAsync(new ReadThemeFromImagesContext(pipeline, Vision), default);

        result.IsSuccess.Should().BeTrue();
        model.Calls.Should().ContainSingle();
        var drafted = _events.Events.Should().ContainSingle().Which.Should().BeOfType<ThemeDraftReadEvent>().Subject;
        (drafted.RunId, drafted.DesignMd, drafted.Problems.Count).Should().Be((RunId, Valid, 0));
        pipeline.TryGet<IReadOnlyList<DialogImage>>(ContextKeys.ThemeReadImages, out _).Should().BeFalse("the screenshots are never kept");
    }

    [Fact]
    public async Task Execute_AnInvalidThenValidAnswer_AsksTwice_WithTheImagesTheFirstAnswerAndTheQuotedProblems()
    {
        var model = new ScriptedModel(Illegible, "```markdown\n" + Valid + "\n```");
        var pipeline = Pipeline();

        await Handler(model).ExecuteAsync(new ReadThemeFromImagesContext(pipeline, Vision), default);

        model.Calls.Should().HaveCount(2);
        var second = model.Calls[1];
        second[1].Contents.OfType<DataContent>().Should().ContainSingle().Which.MediaType.Should().Be("image/png");
        second[2].Role.Should().Be(ChatRole.Assistant);
        second[2].Text.Should().Be(Illegible);
        second[3].Text.Should().Contain("> ").And.Contain("app-text #2a2a2a");
        PipelineCostTracker.GetOrCreate(pipeline).CallCount.Should().Be(2);
        _events.Events.OfType<ThemeDraftReadEvent>().Single().Should().Match<ThemeDraftReadEvent>(e => e.DesignMd == Valid && e.Problems.Count == 0);
    }

    [Fact]
    public async Task Execute_TwoInvalidAnswers_PublishTheDraftWithItsProblems()
    {
        var model = new ScriptedModel(Illegible, Illegible);

        var result = await Handler(model).ExecuteAsync(new ReadThemeFromImagesContext(Pipeline(), Vision), default);

        result.IsSuccess.Should().BeTrue();
        model.Calls.Should().HaveCount(2);
        var drafted = _events.Events.OfType<ThemeDraftReadEvent>().Single();
        drafted.DesignMd.Should().Be(Illegible);
        drafted.Problems.Should().Contain(p => p.Contains("app-text #2a2a2a"));
    }

    [Fact]
    public async Task Execute_ANonVisionAgent_MakesNoCall()
    {
        var model = new ScriptedModel(Valid);

        var result = await Handler(model).ExecuteAsync(
            new ReadThemeFromImagesContext(Pipeline(), new AgentConfig { SupportsVision = false }), default);

        result.IsSuccess.Should().BeFalse();
        result.Message.Should().Contain("supports_vision").And.Contain("dialogue.admin_agent");
        model.Calls.Should().BeEmpty();
        _events.Events.Should().BeEmpty();
    }

    private static readonly AgentConfig Vision = new() { SupportsVision = true };

    private static string Valid => ThemeSamples.Design(ThemeSamples.Dark());

    private static string Illegible
    {
        get
        {
            var dark = ThemeSamples.Dark();
            dark["app-text"] = "#2a2a2a";
            return ThemeSamples.Design(dark);
        }
    }

    private ReadThemeFromImagesHandler Handler(ScriptedModel model) => new(
        new ThemeDraftCall(model, EventTestStubs.RunContext), new ThemeCheck(), _events, TimeProvider.System,
        NullLogger<ReadThemeFromImagesHandler>.Instance);

    private static PipelineContext Pipeline()
    {
        var pipeline = new PipelineContext();
        pipeline.Set(ContextKeys.RunId, RunId);
        pipeline.Set<IReadOnlyList<DialogImage>>(ContextKeys.ThemeReadImages, [Shot]);
        return pipeline;
    }

    // Each call's messages as the model was shown them, and a usage so the cost tracker counts it.
    private sealed class ScriptedModel(params string[] answers) : IChatClientFactory, IChatClient
    {
        private readonly Queue<string> _answers = new(answers);

        public List<List<ChatMessage>> Calls { get; } = [];

        public IChatClient Create(AgentConfig agent, TaskType task, int? maxIterations = null, MasterLoopHooks? masterLoopHooks = null) => this;
        public int GetMaxOutputTokens(AgentConfig agent, TaskType task) => 4096;
        public string GetModel(AgentConfig agent, TaskType task) => "stub-model";

        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            Calls.Add([.. messages]);
            return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, _answers.Dequeue()))
            {
                Usage = new UsageDetails { InputTokenCount = 100, OutputTokenCount = 50 },
            });
        }

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public object? GetService(Type serviceType, object? serviceKey = null) => null;
        public void Dispose() { }
    }
}
