namespace FastSend.App;

/// <summary>
/// Sistema visual da interface FastSend: escuro, técnico e com acento verde-sinal.
/// Tons são usados tanto na janela principal quanto nos diálogos próprios.
/// </summary>
internal static class Design
{
    public static readonly Color Bg = Color.FromArgb(8, 11, 16);          // #080b10
    public static readonly Color BgSoft = Color.FromArgb(13, 18, 26);     // #0d121a
    public static readonly Color Panel = Color.FromArgb(17, 24, 34);      // #111822
    public static readonly Color Panel2 = Color.FromArgb(23, 33, 46);     // #17212e
    public static readonly Color Panel3 = Color.FromArgb(30, 42, 58);     // #1e2a3a
    public static readonly Color Border = Color.FromArgb(42, 53, 71);     // #2a3547
    public static readonly Color Text = Color.FromArgb(232, 238, 246);    // #e8eef6
    public static readonly Color TextStrong = Color.FromArgb(255, 255, 255);
    public static readonly Color Muted = Color.FromArgb(145, 160, 180);   // #91a0b4
    public static readonly Color Faint = Color.FromArgb(95, 110, 130);    // #5f6e82
    public static readonly Color Accent = Color.FromArgb(200, 255, 61);   // #c8ff3d
    public static readonly Color AccentDeep = Color.FromArgb(143, 212, 0);// #8fd400
    public static readonly Color Accent2 = Color.FromArgb(67, 217, 255);  // #43d9ff
    public static readonly Color OnAccent = Color.FromArgb(8, 11, 16);
    public static readonly Color Success = Color.FromArgb(52, 211, 153);
    public static readonly Color Danger = Color.FromArgb(255, 107, 122);
    public static readonly Color Warn = Color.FromArgb(255, 200, 87);

    public const int Radius = 12;
    public const int RadiusSm = 8;

    // Medidas únicas para todos os campos selecionáveis/.editáveis da interface.
    public const int FieldHeight = 44;
    public const float FieldFontSize = 11f;
    public const int ComboRowHeight = 38;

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
