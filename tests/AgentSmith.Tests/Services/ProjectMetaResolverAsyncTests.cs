using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Sandbox;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Services;
using FluentAssertions;
using Moq;

namespace AgentSmith.Tests.Services;

public sealed class ProjectMetaResolverAsyncTests
{
    [Fact]
    public async Task ResolveAllAsync_MultipleContexts_ReturnsAll()
    {
        var reader = ReaderWithSubDirs(
            "/work/.codeably/contexts/server",
            "/work/.codeably/contexts/client",
            "/work/.codeably/contexts/docs");
        SetupYaml(reader, "/work/.codeably/contexts/server/context.yaml", "server-yaml");
        SetupYaml(reader, "/work/.codeably/contexts/client/context.yaml", "client-yaml");
        SetupYaml(reader, "/work/.codeably/contexts/docs/context.yaml", "docs-yaml");

        var parser = new Mock<IContextYamlParser>();
        parser.Setup(p => p.Parse("server-yaml")).Returns(ContextYamlParseResult.Ok(new ContextYamlSummary("src/Server", "csharp")));
        parser.Setup(p => p.Parse("client-yaml")).Returns(ContextYamlParseResult.Ok(new ContextYamlSummary("src/Client", "typescript")));
        parser.Setup(p => p.Parse("docs-yaml")).Returns(ContextYamlParseResult.Ok(new ContextYamlSummary("docs", "markdown")));

        var result = await new ProjectMetaResolver(parser.Object).ResolveAllAsync(
            reader.Object, "/work", CancellationToken.None);

        result.Should().BeEquivalentTo(new[]
        {
            new MetaDiscovery("/work/.codeably/contexts/server", "server", "src/Server"),
            new MetaDiscovery("/work/.codeably/contexts/client", "client", "src/Client"),
            new MetaDiscovery("/work/.codeably/contexts/docs", "docs", "docs"),
        });
    }

    [Fact]
    public async Task ResolveAllAsync_SingleDefaultContext_OneEntry()
    {
        var reader = ReaderWithSubDirs("/work/.codeably/contexts/default");
        SetupYaml(reader, "/work/.codeably/contexts/default/context.yaml", "default-yaml");

        var parser = new Mock<IContextYamlParser>();
        parser.Setup(p => p.Parse("default-yaml")).Returns(ContextYamlParseResult.Ok(new ContextYamlSummary(".", "csharp")));

        var result = await new ProjectMetaResolver(parser.Object).ResolveAllAsync(
            reader.Object, "/work", CancellationToken.None);

        result.Should().ContainSingle()
            .Which.Should().Be(new MetaDiscovery("/work/.codeably/contexts/default", "default", "."));
    }

    [Fact]
    public async Task ResolveAllAsync_NoContextsDir_ReturnsEmpty()
    {
        var reader = new Mock<ISandboxFileReader>();
        reader.Setup(r => r.ListAsync("/work/.codeably/contexts", It.IsAny<int?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<string>());

        var result = await new ProjectMetaResolver(Mock.Of<IContextYamlParser>()).ResolveAllAsync(
            reader.Object, "/work", CancellationToken.None);

        result.Should().BeEmpty();
    }

    [Fact]
    public async Task ResolveAllAsync_SubDirMissingContextYaml_Skips()
    {
        var reader = ReaderWithSubDirs(
            "/work/.codeably/contexts/server",
            "/work/.codeably/contexts/broken");
        SetupYaml(reader, "/work/.codeably/contexts/server/context.yaml", "server-yaml");
        SetupYaml(reader, "/work/.codeably/contexts/broken/context.yaml", null);

        var parser = new Mock<IContextYamlParser>();
        parser.Setup(p => p.Parse("server-yaml")).Returns(ContextYamlParseResult.Ok(new ContextYamlSummary("src/Server", "csharp")));

        var result = await new ProjectMetaResolver(parser.Object).ResolveAllAsync(
            reader.Object, "/work", CancellationToken.None);

        result.Should().ContainSingle().Which.ContextName.Should().Be("server");
    }

    [Fact]
    public async Task ResolveAllAsync_ParserErrors_Skips()
    {
        var reader = ReaderWithSubDirs("/work/.codeably/contexts/garbage");
        SetupYaml(reader, "/work/.codeably/contexts/garbage/context.yaml", "not-yaml");

        var parser = new Mock<IContextYamlParser>();
        parser.Setup(p => p.Parse("not-yaml"))
            .Returns(ContextYamlParseResult.Error("(Line: 1, Col: 1): scanner error"));

        var result = await new ProjectMetaResolver(parser.Object).ResolveAllAsync(
            reader.Object, "/work", CancellationToken.None);

        result.Should().BeEmpty();
    }

    [Fact]
    public async Task ResolveAllAsync_ParserThrowsForMissingWorkdir_Skips()
    {
        var reader = ReaderWithSubDirs("/work/.codeably/contexts/missing-workdir");
        SetupYaml(reader, "/work/.codeably/contexts/missing-workdir/context.yaml", "yaml");

        var parser = new Mock<IContextYamlParser>();
        parser.Setup(p => p.Parse("yaml"))
            .Throws(new InvalidOperationException("missing meta.workdir"));

        var result = await new ProjectMetaResolver(parser.Object).ResolveAllAsync(
            reader.Object, "/work", CancellationToken.None);

        result.Should().BeEmpty();
    }

    private static Mock<ISandboxFileReader> ReaderWithSubDirs(params string[] subDirs)
    {
        var mock = new Mock<ISandboxFileReader>();
        mock.Setup(r => r.ListAsync("/work/.codeably/contexts", It.IsAny<int?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(subDirs);
        return mock;
    }

    private static void SetupYaml(Mock<ISandboxFileReader> reader, string path, string? content)
    {
        reader.Setup(r => r.TryReadAsync(path, It.IsAny<CancellationToken>()))
            .ReturnsAsync(content);
    }
}
