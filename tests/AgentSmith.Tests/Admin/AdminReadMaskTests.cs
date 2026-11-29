using AgentSmith.Contracts.Runs;
using AgentSmith.Contracts.Services;
using AgentSmith.Server.Services.Admin.Read;
using FluentAssertions;
using Moq;

namespace AgentSmith.Tests.Admin;

/// <summary>2026-11-29-c7c2d: the one admin read mask — a route's JSON keeps a value with '+' or '&lt;' literal, so it is masked.</summary>
public sealed class AdminReadMaskTests
{
    private const string Secret = "abc+def<ghi/jkl";
    private readonly AdminReadMask _mask = new(new SecretMasker(Mock.Of<ISecretValues>(s => s.All() == new[] { Secret })));

    [Fact]
    public void AdminReadMask_Json_MasksAValueJsonWouldOtherwiseEscape() =>
        _mask.Json(new { Token = Secret, Note = (string?)null }).Should().Be("{\"token\":\"[masked-secret]\"}");

    [Fact]
    public void AdminReadMask_Apply_ReplacesEveryConfiguredValue() =>
        _mask.Apply($"a {Secret} b {Secret}").Should().Be("a [masked-secret] b [masked-secret]");
}
