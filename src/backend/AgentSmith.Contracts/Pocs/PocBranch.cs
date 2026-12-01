namespace AgentSmith.Contracts.Pocs;

/// <summary>
/// 2026-12-01-ebf3a: the source repo branch a PoC's code lives on, 'poc/&lt;target&gt;/&lt;project&gt;/&lt;poc&gt;' — cut from the
/// default branch at the PoC's first commit, never merged by codeably, deleted with the PoC. Every segment is a DNS label,
/// so it is a valid git ref; a live PoC name is unique per target, and the target keeps two targets on one source repo
/// apart. The folder inside stays &lt;root&gt;/&lt;project&gt;/&lt;poc&gt;/, so branches merge into one overview without conflicts.
/// </summary>
public static class PocBranch
{
    public const string Prefix = "poc/";

    public static string Of(string target, string project, string poc) => $"{Prefix}{target}/{project}/{poc}";
}
