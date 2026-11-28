using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace FastSend.App;

internal static class UiShapes
{
    public static GraphicsPath RoundedRect(Rectangle bounds, int radius)
    {
        var r = Math.Max(0, Math.Min(radius, Math.Min(bounds.Width, bounds.Height) / 2));
        var path = new GraphicsPath();
        path.AddArc(bounds.X, bounds.Y, r * 2, r * 2, 180, 90);
        path.AddArc(bounds.Right - r * 2, bounds.Y, r * 2, r * 2, 270, 90);
        path.AddArc(bounds.Right - r * 2, bounds.Bottom - r * 2, r * 2, r * 2, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - r * 2, r * 2, r * 2, 90, 90);
        path.CloseFigure();
        return path;
    }
}

internal sealed class DesignPanel : Panel
{
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Radius { get; set; } = Design.Radius;

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Border { get; set; } = true;

    public DesignPanel()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Design.Panel;
    }

    protected override void OnPaintBackground(PaintEventArgs e) { }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width <= 0 || Height <= 0) return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using var path = UiShapes.RoundedRect(rect, Radius);
        using var brush = new SolidBrush(BackColor);
        e.Graphics.FillPath(brush, path);

        if (Border)
        {
            using var pen = new Pen(Design.Border);
            e.Graphics.DrawPath(pen, path);
        }

        using var shine = new Pen(Color.FromArgb(18, 255, 255, 255));
        var top = new Rectangle(rect.X + 1, rect.Y + 1, rect.Width - 2, rect.Height - 2);
        using var topPath = UiShapes.RoundedRect(top, Math.Max(1, Radius - 1));
        e.Graphics.DrawPath(shine, topPath);
    }
}

internal sealed class ContentHost : Panel
{
    public ContentHost()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Design.Bg;
    }

    protected override void OnPaintBackground(PaintEventArgs e) { }

    protected override void OnPaint(PaintEventArgs e)
    {
        using var baseBrush = new SolidBrush(Design.Bg);
        e.Graphics.FillRectangle(baseBrush, ClientRectangle);

        // Dois brilhos radiais suaves, como no .app do Nexus.
        DrawGlow(e.Graphics, new Rectangle(Width - 380, -180, 620, 620), Color.FromArgb(22, 99, 102, 241));
        DrawGlow(e.Graphics, new Rectangle(-220, Height - 280, 560, 560), Color.FromArgb(14, 34, 211, 238));
    }

    private static void DrawGlow(Graphics g, Rectangle rect, Color color)
    {
        using var path = new GraphicsPath();
        path.AddEllipse(rect);
        using var brush = new PathGradientBrush(path)
        {
            CenterColor = color,
            SurroundColors = new[] { Color.Transparent },
        };
        g.FillPath(brush, path);
    }
}

internal sealed class SidebarHost : Panel
{
    public SidebarHost()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Design.BgSoft;
    }

    protected override void OnPaintBackground(PaintEventArgs e) { }

    protected override void OnPaint(PaintEventArgs e)
    {
        using var brush = new LinearGradientBrush(
            ClientRectangle,
            Design.BgSoft,
            Design.Bg,
            LinearGradientMode.Vertical);
        e.Graphics.FillRectangle(brush, ClientRectangle);
        using var pen = new Pen(Design.Border);
        e.Graphics.DrawLine(pen, Width - 1, 0, Width - 1, Height - 1);
    }
}

internal sealed class BrandMark : Control
{
    public BrandMark()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer, true);
        Size = new Size(38, 38);
    }

    protected override void OnPaintBackground(PaintEventArgs e) { }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using var path = UiShapes.RoundedRect(rect, 11);
        using var brush = new LinearGradientBrush(
            rect, Design.Accent, Design.Accent2, LinearGradientMode.ForwardDiagonal);
        e.Graphics.FillPath(brush, path);

        using var font = Design.Ui(18, FontStyle.Bold);
        TextRenderer.DrawText(e.Graphics, "F", font, rect, Color.White,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }
}

internal sealed class NavButton : Button
{
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Active { get; set; }

