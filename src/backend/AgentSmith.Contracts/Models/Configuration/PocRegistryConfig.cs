using System.Text.RegularExpressions;
using AgentSmith.Contracts.Providers;

namespace AgentSmith.Contracts.Models.Configuration;

/// <summary>
/// 2026-11-23-933de: the container registry of a PoC target, from <c>pocs.targets[].registry</c>. Images are
/// &lt;login_server&gt;/&lt;repository&gt;/&lt;poc&gt;. Not the top-level <c>registries:</c> list — those are package feeds.
/// 2026-12-01-3515a: codeably holds no pull credential — the cluster pulls by itself. 2026-12-01-ebf3b: it holds the PUSH
/// credential only to hand it to an Azure DevOps pipeline at Install (secret definition variables the push job maps); on
/// GitHub and GitLab the push secret stays in the host.
/// </summary>
public sealed partial class PocRegistryConfig
{
    public const string Key = "pocs.targets[].registry";

    /// <summary>The registry's host, e.g. 'pocregistry.azurecr.io' or 'registry.example.internal:5000'.</summary>
    public string LoginServer { get; set; } = string.Empty;

    /// <summary>The repository prefix every PoC image lives under.</summary>
    public string Repository { get; set; } = "pocs";

    /// <summary>2026-12-01-ebf3b: the user the Azure DevOps push job signs in as; required there while PoCs are on.</summary>
    public string? PushUser { get; set; }

    /// <summary>2026-12-01-ebf3b: the secrets-catalog entry holding the push password or token; required on Azure DevOps.</summary>
    public string? PushPassword { get; set; }

    /// <summary>The image &lt;login_server&gt;/&lt;repository&gt;/&lt;poc&gt;:&lt;tag&gt;.</summary>
    public ImageReference Reference(string poc, string tag) => new(LoginServer, $"{Repository}/{poc}", tag);

    /// <summary>What is wrong with these values, one sentence each naming the key, the value and the reason.</summary>
    public IEnumerable<string> Problems()
    {
        if (!RegistryHost().IsMatch(LoginServer))
            yield return $"{Key}.login_server is '{LoginServer}'; it must be a registry host (lower-case DNS labels with at "
                + "least one dot, optionally ':<port>'), because every PoC image is named <login_server>/<repository>/<poc>";
        if (!RepositoryPath().IsMatch(Repository))
            yield return $"{Key}.repository is '{Repository}'; it must be a registry path (lower-case letters and digits, "
                + "separated by '.', '_', '-' or '/'), because every PoC image is <repository>/<poc>";
        if (PushUser is { Length: > 0 } user && user.Any(char.IsWhiteSpace))
            yield return $"{Key}.push_user is '{user}'; it must hold no whitespace, because the push job signs in with it";
    }

    [GeneratedRegex(@"^[a-z0-9]([a-z0-9-]*[a-z0-9])?(\.[a-z0-9]([a-z0-9-]*[a-z0-9])?)+(:[0-9]{1,5})?$")]
    private static partial Regex RegistryHost();

    [GeneratedRegex(@"^[a-z0-9]+((\.|_|__|-+)[a-z0-9]+)*(/[a-z0-9]+((\.|_|__|-+)[a-z0-9]+)*)*$")]
    private static partial Regex RepositoryPath();
}
