using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Contracts.Models.Configuration;

/// <summary>
/// 2026-11-23-933dg: how a PoC target receives its PoCs' secret variables, from
/// <c>pocs.targets[].secrets:</c>. <see cref="Provider"/> names the provider that writes them on use — Sealed Secrets
/// first, encrypted with the controller's public certificate (<see cref="SealedSecretsCert"/>, a plain field: it is
/// public), which can be fetched from <see cref="SealedSecretsCertUrl"/> into the form.
/// </summary>
public sealed class PocSecretsConfig
{
    public const string Key = "pocs.targets[].secrets";
    public const string SealedSecrets = "sealed_secrets";
    public const string CertKey = Key + ".sealed_secrets_cert";
    public const string ScopeKey = Key + ".scope";

    public string Provider { get; set; } = SealedSecrets;

    /// <summary>The Sealed Secrets controller's public certificate, PEM (kubeseal --fetch-cert).</summary>
    public string? SealedSecretsCert { get; set; }

    /// <summary>Where the dashboard's Fetch reads the certificate from (https, or http to a cluster service:
    /// 2026-11-30-4b84d); nothing reads it at run time.</summary>
    public string? SealedSecretsCertUrl { get; set; }

    /// <summary>2026-12-01-6f93: the Sealed Secrets scope the secret variables are sealed under (<see cref="PocSecretScopes"/>);
    /// strict by default. A template that places {sealed_variables} needs namespace-wide or cluster-wide.</summary>
    public string Scope { get; set; } = PocSecretScopes.Strict;

    /// <summary>What is wrong with these values, one sentence each naming the key, the value and the reason.</summary>
    public IEnumerable<string> Problems(string target)
    {
        if (!string.Equals(Provider, SealedSecrets, StringComparison.Ordinal))
            yield return $"{Key}.provider of target '{target}' is '{Provider}'; it must be '{SealedSecrets}', the one secret "
                + "provider codeably writes so far";
        if (!PocSecretScopes.All.Contains(Scope))
            yield return $"{ScopeKey} of target '{target}' is '{Scope}'; it must be {string.Join(", ", PocSecretScopes.All)}, "
                + "the scopes Sealed Secrets seals under";
        if (!string.IsNullOrWhiteSpace(SealedSecretsCert) && SealingCertificate.Problem(SealedSecretsCert) is { } problem)
            yield return $"{CertKey} of target '{target}' {problem}";
        if (!string.IsNullOrWhiteSpace(SealedSecretsCertUrl) && !PocServiceUrl.Accepts(SealedSecretsCertUrl))
            yield return $"{Key}.sealed_secrets_cert_url of target '{target}' is '{SealedSecretsCertUrl}'; {PocServiceUrl.Rule}, "
                + "because the certificate the PoCs are sealed with is read from it";
    }
}
