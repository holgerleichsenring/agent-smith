namespace AgentSmith.Contracts.Models.Configuration;

/// <summary>
/// 2026-12-03-2ab4b: how this installation looks, from codeably.yml's top-level <c>theme:</c> block — a DESIGN.md whose
/// frontmatter carries the dashboard's app-* colours (dark) and/or their -light siblings, the name and subtitle the shell
/// shows, the sidebar style and a logo. An empty <see cref="DesignMd"/> is no theme: the dashboard looks as it ships.
/// </summary>
public sealed class ThemeConfig
{
    public const string Key = "theme";
    public const string DesignMdKey = Key + ".design_md";
    public const string LogoKey = Key + ".logo";
    public const string SidebarKey = Key + ".sidebar";
    public const string LogoMaxKbKey = Key + ".logo_max_kb";

    public const string SidebarNeutral = "neutral";
    public const string SidebarBrand = "brand";

    /// <summary>The estate's image bound (TicketImageAttachment.MaxSizeBytes) in KB — the most logo_max_kb may allow.</summary>
    public const int LogoMaxKbCeiling = (int)(TicketImageAttachment.MaxSizeBytes / 1024); // not a limit: the estate's image bound in KB

    /// <summary>The DESIGN.md text; its frontmatter's colors block holds the tokens, the rest is kept and ignored.</summary>
    public string DesignMd { get; set; } = string.Empty;

    public string? ProductName { get; set; }

    public string? Subtitle { get; set; }

    /// <summary><see cref="SidebarNeutral"/> (the ground's tone) or <see cref="SidebarBrand"/> (the brand colour).</summary>
    public string Sidebar { get; set; } = SidebarNeutral;

    /// <summary>The logo's bytes, base64; its kind is read from the bytes (PNG, JPEG or WebP).</summary>
    public string? Logo { get; set; }

    /// <summary>The largest logo, in KB: every page load, signed in or not, fetches it.</summary>
    public int LogoMaxKb { get; set; } = 64;

    /// <summary>Whether a theme is set at all (a method, so no serializer writes it into the doc).</summary>
    public bool IsActive() => !string.IsNullOrWhiteSpace(DesignMd);
}
