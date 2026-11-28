namespace FastSend.App;

/// <summary>
/// Design system adaptado do Nexus Optimizer (projeto local do mesmo autor).
/// Mantém a mesma linguagem visual: dark, indigo/ciano, cantos arredondados,
/// chips de status, sidebar e cards com borda sutil.
/// </summary>
internal static class Design
{
    public static readonly Color Bg = Color.FromArgb(11, 16, 24);       // #0b1018
    public static readonly Color BgSoft = Color.FromArgb(16, 23, 37);   // #101725
    public static readonly Color Panel = Color.FromArgb(21, 29, 43);    // #151d2b
    public static readonly Color Panel2 = Color.FromArgb(26, 36, 52);   // #1a2434
    public static readonly Color Panel3 = Color.FromArgb(32, 44, 62);   // #202c3e
    public static readonly Color Border = Color.FromArgb(39, 51, 73);   // #273349
    public static readonly Color Text = Color.FromArgb(231, 237, 247);  // #e7edf7
    public static readonly Color TextStrong = Color.FromArgb(248, 250, 252);
    public static readonly Color Muted = Color.FromArgb(147, 163, 184); // #93a3b8
    public static readonly Color Faint = Color.FromArgb(100, 116, 139); // #64748b
    public static readonly Color Accent = Color.FromArgb(99, 102, 241); // #6366f1
    public static readonly Color AccentDeep = Color.FromArgb(79, 70, 229);
    public static readonly Color Accent2 = Color.FromArgb(34, 211, 238); // #22d3ee
    public static readonly Color Success = Color.FromArgb(52, 211, 153);
    public static readonly Color Danger = Color.FromArgb(251, 113, 133);
    public static readonly Color Warn = Color.FromArgb(251, 191, 36);

    public const int Radius = 14;
    public const int RadiusSm = 9;

    public static Font Ui(float size, FontStyle style = FontStyle.Regular) =>
        new("Segoe UI", size, style);

    public static Font Mono(float size, FontStyle style = FontStyle.Regular) =>
        new("Cascadia Mono", size, style);

    public static Color ColorFromHex(string? hex)
    {
        if (string.IsNullOrWhiteSpace(hex)) return Accent;
        try { return ColorTranslator.FromHtml(hex.StartsWith('#') ? hex : "#" + hex); }
        catch { return Accent; }
    }
}
