using System.Runtime.InteropServices;
using AgentSmith.Sandbox.Agent.Services;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;

namespace AgentSmith.Sandbox.Agent.Tests.Services;

/// <summary>2026-11-25-9992d: the hardening never stops the agent — off Linux it does nothing, on Linux a libc that
/// cannot be reached is a warning — and on Linux the process ends up non-dumpable.</summary>
public sealed class AgentDumpabilityTests
{
    private const int PrGetDumpable = 3; // not a limit: the prctl option number of PR_GET_DUMPABLE

    [Fact]
    public void Disable_NeverThrows()
    {
        var act = () => new AgentDumpability(NullLogger<AgentDumpability>.Instance).Disable();

        act.Should().NotThrow();
    }

    // The flag is read back through prctl(PR_GET_DUMPABLE). /proc/self/status carries no dumpable line — its
    // 'CoreDumping' field says whether a core dump is in progress — so the earlier check of that file could never
    // pass on Linux (red on every pull request since 2026-11-25).
    [Fact]
    public void Disable_OnLinux_MakesTheProcessNonDumpable()
    {
        if (!OperatingSystem.IsLinux()) return; // only Linux has PR_SET_DUMPABLE

        new AgentDumpability(NullLogger<AgentDumpability>.Instance).Disable();

        Prctl(PrGetDumpable, 0, 0, 0, 0).Should().Be(0);
    }

    [DllImport("libc.so.6", EntryPoint = "prctl", SetLastError = true)]
    private static extern int Prctl(int option, nuint arg2, nuint arg3, nuint arg4, nuint arg5);
}
