using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Domain.Models;

namespace AgentSmith.Application.Services.Pocs.Rollout;

/// <summary>
/// 2026-12-02-d5ff: after a follow without Argo CD, whether the PoC's address answers — GET https://&lt;host&gt;&lt;readiness
/// path or /&gt;, then http:// when https gets no answer, every pocs.rollout.poll_seconds (also each request's timeout, so
/// one hung request never delays the next reading) until one answers below 500, or pocs.rollout.address_wait_seconds or
/// the follow's budget ends. One progress line per round. It proves that something serves the address, not which revision.
/// </summary>
public sealed class PocAddressWatch(IPocAddressProbe probe, PocRolloutLines lines, TimeProvider clock)
{
    public async Task<PocAddressCheck> WatchAsync(
        PipelineContext pipeline, string host, string? readinessPath, PocRolloutConfig rollout, PocRolloutBudget budget, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(rollout);
        ArgumentNullException.ThrowIfNull(budget);
        var wait = $"{PocRolloutConfig.AddressWaitSecondsKey} ({rollout.AddressWaitSeconds} s)";
        if (rollout.AddressWaitSeconds == 0) return new PocAddressCheck(null, null, $"the address is not checked: {wait} is 0");
        var until = Min(clock.GetUtcNow().AddSeconds(rollout.AddressWaitSeconds), budget.Until);
        var bound = until < budget.Until ? wait : budget.Bound;
        var timeout = TimeSpan.FromSeconds(rollout.PollSeconds);
        while (true)
        {
            var (answered, last) = await RoundAsync(host, readinessPath, timeout, ct);
            if (answered is not null) return new PocAddressCheck(answered, null, null);
            await lines.ShowAsync(pipeline, $"the address gave no answer yet: {last.Url} {last.Said}", ct);
            if (clock.GetUtcNow() >= until) return new PocAddressCheck(null, last, $"it gave no answer within {bound}; last: {last.Url} {last.Said}");
            await Task.Delay(timeout, clock, ct);
        }
    }

    private async Task<(PocAddressAnswer? Answered, PocAddressAnswer Last)> RoundAsync(
        string host, string? path, TimeSpan timeout, CancellationToken ct)
    {
        var secure = await probe.ProbeAsync(Url("https", host, path), timeout, ct);
        if (secure.Answered) return (secure, secure);
        if (secure.Status is not null) return (null, secure); // https answered with a 5xx: http would not tell more
        var plain = await probe.ProbeAsync(Url("http", host, path), timeout, ct);
        return (plain.Answered ? plain : null, plain);
    }

    private static Uri Url(string scheme, string host, string? path) =>
        new($"{scheme}://{host}{(string.IsNullOrWhiteSpace(path) ? "/" : "/" + path.Trim().TrimStart('/'))}");

    private static DateTimeOffset Min(DateTimeOffset a, DateTimeOffset b) => a < b ? a : b;
}
