namespace AgentSmith.Contracts.Pocs;

/// <summary>2026-11-23-933dg: the refusal of a seal without a master key. 2026-12-01-3515a: said of the PoC's secret
/// variables, the only thing sealed.</summary>
public static class PocSealKey
{
    public const string MasterKeyVariable = "AGENTSMITH_SECRET_MASTER_KEY";

    public static string NeedsMasterKey(string target) =>
        $"sealing the secret variables of a PoC on target '{target}' needs a master key: the seal fingerprint is an HMAC "
        + $"under a key derived from it, and without one every run would re-seal and restart the pod; set {MasterKeyVariable}";
}
