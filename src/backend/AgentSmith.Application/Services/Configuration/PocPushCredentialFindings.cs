using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Application.Services.Configuration;

/// <summary>
/// 2026-12-01-ebf3b: a PoC target whose source repo is on Azure DevOps hands its registry push credential to the
/// pipeline at Install, so registry.push_user and registry.push_password (a secrets-catalog name) are needed there —
/// blocking while PoCs are on, advisory while off, like the other references. GitHub and GitLab keep the push secret in
/// the host and need neither.
/// </summary>
public static class PocPushCredentialFindings
{
    public static IEnumerable<StartupFinding> Findings(AgentSmithConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        var severity = config.Pocs.Enabled ? StartupFindingSeverity.Blocking : StartupFindingSeverity.Advisory;
        return Problems(config).Select(problem => new StartupFinding(StartupSubsystems.Configuration, severity, problem, Field: "pocs"));
    }

    private static IEnumerable<string> Problems(AgentSmithConfig config)
    {
        foreach (var target in config.Pocs.Targets.Where(t => PocRepoHoster.Of(config, t.SourceRepo) == RepoType.AzureDevOps))
        {
            var key = $"{PocRegistryConfig.Key}.push_{{0}} of target '{target.Name}'";
            var registry = target.Registry;
            if (string.IsNullOrWhiteSpace(registry?.PushUser))
                yield return string.Format(key, "user") + " is empty; name the registry user the Azure DevOps push job signs in as, "
                    + "because Install writes it into the pipeline";
            if (string.IsNullOrWhiteSpace(registry?.PushPassword))
                yield return string.Format(key, "password") + " is empty; name the secrets-catalog entry holding the push "
                    + "password or token, because Install writes it into the pipeline as a secret variable";
            else if (!config.Secrets.Keys.Contains(registry.PushPassword.Trim(), ConfigNames.Comparer))
                yield return string.Format(key, "password") + $" names '{registry.PushPassword}', which is not a secret of the "
                    + "secrets catalog; add the push password or token there";
        }
    }
}
