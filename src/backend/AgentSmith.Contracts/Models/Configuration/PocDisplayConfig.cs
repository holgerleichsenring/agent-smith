namespace AgentSmith.Contracts.Models.Configuration;

/// <summary>
/// 2026-12-01-b518c: how a PoC is shown, from <c>pocs.display</c> — the largest picture its owner may give it. Absent values
/// read their defaults; the load and the settings store refuse what <see cref="Problems"/> names, never clamping it.
/// </summary>
public sealed class PocDisplayConfig
{
    public const string Key = "pocs.display";
    public const string ImageMaxKbKey = Key + ".image_max_kb";

    /// <summary>The estate's image bound (TicketImageAttachment.MaxSizeBytes) in KB — the body reader never reads past it.</summary>
    public const int ImageMaxKbCeiling = (int)(TicketImageAttachment.MaxSizeBytes / 1024); // not a limit: the estate's image bound in KB

    /// <summary>The largest picture of a PoC, in KB: every card of the PoCs list reads it and the database holds it.</summary>
    public int ImageMaxKb { get; set; } = 512;

    public IReadOnlyList<string> Problems()
    {
        var problems = new List<string>();
        if (ImageMaxKb is < 1 or > ImageMaxKbCeiling)
            problems.Add($"{ImageMaxKbKey} is {ImageMaxKb}; it must be between 1 and {ImageMaxKbCeiling}, because a PoC's picture is "
                + "read by every card of the PoCs list and held in the database, and the image bound of this installation is 5 MB");
        return problems;
    }
}
