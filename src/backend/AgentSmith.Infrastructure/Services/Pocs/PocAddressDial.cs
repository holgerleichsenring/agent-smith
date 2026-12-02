using System.Net;
using System.Net.Sockets;

namespace AgentSmith.Infrastructure.Services.Pocs;

/// <summary>
/// 2026-12-02-d5ff: the dial of a PoC address check. A PoC's host is the operator's domain_pattern with a person's label
/// in it, so a pattern on a wildcard-DNS service could point it anywhere; the dial resolves once, refuses loopback,
/// link-local (cloud metadata) and unspecified addresses, and connects to the addresses it checked. Private ranges stay
/// allowed: PoCs are often served on an internal ingress.
/// </summary>
public static class PocAddressDial
{
    public static async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext context, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        var host = context.DnsEndPoint.Host.Trim('[', ']');
        var addresses = IPAddress.TryParse(host, out var literal) ? [literal] : await Dns.GetHostAddressesAsync(host, ct);
        if (addresses.Length == 0) throw new HttpRequestException($"refused: '{host}' resolves to no address");
        if (addresses.FirstOrDefault(IsRefused) is { } refused)
            throw new HttpRequestException($"refused: '{host}' resolves to {refused}, a loopback or link-local address");
        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(addresses, context.DnsEndPoint.Port, ct);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    public static bool IsRefused(IPAddress address)
    {
        ArgumentNullException.ThrowIfNull(address);
        var a = address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;
        if (IPAddress.IsLoopback(a) || a.Equals(IPAddress.Any) || a.Equals(IPAddress.IPv6Any)) return true;
        if (a.AddressFamily == AddressFamily.InterNetworkV6) return a.IsIPv6LinkLocal;
        var bytes = a.GetAddressBytes();
        return bytes[0] == 169 && bytes[1] == 254;
    }
}
