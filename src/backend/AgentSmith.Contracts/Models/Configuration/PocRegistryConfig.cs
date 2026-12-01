using System.Text.RegularExpressions;
using AgentSmith.Contracts.Providers;

namespace AgentSmith.Contracts.Models.Configuration;

/// <summary>
/// 2026-11-23-933de: the container registry of a PoC target, from <c>pocs.targets[].registry</c>. Images are
/// &lt;login_server&gt;/&lt;repository&gt;/&lt;poc&gt;. Not the top-level <c>registries:</c> list — those are package feeds.
/// 2026-12-01-3515a: codeably holds no registry credential — the build pipeline's push job alone signs in, the cluster
/// pulls by itself — so the block only names where the images live.
/// </summary>
public sealed partial class PocRegistryConfig
{
    public const string Key = "pocs.targets[].registry";

    /// <summary>The registry's host, e.g. 'pocregistry.azurecr.io' or 'registry.example.internal:5000'.</summary>
    public string LoginServer { get; set; } = string.Empty;

    /// <summary>The repository prefix every PoC image lives under.</summary>
    public string Repository { get; set; } = "pocs";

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
    }

    [GeneratedRegex(@"^[a-z0-9]([a-z0-9-]*[a-z0-9])?(\.[a-z0-9]([a-z0-9-]*[a-z0-9])?)+(:[0-9]{1,5})?$")]
    private static partial Regex RegistryHost();

    [GeneratedRegex(@"^[a-z0-9]+((\.|_|__|-+)[a-z0-9]+)*(/[a-z0-9]+((\.|_|__|-+)[a-z0-9]+)*)*$")]
    private static partial Regex RepositoryPath();
}
