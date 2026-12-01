namespace AgentSmith.Contracts.Models.ConfigStudio;

/// <summary>2026-12-01-ebf3c: what Check template answers — each file of the template filled for an example PoC, and a
/// checklist whose every item says what breaks when it does not hold. It never refuses: a template that cannot be read
/// or filled answers no files and one item saying why.</summary>
public sealed record PocTemplateCheckReport(IReadOnlyList<PocTemplateCheckFile> Files, IReadOnlyList<PocTemplateCheckItem> Items)
{
    public bool Ok => Items.All(i => i.Ok);
}

/// <summary>2026-12-01-ebf3c: one filled template file.</summary>
public sealed record PocTemplateCheckFile(string Name, string Text);

/// <summary>2026-12-01-ebf3c: one checklist item — ✓ with what holds, or ⚠ with what breaks.</summary>
public sealed record PocTemplateCheckItem(string Key, bool Ok, string Sentence);