    public NavButton()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer, true);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        BackColor = Color.Transparent;
        ForeColor = Design.Muted;
        Font = Design.Ui(11, FontStyle.Bold);
        TextAlign = ContentAlignment.MiddleLeft;
        Padding = new Padding(16, 0, 8, 0);
        Cursor = Cursors.Hand;
    }

    protected override void OnPaintBackground(PaintEventArgs e) { }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);

        if (Active)
        {
            using var path = UiShapes.RoundedRect(rect, 10);
            using var brush = new LinearGradientBrush(
                rect, Color.FromArgb(24, 99, 102, 241), Color.FromArgb(8, 34, 211, 238),
                LinearGradientMode.Horizontal);
            e.Graphics.FillPath(brush, path);
            using var border = new Pen(Color.FromArgb(70, 99, 102, 241));
            e.Graphics.DrawPath(border, path);
            using var bar = new SolidBrush(Design.Accent);
            e.Graphics.FillRectangle(bar, 0, 6, 3, Height - 12);
        }
        else if (ClientRectangle.Contains(PointToClient(MousePosition)) && Enabled)
        {
            using var path = UiShapes.RoundedRect(rect, 10);
            using var brush = new SolidBrush(Design.Panel);
            e.Graphics.FillPath(brush, path);
        }

        var fore = Active ? Design.TextStrong : (Enabled ? Design.Muted : Design.Faint);
        TextRenderer.DrawText(e.Graphics, Text, Font, rect, fore,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding);
    }
}

internal sealed class StatusChip : Control
{
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color DotColor { get; set; } = Design.Accent2;

    public StatusChip()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer, true);
        Font = Design.Ui(9.5f, FontStyle.Bold);
        ForeColor = Design.Muted;
        BackColor = Design.Panel;
        Size = new Size(150, 28);
    }

    protected override void OnPaintBackground(PaintEventArgs e) { }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using var path = UiShapes.RoundedRect(rect, 8);
        using var brush = new SolidBrush(BackColor);
        e.Graphics.FillPath(brush, path);
        using var pen = new Pen(Design.Border);
        e.Graphics.DrawPath(pen, path);

        using var dot = new SolidBrush(DotColor);
        e.Graphics.FillEllipse(dot, 10, Height / 2 - 4, 8, 8);

        TextRenderer.DrawText(e.Graphics, Text, Font,
            new Rectangle(25, 0, Width - 30, Height), ForeColor,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding);
    }
}

internal sealed class GradientPanel : Panel
{
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color Color1 { get; set; } = Design.Accent;

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color Color2 { get; set; } = Design.Accent2;

    public GradientPanel()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    protected override void OnPaintBackground(PaintEventArgs e) { }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width <= 0 || Height <= 0) return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var brush = new LinearGradientBrush(ClientRectangle, Color1, Color2, LinearGradientMode.Horizontal);
        using var path = UiShapes.RoundedRect(ClientRectangle, Math.Min(9, Height / 2));
        e.Graphics.FillPath(brush, path);
    }
}

internal sealed class MeterHost : Panel
{
    public MeterHost()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Design.Panel3;
    }

    protected override void OnPaintBackground(PaintEventArgs e) { }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = UiShapes.RoundedRect(new Rectangle(0, 0, Width - 1, Height - 1), 7);
        using var brush = new SolidBrush(BackColor);
        e.Graphics.FillPath(brush, path);
    }
}

internal sealed class RoundedButton : Button
{
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Radius { get; set; } = Design.RadiusSm;

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Primary { get; set; }

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color? FillColor { get; set; }

    public RoundedButton()
    {
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer, true);
        Font = Design.Ui(10.5f, FontStyle.Bold);
        Cursor = Cursors.Hand;
    }

    protected override void OnPaintBackground(PaintEventArgs e) { }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using var path = UiShapes.RoundedRect(rect, Radius);

        if (!Enabled)
        {
            using var disabled = new SolidBrush(Color.FromArgb(38, 46, 60));
            e.Graphics.FillPath(disabled, path);
            TextRenderer.DrawText(e.Graphics, Text, Font, rect, Design.Faint,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            return;
        }

        if (Primary)
        {
            using var brush = new LinearGradientBrush(rect, Design.Accent, Design.AccentDeep,
                LinearGradientMode.ForwardDiagonal);
            e.Graphics.FillPath(brush, path);
        }
        else
        {
            using var brush = new SolidBrush(FillColor ?? Design.Panel2);
            e.Graphics.FillPath(brush, path);
            using var pen = new Pen(Design.Border);
            e.Graphics.DrawPath(pen, path);
        }

        var fore = Primary ? Color.White : Design.Text;
        TextRenderer.DrawText(e.Graphics, Text, Font, rect, fore,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }
}

