using System.Net;
using AgentSmith.Server.Mcp;
using AgentSmith.Server.Mcp.Tools;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http.Features;
using static AgentSmith.Tests.Server.Mcp.McpCallResolverTests;

namespace AgentSmith.Tests.Server.Mcp;

/// <summary>2026-11-29-c7c2b: a tool calls the address the server listens on, a wildcard read as loopback.</summary>
public sealed class McpServerAddressTests
{
    [Theory]
    [InlineData("http://127.0.0.1:54321", "http://127.0.0.1:54321/")]
    [InlineData("http://+:8080", "http://127.0.0.1:8080/")]
    [InlineData("http://*:8080", "http://127.0.0.1:8080/")]
    [InlineData("http://0.0.0.0:8080", "http://127.0.0.1:8080/")]
    [InlineData("http://[::]:8080", "http://127.0.0.1:8080/")]
    [InlineData("http://localhost:5000", "http://localhost:5000/")]
    public void Base_AListenAddress_IsTheLoopbackItCalls(string listening, string expected)
    {
        new McpServerAddress(Listening(listening)).Base().ToString().Should().Be(expected);
    }

    [Fact]
    public void Base_PlainHttp_IsPreferredOverHttps()
    {
        new McpServerAddress(Listening("https://+:8443", "http://+:8080")).Base().Port.Should().Be(8080);
    }

    [Fact]
    public async Task McpRouteInvoker_ASpecificListenAddress_IsWhereItSends()
    {
        var recorder = new RecordingHandler();
        var invoker = new McpRouteInvoker(new OneClient(recorder), new McpServerAddress(Listening("http://10.1.2.3:7001")),
            new McpRequestBuilder());
        var call = new McpCallResolver().Resolve(new ReadRunTool().Tool, Args(new { aspect = "overview", run_id = "r1" })).Call!;

        var answer = await invoker.SendAsync(call, "Bearer abc", CancellationToken.None);

        recorder.Seen!.RequestUri!.ToString().Should().Be("http://10.1.2.3:7001/api/runs/r1");
        recorder.Seen.Headers.Authorization!.ToString().Should().Be("Bearer abc");
        answer.Should().Be(new McpRouteAnswer(200, "application/json", "{}"));
    }

    [Fact]
    public async Task McpRouteInvoker_NoAuthorization_SendsNone()
    {
        var recorder = new RecordingHandler();
        var invoker = new McpRouteInvoker(new OneClient(recorder), new McpServerAddress(Listening("http://127.0.0.1:1")),
            new McpRequestBuilder());
        var call = new McpCallResolver().Resolve(new FindTool().Tool, Args(new { kind = "project" })).Call!;

        await invoker.SendAsync(call, "", CancellationToken.None);

        recorder.Seen!.Headers.Authorization.Should().BeNull();
    }

    private static IServer Listening(params string[] addresses)
    {
        var feature = new ServerAddressesFeature();
        foreach (var address in addresses) feature.Addresses.Add(address);
        var features = new FeatureCollection();
        features.Set<IServerAddressesFeature>(feature);
        return new StubServer(features);
    }

    private sealed class StubServer(IFeatureCollection features) : IServer
    {
        public IFeatureCollection Features => features;

        public Task StartAsync<TContext>(IHttpApplication<TContext> application, CancellationToken cancellationToken)
            where TContext : notnull => Task.CompletedTask;

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public void Dispose()
        {
        }
    }

    private sealed class RecordingHandler : HttpMessageHandler
    {
        public HttpRequestMessage? Seen { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Seen = request;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{}", System.Text.Encoding.UTF8, "application/json"),
            });
        }
    }

    private sealed class OneClient(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }
}
