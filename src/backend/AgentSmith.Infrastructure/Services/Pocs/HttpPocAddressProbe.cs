using AgentSmith.Contracts.Pocs;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Infrastructure.Services.Pocs;

/// <summary>
/// 2026-12-02-d5ff: GETs a PoC's address on its own HTTP client (<see cref="ClientName"/>: no redirects, dialled through
/// <see cref="PocAddressDial"/>, which refuses loopback and link-local addresses) and returns the status, or none with
/// the reason. Only the status and a redirect's Location (2026-12-02-ceb4) are read — never the body.
/// </summary>
public sealed class HttpPocAddressProbe(IHttpClientFactory clients, ILogger<HttpPocAddressProbe> logger) : IPocAddressProbe
{
    public const string ClientName = "poc-address";

    public async Task<PocAddressAnswer> ProbeAsync(Uri url, TimeSpan timeout, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(url);
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(timeout);
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            using var response = await clients.CreateClient(ClientName)
                .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, limit.Token);
            return new PocAddressAnswer(url, (int)response.StatusCode, Location: Target(url, response.Headers.Location));
        }
        catch (HttpRequestException ex)
        {
            logger.LogDebug(ex, "The PoC address {Url} gave no answer", url);
            return new PocAddressAnswer(url, null, ex.HttpRequestError == HttpRequestError.Unknown ? ex.Message : $"{ex.HttpRequestError}");
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return new PocAddressAnswer(url, null, $"no answer within {timeout.TotalSeconds:0} s");
        }
    }

    // 2026-12-02-ceb4: a relative Location resolves against the probed url.
    private static Uri? Target(Uri url, Uri? location) =>
        location is null ? null : location.IsAbsoluteUri ? location : new Uri(url, location);
}