internal sealed class AvatarCircle : Control
{
    public AvatarCircle()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer, true);
        Size = new Size(44, 44);
        BackColor = Design.Accent;
        ForeColor = Color.White;
        Font = Design.Ui(12, FontStyle.Bold);
        Text = "FS";
    }

    protected override void OnPaintBackground(PaintEventArgs e) { }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(1, 1, Width - 2, Height - 2);
        using var path = new GraphicsPath();
        path.AddEllipse(rect);
        using var brush = new LinearGradientBrush(rect, BackColor == Color.Transparent ? Design.Accent : BackColor,
            Design.ColorFromHex("#0F172A"), LinearGradientMode.ForwardDiagonal);
        e.Graphics.FillPath(brush, path);
        using var pen = new Pen(Color.FromArgb(70, 255, 255, 255));
        e.Graphics.DrawPath(pen, path);
        TextRenderer.DrawText(e.Graphics, Text, Font, rect, ForeColor,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }
}

internal sealed class ContactList : ListBox
{
    public ContactList()
    {
        DrawMode = DrawMode.OwnerDrawFixed;
        ItemHeight = 62;
        IntegralHeight = false;
        BackColor = Design.Bg;
        ForeColor = Design.Text;
        BorderStyle = BorderStyle.FixedSingle;
        Font = Design.Ui(10);
    }

    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= Items.Count) return;
        if (Items[e.Index] is not Contact contact) return;

        e.DrawBackground();
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var row = new Rectangle(e.Bounds.X + 3, e.Bounds.Y + 3, e.Bounds.Width - 6, e.Bounds.Height - 6);

        if ((e.State & DrawItemState.Selected) != 0)
        {
            using var selected = new LinearGradientBrush(row,
                Color.FromArgb(40, 99, 102, 241), Color.FromArgb(18, 34, 211, 238),
                LinearGradientMode.Horizontal);
            using var path = UiShapes.RoundedRect(row, 10);
            g.FillPath(selected, path);
        }

        var color = Design.ColorFromHex(contact.AvatarColor);
        var avatarRect = new Rectangle(row.X + 9, row.Y + 9, 40, 40);
        using var avatarPath = new GraphicsPath();
        avatarPath.AddEllipse(avatarRect);
        using var avatarBrush = new LinearGradientBrush(avatarRect, color, Design.Panel3, LinearGradientMode.ForwardDiagonal);
        g.FillPath(avatarBrush, avatarPath);

        var initials = string.Concat(contact.Name.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Take(2).Select(p => char.ToUpperInvariant(p[0])));
        if (initials.Length == 0) initials = "FS";
        TextRenderer.DrawText(g, initials, Design.Ui(11, FontStyle.Bold), avatarRect, Color.White,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

        var textX = avatarRect.Right + 13;
        TextRenderer.DrawText(g, contact.Name, Design.Ui(11, FontStyle.Bold),
            new Rectangle(textX, row.Y + 8, row.Width - 100, 22), Design.TextStrong,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding);
        TextRenderer.DrawText(g, ProfileStore.ShortId(contact.Id), Design.Mono(9),
            new Rectangle(textX, row.Y + 31, row.Width - 100, 18), Design.Muted,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding);

        var status = contact.Endpoints.Count > 0 ? "● pronto" : "● sem endereço";
        var statusColor = contact.Endpoints.Count > 0 ? Design.Success : Design.Warn;
        TextRenderer.DrawText(g, status, Design.Ui(9),
            new Rectangle(row.Right - 96, row.Y + 20, 88, 22), statusColor,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.NoPadding);
    }
}
