using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Domain.Models;

namespace AgentSmith.Application.Services.Pocs.Rollout;

/// <summary>
/// 2026-12-02-d5ff: after a follow without Argo CD, whether the PoC's address answers — GET https://&lt;host&gt;&lt;readiness
/// path or /&gt;, then http://, every pocs.rollout.poll_seconds (also each request's timeout, so one hung request never
/// delays the next reading) until an answer settles it, or pocs.rollout.address_wait_seconds or the follow's budget ends.
/// One progress line per round. 2026-12-02-ceb4: only an answer that confirms the app settles it
/// (<see cref="PocAddressAnswer.Confirms"/>: a 404 does not), and http is tried whenever https did not confirm.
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
            var (confirmed, last) = await RoundAsync(host, readinessPath, timeout, ct);
            if (confirmed is not null) return new PocAddressCheck(confirmed, null, null);
            await lines.ShowAsync(pipeline, $"the address did not confirm the app yet: {last.Url} {last.Said}", ct);
            if (clock.GetUtcNow() >= until) return new PocAddressCheck(null, last, $"{Unconfirmed(last, bound)}; last:{last.Url} {last.Said}");
            await Task.Delay(timeout, clock, ct);
        }
    }

    // 2026-12-02-ceb4: http is tried whenever https did not confirm — an https listener with no route answers 404 while
    // the http listener routes. The round keeps its most telling answer: any status beats none, https's on a tie.
    private async Task<(PocAddressAnswer? Confirmed, PocAddressAnswer Last)> RoundAsync(
        string host, string? path, TimeSpan timeout, CancellationToken ct)
    {
        var secure = await probe.ProbeAsync(Url("https", host, path), timeout, ct);
        if (secure.Confirms) return (secure, secure);
        var plain = await probe.ProbeAsync(Url("http", host, path), timeout, ct);
        if (plain.Confirms) return (plain, plain);
        return (null, secure.Status is null && plain.Status is not null ? plain : secure);
    }

    private static string Unconfirmed(PocAddressAnswer last, string bound) => last.Status switch
    {
        null => $"it gave no answer within {bound}",
        404 => $"the address answers, but nothing is routed there yet (404), at the end of {bound}",
        >= 500 => $"it answered only with a server error within {bound}",
        _ => $"it did not confirm the app within {bound}",
    };

    private static Uri Url(string scheme, string host, string? path) =>
        new($"{scheme}://{host}{(string.IsNullOrWhiteSpace(path) ? "/" : "/" + path.Trim().TrimStart('/'))}");

    private static DateTimeOffset Min(DateTimeOffset a, DateTimeOffset b) => a < b ? a : b;
}
