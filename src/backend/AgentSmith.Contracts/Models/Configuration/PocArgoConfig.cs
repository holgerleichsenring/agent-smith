using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Contracts.Models.Configuration;

/// <summary>
/// 2026-11-23-c81ec: the Argo CD a PoC target is followed on, from <c>pocs.targets[].argo</c>. codeably reads it through
/// its API with one AppProject role token (the catalog secret <see cref="TokenSecret"/>) and holds no cluster credential;
/// every PoC run follows its own rollout. 2026-12-01-f674: read-only status — the operator's app-of-apps over the deploy
/// root deploys each PoC's file, and the follow reads the Application poc-&lt;name&gt; the file holds; the ApplicationSet
/// and its keys (namespace, destination_server, repo_url, install_application_set, application_set,
/// generator_requeue_seconds) are retired.
/// </summary>
public sealed class PocArgoConfig
{
    public const string Key = "pocs.targets[].argo";

    /// <summary>The Argo CD server's URL, e.g. 'https://argocd.example.internal'; 2026-12-01-f674: http to any host is
    /// accepted, and the check says when the token would travel unencrypted off the cluster.</summary>
    public string Url { get; set; } = string.Empty;

    /// <summary>The catalog secret holding the AppProject role JWT.</summary>
    public string TokenSecret { get; set; } = string.Empty;

    /// <summary>The AppProject the PoC Applications belong to; empty names none on the reads.</summary>
    public string Project { get; set; } = string.Empty;

    /// <summary>How many days before the token's expiry the probe and the studio warn.</summary>
    public int TokenWarnDays { get; set; } = 14;

    /// <summary>2026-12-02-d5ff: Argo CD is connected once both <see cref="Url"/> and <see cref="TokenSecret"/> are set;
    /// until then no rollout is followed and the PoC's address is checked instead.</summary>
    public bool IsConnected => !string.IsNullOrWhiteSpace(Url) && !string.IsNullOrWhiteSpace(TokenSecret);

    /// <summary>What is wrong with these values, one sentence each naming the key, the value and the reason. Local values
    /// only: whether <see cref="TokenSecret"/> names a catalog secret is a load finding. 2026-12-02-d5ff: an empty
    /// token_secret is no problem — Argo CD is optional, and a block without a token is not connected yet; the url is
    /// checked once the url or the token_secret is set.</summary>
    public IEnumerable<string> Problems(string target)
    {
        string K(string field) => $"{Key}.{field} of target '{target}'";
        var set = !string.IsNullOrWhiteSpace(Url) || !string.IsNullOrWhiteSpace(TokenSecret);
        if (set && !PocServiceUrl.Accepts(Url))
            yield return $"{K("url")} is '{Url}'; {PocServiceUrl.Rule}, because the role token is sent there";
        if (TokenWarnDays < 0)
            yield return $"{K("token_warn_days")} is {TokenWarnDays}; it must be 0 or more, because a role token expires "
                + "silently and every PoC run then fails; two weeks leaves time to mint and store a new one";
    }
}
