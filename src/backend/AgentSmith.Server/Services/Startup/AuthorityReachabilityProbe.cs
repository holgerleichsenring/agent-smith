using System.Diagnostics;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using AgentSmith.Server.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Server.Services.Startup;

/// <summary>
/// p0503e: asks the configured authority for its discovery document, and publishes the answer as a
/// finding the server holds about ITSELF. Not an <c>IStartupProbe</c> (those run once, before the
/// listener binds): it recurs, and clears its own finding when the authority comes back.
/// </summary>
internal sealed class AuthorityReachabilityProbe(
    [FromKeyedServices(AuthorityReachabilityProbe.ComposedAuthorityKey)] TokenAuthorityConfig auth,
    IStartupFindings findings,
    IHttpClientFactory clients,
    ILogger<AuthorityReachabilityProbe> logger) : IAuthorityReachability
{
    /// <summary>
    /// 2026-09-23-e7f0: the block the composition root COMPOSED, not the lazily read registration, so
    /// the probe measures the authority the handler validates against. Declared beside its reader.
    /// </summary>
    public const string ComposedAuthorityKey = "authority-reachability-probe.composed-authority";

    private const string DiscoveryPath = "/.well-known/openid-configuration";

    // Bounded like the boot probes: a blackholing authority costs one pass, not the OS connect timeout.
    private static readonly TimeSpan Budget = TimeSpan.FromSeconds(10);

    private volatile bool _unreachable;

    // 2026-12-02-b4ac: when the authority last answered the token handler (monotonic clock); the lock
    // orders that answer against a failing pass, so neither undoes the other.
    private readonly Lock _state = new();
    private long _answeredAt = long.MinValue;

    public bool IsUnreachable => _unreachable;

    public async Task ProbeAsync(CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();
        try
        {
            var status = await AskAsync(cancellationToken);
            if (status is null) Reachable();
            else Unreachable($"its discovery document answered {status}", started);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            logger.LogDebug("The token authority probe was cancelled while the server stops");
        }
        catch (OperationCanceledException)
        {
            Unreachable($"it did not answer within {Budget.TotalSeconds:0} seconds", started);
        }
        catch (HttpRequestException ex)
        {
            Unreachable(ex.Message, started);
        }
    }

    public void Answered()
    {
        lock (_state) _answeredAt = Stopwatch.GetTimestamp();
        Reachable();
    }

    // Null when the discovery document came back; otherwise the status it came back with.
    private async Task<int?> AskAsync(CancellationToken cancellationToken)
    {
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        budget.CancelAfter(Budget);
        using var response = await clients
            .CreateClient(nameof(AuthorityReachabilityProbe))
            .GetAsync(DiscoveryUrl, budget.Token);
        return response.IsSuccessStatusCode ? null : (int)response.StatusCode;
    }

    private string DiscoveryUrl => auth.Authority!.TrimEnd('/') + DiscoveryPath;

    private void Reachable()
    {
        lock (_state)
        {
            if (!_unreachable) return;
            _unreachable = false;
            findings.Clear(StartupSubsystems.Auth);
        }
        logger.LogInformation("The token authority at {Authority} answers again", auth.Authority);
    }

    // 2026-12-02-b4ac: a pass that began before the authority last answered failed on an older picture.
    private void Unreachable(string reason, long passStarted)
    {
        lock (_state)
        {
            if (_answeredAt > passStarted) return;
            _unreachable = true;
            findings.Record(Finding(reason));
        }
        logger.LogError(
            "The token authority at {Authority} cannot be reached: {Reason}", auth.Authority, reason);
    }

    // No project: StartupFindingsQueries matches a blocking finding to a trigger BY PROJECT NAME, and an
    // unreachable authority is no one project's fault. Severity follows enforcement: who is refused over it.
    private StartupFinding Finding(string reason) =>
        new(
            StartupSubsystems.Auth,
            auth.Enforce ? StartupFindingSeverity.Blocking : StartupFindingSeverity.Advisory,
            $"This server cannot reach the token authority at {auth.Authority}: {reason}. Until it "
            + "answers again, a token this server holds no cached signing keys for cannot be "
            + "validated"
            + (auth.Enforce
                ? " and its caller is refused."
                : ", though enforcement is off and no route is refused."),
            Field: "authority");
}
