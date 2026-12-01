using AgentSmith.Application.Services.Pocs.Commit;

namespace AgentSmith.Application.Services.Pocs.Transfer;

/// <summary>
/// 2026-12-01-bfd2a: where a transferred PoC lands in a project's repo — folder 'poc/&lt;key&gt;' on branch
/// 'poc-transfer/&lt;key&gt;', named by the PoC's fixed technical key so a second transfer lands on the same branch. A key
/// minted since 2026-12-01-b518d starts with the PoC's id; an older key does not and is unique only among live PoCs of
/// one target, so it is prefixed with the id here — two PoCs never share a branch.
/// </summary>
public static class PocTransferSpot
{
    public const string FolderRoot = "poc";
    public const string BranchPrefix = "poc-transfer/";

    public static PocSourceSpot Of(long pocId, string pocKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pocKey);
        var id = pocId.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var key = pocKey.StartsWith(id + "-", StringComparison.Ordinal) ? pocKey : $"{id}-{pocKey}";
        return new PocSourceSpot($"{FolderRoot}/{key}", BranchPrefix + key, PipelinePath: null);
    }
}
