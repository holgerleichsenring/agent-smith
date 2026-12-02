using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Tests.Pocs.Rollout;

/// <summary>2026-12-02-d5ff: answers a PoC address probe from a function of the url (null = no answer); records each url.</summary>
internal sealed class FakeAddressProbe : IPocAddressProbe
{
    public Func<Uri, int?> Status { get; set; } = _ => null;

    /// <summary>2026-12-02-ceb4: a redirect's Location per url (null = none).</summary>
    public Func<Uri, Uri?> Location { get; set; } = _ => null;

    public List<Uri> Probed { get; } = [];

    public Task<PocAddressAnswer> ProbeAsync(Uri url, TimeSpan timeout, CancellationToken ct)
    {
        Probed.Add(url);
        var status = Status(url);
        return Task.FromResult(new PocAddressAnswer(url, status, status is null ? "ConnectionError" : null, Location(url)));
    }
}
