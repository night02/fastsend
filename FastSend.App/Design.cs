namespace FastSend.App;

/// <summary>
/// Sistema visual FastSend v0.4.x: dark premium, azul elétrico/roxo, legível e leve.
/// Tokens antigos são mantidos por compatibilidade com controles existentes.
/// </summary>
internal static class Design
{
    // Paleta principal solicitada
    public static readonly Color Background = Color.FromArgb(8, 13, 25);    // #080D19
    public static readonly Color Sidebar = Color.FromArgb(13, 21, 39);       // #0D1527
    public static readonly Color Card = Color.FromArgb(17, 29, 51);          // #111D33
    public static readonly Color Primary = Color.FromArgb(22, 133, 255);     // #1685FF
    public static readonly Color Secondary = Color.FromArgb(113, 59, 255);   // #713BFF
    public static readonly Color Success = Color.FromArgb(32, 217, 149);     // #20D995
    public static readonly Color TextColor = Color.FromArgb(245, 247, 255);  // #F5F7FF
    public static readonly Color MutedText = Color.FromArgb(137, 152, 181);  // #8998B5

    // Compatibilidade / derivados
    public static readonly Color Bg = Background;
    public static readonly Color BgSoft = Sidebar;
    public static readonly Color Panel = Card;
    public static readonly Color Panel2 = Color.FromArgb(22, 36, 62);        // card elevado
    public static readonly Color Panel3 = Color.FromArgb(28, 45, 76);        // hover/seleção
    public static readonly Color Border = Color.FromArgb(46, 66, 98);        // borda discreta
    public static readonly Color BorderSoft = Color.FromArgb(34, 52, 80);
    public static readonly Color Text = TextColor;
    public static readonly Color TextStrong = Color.White;
    public static readonly Color Muted = MutedText;
    public static readonly Color Faint = Color.FromArgb(104, 120, 148);
    public static readonly Color Accent = Primary;
    public static readonly Color AccentDeep = Color.FromArgb(14, 102, 214);
    public static readonly Color Accent2 = Secondary;
    public static readonly Color OnAccent = Color.White;
    public static readonly Color Danger = Color.FromArgb(255, 92, 108);
    public static readonly Color Warn = Color.FromArgb(255, 184, 77);

    public const int Radius = 14;
    public const int RadiusSm = 10;

    // Medidas únicas para todos os campos selecionáveis/.editáveis da interface.
    public const int FieldHeight = 44;
    public const float FieldFontSize = 11f;
    public const int ComboRowHeight = 38;

    public static Font Ui(float size, FontStyle style = FontStyle.Regular) =>
        new("Segoe UI Variable Text", size, style, GraphicsUnit.Point);

    public static Font Mono(float size, FontStyle style = FontStyle.Regular) =>
        new("Cascadia Mono", size, style, GraphicsUnit.Point);

    public static Color ColorFromHex(string? hex)
    {
        if (string.IsNullOrWhiteSpace(hex)) return Accent;
        try { return ColorTranslator.FromHtml(hex.StartsWith('#') ? hex : "#" + hex); }
        catch { return Accent; }
    }
}
