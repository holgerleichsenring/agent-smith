using System.Runtime.CompilerServices;
using AgentSmith.Contracts.Exceptions;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Providers;
using AgentSmith.Contracts.Services;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Infrastructure.Services.Providers.DraftChecks;

/// <summary>
/// 2026-11-23-c81ec: the Test action of a PoC target's Argo CD section. The draft's own problems refuse it before any
/// request; token_secret is read from the secrets catalog ONLY (never environment first, as a run reads it), so a draft
/// can never send a server environment variable to a URL it names. Then the token's expiry and the probe.
/// 2026-12-01-f674: the ApplicationSet step is retired; a URL that is plain http to a host outside the cluster adds a
/// passing transport step saying the role token travels unencrypted — the operator's trade-off, said, never refused.
/// </summary>
public sealed class PocArgoDraftCheck(
    ISecretValues secrets, IArgoCdClientFactory argos, DraftCheckCollector collector, TimeProvider clock, ILogger<PocArgoDraftCheck> logger)
    : IPocArgoDraftCheck
{
    public Task<DraftCheckReport> RunAsync(PocArgoCheckRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var problems = request.Argo.Problems(request.Target).ToList();
        if (problems.Count > 0)
            return Task.FromResult(new DraftCheckReport([DraftCheckStep.Fail(DraftCheckStep.Values, string.Join("; ", problems))]));
        if (!request.Argo.IsConnected) // 2026-12-02-d5ff
            return Task.FromResult(new DraftCheckReport([DraftCheckStep.Fail(DraftCheckStep.Values, $"{PocArgoConfig.Key}.url and "
                + ".token_secret are not both set, so there is nothing to test; without them PoCs still deploy, and each run checks "
                + "the PoC's address instead of following its rollout")]));
        var (step, token) = Secret(request.Argo.TokenSecret);
        return token is null
            ? Task.FromResult(new DraftCheckReport([step]))
            : collector.CollectAsync(step, ct => StepsAsync(request, token, ct), cancellationToken);
    }

    private (DraftCheckStep Step, string? Token) Secret(string name)
    {
        if (secrets.Resolve(name) is { } token)
            return (DraftCheckStep.Pass(DraftCheckStep.Secret, $"Secret '{name}' has a value."), token);
        var detail = secrets.Unreadable(name) is { } reason
            ? $"The stored value of secret '{name}' cannot be read: {reason}"
            : $"{PocArgoConfig.Key}.token_secret names '{name}', which is not a secret of the secrets catalog with a value.";
        return (DraftCheckStep.Fail(DraftCheckStep.Secret, detail), null);
    }

    private async IAsyncEnumerable<DraftCheckStep> StepsAsync(
        PocArgoCheckRequest request, string token, [EnumeratorCancellation] CancellationToken ct)
    {
        yield return TokenStep(request.Argo, token);
        var client = argos.Create(request.Argo, token);
        var (probe, refusal) = await ProbeAsync(client, ct);
        yield return probe is null ? DraftCheckStep.Fail(DraftCheckStep.Host, refusal!)
            : probe.Reached ? DraftCheckStep.Pass(DraftCheckStep.Scope, probe.Sentence) : DraftCheckStep.Fail(DraftCheckStep.Scope, probe.Sentence);
        if (PocServiceUrl.IsUnencryptedOffCluster(request.Argo.Url))
            yield return DraftCheckStep.Pass(DraftCheckStep.Transport, $"{request.Argo.Url} is plain http to a host outside the "
                + "cluster: the role token travels unencrypted to it, so anyone on that network path can read and reuse it. "
                + "Use https, or http to a cluster service (<name>.<namespace>.svc), to keep it encrypted or on the cluster.");
    }

    private DraftCheckStep TokenStep(PocArgoConfig argo, string token)
    {
        var (expiry, refusal) = ArgoTokenExpiry.Read(token);
        if (expiry is null) return DraftCheckStep.Fail(DraftCheckStep.Token, refusal!);
        var now = clock.GetUtcNow();
        var said = expiry.Sentence(now, argo.TokenWarnDays);
        return expiry.ExpiresAt is { } at && at <= now ? DraftCheckStep.Fail(DraftCheckStep.Token, said) : DraftCheckStep.Pass(DraftCheckStep.Token, said);
    }

    private async Task<(ArgoProbe? Probe, string? Refusal)> ProbeAsync(IArgoCdClient client, CancellationToken ct)
    {
        try
        {
            return (await client.ProbeAsync(ct), null);
        }
        catch (ArgoCdException ex)
        {
            logger.LogInformation(ex, "The Argo CD draft probe was refused");
            return (null, ex.Message);
        }
    }
}
