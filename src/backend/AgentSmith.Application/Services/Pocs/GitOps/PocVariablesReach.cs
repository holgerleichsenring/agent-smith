using System.Text.RegularExpressions;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Application.Services.Pocs.GitOps;

/// <summary>
/// 2026-12-01-6f93: Check template's 'variables' item — both halves must reach the container, each on its own way: the
/// plain ones by a placed {variables}, by the Deployment 'app' codeably wires, or by a template reference to poc-config;
/// the secret ones by a placed {sealed_variables}, by the Deployment 'app', or by an optional poc-secrets (a PoC without
/// secret variables has none, and a required one never starts).
/// </summary>
public sealed partial class PocVariablesReach
{
    public const string Key = "variables";

    public PocTemplateCheckItem Check(PocTemplate template, PocPlacements placements, bool deployment)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(placements);
        var text = string.Join("\n", template.Files.Select(f => f.Text));
        var plain = placements.Variables ? PocPlaceholders.Variables : deployment ? "the Deployment 'app'"
            : text.Contains(PocSecretNames.Config, StringComparison.Ordinal) ? PocSecretNames.Config : null;
        var secret = placements.HasSealed ? PocPlaceholders.SealedVariables : deployment ? "the Deployment 'app'"
            : OptionalSecrets().IsMatch(text) ? $"an optional {PocSecretNames.Secrets}" : null;
        if (plain is not null && secret is not null)
            return new(Key, true, $"the variables reach the container: plain ones by {plain}, secret ones by {secret}");
        return new(Key, false, string.Join("; ", Breaks(plain, secret)));
    }

    private static IEnumerable<string> Breaks(string? plain, string? secret)
    {
        if (plain is null)
            yield return $"no {PocPlaceholders.Variables} and no reference to {PocSecretNames.Config}: plain variables never reach the container";
        if (secret is null)
            yield return $"no {PocPlaceholders.SealedVariables} and no optional {PocSecretNames.Secrets}: secret variables are missing, "
                + "or a PoC without secrets never starts";
    }

    [GeneratedRegex(@"poc-secrets[""']?\s*\n(\s*[^\n]*\n){0,2}?\s*optional:\s*[""']?true", RegexOptions.IgnoreCase)]
    private static partial Regex OptionalSecrets();
}
