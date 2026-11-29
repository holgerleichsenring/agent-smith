using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;

namespace AgentSmith.Server.Mcp;

/// <summary>
/// 2026-11-29-c7c2b: where this server can call itself — the address it listens on, read from the listener rather
/// than configured, a wildcard host read as loopback. Plain HTTP is preferred: a loopback call has no certificate name
/// to match.
/// </summary>
internal sealed partial class McpServerAddress(IServer server)
{
    public Uri Base()
    {
        var addresses = server.Features.Get<IServerAddressesFeature>()?.Addresses ?? [];
        var chosen = addresses.FirstOrDefault(a => a.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
            ?? addresses.FirstOrDefault()
            ?? throw new InvalidOperationException("The server listens on no address, so a tool has nowhere to call.");
        return new Uri(Listen().Replace(chosen, m => m.Groups["scheme"].Value + Loopback(m.Groups["host"].Value)
            + m.Groups["rest"].Value).TrimEnd('/') + "/");
    }

    private static string Loopback(string host) => host switch
    {
        // [::] is a dual-mode socket, which accepts IPv4 too; 127.0.0.1 answers even where IPv6 loopback is off.
        "+" or "*" or "0.0.0.0" or "[::]" => "127.0.0.1",
        _ => host,
    };

    [GeneratedRegex(@"^(?<scheme>[a-zA-Z]+://)(?<host>\[[^\]]*\]|[^:/]+)(?<rest>.*)$")]
    private static partial Regex Listen();
}
