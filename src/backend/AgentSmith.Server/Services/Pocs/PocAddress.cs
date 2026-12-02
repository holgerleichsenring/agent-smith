using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Entities;

namespace AgentSmith.Server.Services.Pocs;

/// <summary>2026-12-02-d593: a PoC's host on its target (2026-12-01-b518d) and its link — the address that answered, else
/// https://&lt;host&gt; — given only while the PoC is ready (2026-12-01-7cfbc). The list, the detail page and the revision
/// page read it here.</summary>
internal static class PocAddress
{
    public static string? HostOf(PocsConfig config, Poc poc) =>
        config.Targets.FirstOrDefault(t => string.Equals(t.Name, poc.Target, StringComparison.OrdinalIgnoreCase))?.HostOf(poc.Address);

    public static string? UrlOf(Poc poc, string? host, PocRunningRollout? running) =>
        poc.State == PocStates.Ready ? PocRunningRollout.UrlOf(host, running) : null;
}
