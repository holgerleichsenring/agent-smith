using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;

namespace AgentSmith.Application.Services.Pocs.Pipeline;

/// <summary>
/// 2026-12-01-ebf3b: the registry push credential an Azure DevOps pipeline is given at Install — registry.push_user and
/// the value of the secrets-catalog entry registry.push_password, as the two variables the push job maps. The value is
/// a catalog secret, so every run output masks it.
/// </summary>
public sealed class PocPushCredential(ISecretValues secrets)
{
    public (IReadOnlyDictionary<string, string>? Variables, string? Problem) Resolve(PocTargetConfig target)
    {
        ArgumentNullException.ThrowIfNull(target);
        var key = $"{PocRegistryConfig.Key}.push_{{0}} of target '{target.Name}'";
        if (target.Registry?.PushUser?.Trim() is not { Length: > 0 } user)
            return (null, string.Format(key, "user") + " is empty; name the registry user the push job signs in as");
        if (target.Registry.PushPassword?.Trim() is not { Length: > 0 } name)
            return (null, string.Format(key, "password") + " is empty; name the secrets-catalog entry holding the push password");
        if (secrets.Resolve(name) is not { Length: > 0 } password)
            return (null, string.Format(key, "password") + $" names '{name}', which holds no value in the secrets catalog"
                + (secrets.Unreadable(name) is { } why ? $" ({why})" : string.Empty));
        return (new Dictionary<string, string>
        {
            [PocBuildDefaults.PushUserVariable] = user, [PocBuildDefaults.PushPasswordVariable] = password,
        }, null);
    }
}
