using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Application.Services.Pocs.GitOps;

/// <summary>
/// 2026-12-01-ebf3c: the example PoC Check template fills a template with — '1-example' in poc-1-example, the target's host
/// pattern (or example.example.internal), port 8080, the target's registry (or registry.example.internal/pocs) at a fixed
/// digest, one replica, one plain variable and one sealed secret named as the target's secret provider names it.
/// 2026-12-02-a44d: <see cref="WithoutVariables"/> is the same PoC with no variable at all.
/// </summary>
public sealed class PocTemplateExample(IEnumerable<IPocSecretProvider> providers)
{
    /// <summary>2026-12-02-ceb4: shaped like a real key, '&lt;id&gt;-&lt;slug&gt;', so a name that breaks on a leading digit
    /// shows in the check.</summary>
    public const string Name = "1-example";
    public const string Checksum = "example-checksum";
    public const string FallbackDomain = "{app}.example.internal";
    public static readonly string Digest = "sha256:" + new string('0', 64);

    public PocRenderInput For(PocTargetConfig target)
    {
        ArgumentNullException.ThrowIfNull(target);
        var registry = target.Registry is { LoginServer.Length: > 0 } set ? set : new PocRegistryConfig { LoginServer = "registry.example.internal" };
        var image = registry.Reference(Name, "0000000").WithDigest(Digest).ToString();
        // 2026-12-01-b518d: the example's address equals its key.
        var host = target.HostOf(Name) ?? FallbackDomain.Replace("{app}", Name, StringComparison.Ordinal);
        var sealedFile = providers.FirstOrDefault(p => p.Name == target.Secrets.Provider)?.FileNameOf(PocSecretNames.Secrets)
            ?? $"{PocSecretNames.Secrets}.sealed.yaml";
        var sealedText = $"apiVersion: bitnami.com/v1alpha1\nkind: SealedSecret\nmetadata:\n  name: {PocSecretNames.Secrets}\n  "
            + $"namespace: {PocNamespace.For(Name)}\nspec:\n  encryptedData:\n    EXAMPLE_SECRET: example-ciphertext\n";
        var seal = new PocSealResult(false, [new PocSecretFile(sealedFile, sealedText)], "example-fingerprint", Checksum)
        {
            HasSecrets = true, NeededFiles = [sealedFile],
        };
        var plain = new PocPlainVariable("EXAMPLE_PLAIN", "example", "check", DateTimeOffset.UnixEpoch);
        return new PocRenderInput(Name, PocNamespace.For(Name), host, 8080, image, new PocDesiredState(1, 1, Digest, null), target, seal, [plain]);
    }

    /// <summary>The example without a plain or a secret variable — nothing sealed, nothing to place.</summary>
    public PocRenderInput WithoutVariables(PocTargetConfig target) =>
        For(target) with { Seal = new PocSealResult(false, [], null, Checksum), Plain = [] };
}
