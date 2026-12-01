namespace AgentSmith.Application.Services.Pocs.GitOps;

/// <summary>2026-12-01-6f93: how the filled template takes the PoC's variables — whether it placed {variables} (then no
/// ConfigMap poc-config is written and container 'app' gets no ref to it) and where it placed {sealed_variables} (then
/// no SealedSecret poc-secrets is written and container 'app' gets no ref to it). Each is decided on its own.</summary>
public sealed record PocPlacements(bool Variables, IReadOnlyList<PocSealedPlacement> Sealed)
{
    public static PocPlacements None { get; } = new(false, []);

    public bool HasSealed => Sealed.Count > 0;
}
