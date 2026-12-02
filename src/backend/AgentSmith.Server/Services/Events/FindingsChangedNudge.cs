using System.Threading.Channels;
using AgentSmith.Contracts.Services;
using AgentSmith.Server.Hubs;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Hosting;

namespace AgentSmith.Server.Services.Events;

/// <summary>
/// 2026-12-02-b4ac: tells every overview reader that this server's findings changed, so the degraded banner
/// reads them again at once instead of on its next timed read. Data-free like FiledWorkChanged: the read
/// decides what the caller may see.
/// <para>
/// Changes that arrive while a send is in flight collapse into the one slot, so a burst costs one more send
/// and no time window. The store is per server and there is no backplane, so this reaches this server's
/// clients; the dashboard's timed read covers the rest.
/// </para>
/// </summary>
internal sealed class FindingsChangedNudge(
    IStartupFindings findings, IHubContext<JobsHub> hub, OverviewAudience audience, ILogger<FindingsChangedNudge> logger)
    : BackgroundService
{
    public const string Message = "FindingsChanged";

    private readonly Channel<bool> _pending = Channel.CreateBounded<bool>(
        new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });

    // Subscribed here rather than in ExecuteAsync, which .NET 10 runs on a background task after StartAsync
    // returns: a change in that gap (the probe's first pass) would go unheard. Subscribing does no work.
    public override Task StartAsync(CancellationToken cancellationToken)
    {
        findings.Changed += Signal;
        return base.StartAsync(cancellationToken);
    }

    public override Task StopAsync(CancellationToken cancellationToken)
    {
        findings.Changed -= Signal;
        return base.StopAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await foreach (var _ in _pending.Reader.ReadAllAsync(stoppingToken)) await SendAsync(stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            logger.LogDebug("The findings nudge stopped with the server");
        }
    }

    private void Signal() => _pending.Writer.TryWrite(true);

    private async Task SendAsync(CancellationToken cancellationToken)
    {
        try
        {
            await hub.Clients.Groups(audience.Everyone()).SendAsync(Message, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "The dashboard could not be told that the findings changed");
        }
    }
}
