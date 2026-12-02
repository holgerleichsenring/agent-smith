namespace AgentSmith.Contracts.Pocs;

/// <summary>
/// 2026-12-01-ebf3a: the source repo branch a PoC's code lives on — cut from the default branch at the PoC's first commit,
/// never merged by codeably, deleted with the PoC. 2026-12-01-9351a: a new PoC's branch is 'poc/&lt;target&gt;/&lt;key&gt;' and its
/// folder '&lt;root&gt;/&lt;key&gt;/'; the key is unique per installation, so no person's name is part of either. Both are minted
/// once and stored on the PoC row; a PoC created before keeps 'poc/&lt;target&gt;/&lt;project&gt;/&lt;key&gt;' and
/// '&lt;root&gt;/&lt;project&gt;/&lt;key&gt;/'. Every segment is a DNS label, so it is a valid git ref, and the target keeps two targets
/// on one source repo apart.
/// </summary>
public static class PocBranch
{
    public const string Prefix = "poc/";

    public static string Of(string target, string key) => $"{Prefix}{target}/{key}";
}
