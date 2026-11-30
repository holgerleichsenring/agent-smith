namespace AgentSmith.Contracts.Models.Configuration;

/// <summary>2026-11-23-c81eb: how a target's PoCs are put behind auth, from <c>pocs.targets[].auth</c> — the annotations the
/// target's ingress controller reads to call its auth proxy before it forwards a request (forward auth in annotation
/// mode; ingress-nginx's auth-url and auth-signin are one example). Set on each PoC's Ingress as they are; empty, the
/// PoCs are reachable without auth (2026-11-30-4b84a).</summary>
public sealed class PocAuthConfig
{
    public Dictionary<string, string> IngressAnnotations { get; set; } = [];
}
