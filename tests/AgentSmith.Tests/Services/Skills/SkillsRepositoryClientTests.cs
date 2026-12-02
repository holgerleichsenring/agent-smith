using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Core.Services.Skills;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.Services.Skills;

/// <summary>
/// 2026-12-02-2558: a release is fetched as codeably-skills-&lt;version&gt;.tar.gz — the only asset name
/// from codeably-skills v5.51.0 on, whichever repository URL serves it.
/// </summary>
public sealed class SkillsRepositoryClientTests
{
    [Fact]
    public void ResolveReleaseUrl_NamesCodeablyAsset()
    {
        using var http = new HttpClient();
        var sut = new SkillsRepositoryClient(
            http, Mock.Of<ICatalogTarballExtractor>(), NullLogger<SkillsRepositoryClient>.Instance);

        var url = sut.ResolveReleaseUrl("v5.51.0");

        url.AbsolutePath.Should().EndWith("/releases/download/v5.51.0/codeably-skills-v5.51.0.tar.gz");
    }
}
