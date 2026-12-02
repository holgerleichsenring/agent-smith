using System.Diagnostics;
using AgentSmith.Application.Services.Pocs.Pipeline;
using AgentSmith.Tests.Architecture;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.Build;

/// <summary>
/// 2026-12-01-9351a: the rendered guard, run by a real shell — a new PoC's folder &lt;root&gt;/&lt;key&gt; and an older PoC's
/// &lt;root&gt;/&lt;project&gt;/&lt;key&gt; both pass; a folder outside the root, one not ending in the PoC's name, or one nested deeper
/// is refused.
/// </summary>
[Trait("TestProcess", "serial")]
[Collection(ExternalProcessCollection.Name)]
public sealed class PocPipelineGuardTests
{
    private const string Sha = "0123456789abcdef0123456789abcdef01234567";

    [Theory]
    [InlineData("42-weather", "apps.v2/pocs/42-weather", 0)]
    [InlineData("todo", "apps.v2/pocs/poc-ann/todo", 0)]
    [InlineData("todo", "elsewhere/poc-ann/todo", 1)]
    [InlineData("todo", "apps.v2/pocs/poc-ann/other", 1)]
    [InlineData("todo", "apps.v2/pocs/a/b/todo", 1)]
    public async Task Guard_FolderShapes_PassOrAreRefused(string name, string folder, int exit)
    {
        var shape = new PocHostShape("ctx", "in", "scan", "push", "trivy", "login", "url", "on", "off");
        var guard = new PocPipelineScripts(new PocPipelineResources(), new PocYamlFill())
            .For(PocPipelineTemplateTests.Values(), shape)["GUARD"];

        (await RunAsync(guard, name, folder)).Should().Be(exit, folder);
    }

    private static async Task<int> RunAsync(string script, string name, string folder)
    {
        var start = new ProcessStartInfo("sh", ["-c", script]) { RedirectStandardError = true, RedirectStandardOutput = true };
        (start.Environment["POC_NAME"], start.Environment["POC_FOLDER"], start.Environment["POC_SHA"]) = (name, folder, Sha);
        (start.Environment["POC_TRIVY_IGNORE"], start.Environment["POC_SECRET_RULES"]) = ("none", "none");
        start.Environment["POC_IGNORE_UNFIXED"] = "false";
        using var process = Process.Start(start)!;
        await process.WaitForExitAsync();
        return process.ExitCode;
    }
}
