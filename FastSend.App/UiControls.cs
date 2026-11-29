using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Text;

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

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool AccentBar { get; set; }

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color AccentColor { get; set; } = Design.Accent;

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
        using var canvas = new SolidBrush(Design.Bg);
        e.Graphics.FillRectangle(canvas, ClientRectangle);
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

        using var shine = new Pen(Color.FromArgb(14, 255, 255, 255));
        var top = new Rectangle(rect.X + 1, rect.Y + 1, rect.Width - 2, rect.Height - 2);
        using var topPath = UiShapes.RoundedRect(top, Math.Max(1, Radius - 1));
        e.Graphics.DrawPath(shine, topPath);

        if (AccentBar)
        {
            using var accent = new SolidBrush(AccentColor);
            e.Graphics.FillRectangle(accent, rect.X + 14, rect.Y, 46, 3);
        }
    }
}

internal sealed class ContentHost : Panel
{
    public ContentHost()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Design.Background;
    }

    protected override void OnPaintBackground(PaintEventArgs e) { }

    protected override void OnPaint(PaintEventArgs e)
    {
        using var baseBrush = new SolidBrush(Design.Background);
        e.Graphics.FillRectangle(baseBrush, ClientRectangle);
        using var glow = new LinearGradientBrush(new Rectangle(0, 0, Math.Max(1, Width), 220), Color.FromArgb(24, Design.Primary), Color.FromArgb(0, Design.Background), LinearGradientMode.Vertical);
        e.Graphics.FillRectangle(glow, 0, 0, Width, 220);
        using var grid = new Pen(Color.FromArgb(10, 120, 160, 255));
        for (var x = 24; x < Width; x += 36) e.Graphics.DrawLine(grid, x, 0, x, Math.Min(Height, 260));
        for (var y = 24; y < Math.Min(Height, 260); y += 36) e.Graphics.DrawLine(grid, 0, y, Width, y);
    }
}

internal sealed class SidebarHost : Panel
{
    public SidebarHost()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Design.Sidebar;
    }

    protected override void OnPaintBackground(PaintEventArgs e) { }

    protected override void OnPaint(PaintEventArgs e)
    {
        using var brush = new SolidBrush(Design.Sidebar);
        e.Graphics.FillRectangle(brush, ClientRectangle);
        using var pen = new Pen(Design.BorderSoft);
        e.Graphics.DrawLine(pen, Width - 1, 0, Width - 1, Height - 1);
        using var accent = new LinearGradientBrush(new Rectangle(Width - 2, 0, 2, Height), Design.Primary, Design.Secondary, LinearGradientMode.Vertical);
        e.Graphics.FillRectangle(accent, Width - 2, 0, 2, Height);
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
        using var canvas = new SolidBrush(Design.BgSoft);
        e.Graphics.FillRectangle(canvas, ClientRectangle);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using var path = UiShapes.RoundedRect(rect, 11);
        using var brush = new LinearGradientBrush(
            rect, Design.Primary, Design.Secondary, LinearGradientMode.ForwardDiagonal);
        e.Graphics.FillPath(brush, path);

        using var font = Design.Ui(18, FontStyle.Bold);
        TextRenderer.DrawText(e.Graphics, "F", font, rect, Design.OnAccent,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }
}

internal enum NavGlyph { Home, Transfers, Friends, History, Settings, About, Send, Receive, Profile, Update }

internal sealed class NavButton : Button
{
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Active { get; set; }

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Index { get; set; } = "";

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public NavGlyph Glyph { get; set; }

    public NavButton()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer, true);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        BackColor = Design.BgSoft;
        ForeColor = Design.Muted;
        Font = Design.Ui(11.5f, FontStyle.Bold);
        TextAlign = ContentAlignment.MiddleLeft;
        Cursor = Cursors.Hand;
    }

    protected override void OnPaintBackground(PaintEventArgs e) { }

    protected override void OnPaint(PaintEventArgs e)
    {
        using var canvas = new SolidBrush(Design.Sidebar);
        e.Graphics.FillRectangle(canvas, ClientRectangle);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        var hover = ClientRectangle.Contains(PointToClient(MousePosition)) && Enabled;

        using var path = UiShapes.RoundedRect(rect, 10);
        if (Active)
        {
            using var fill = new LinearGradientBrush(rect, Color.FromArgb(52, 22, 133, 255), Color.FromArgb(28, 113, 59, 255), LinearGradientMode.Horizontal);
            e.Graphics.FillPath(fill, path);
            using var border = new Pen(Color.FromArgb(90, Design.Primary));
            e.Graphics.DrawPath(border, path);
            using var bar = new SolidBrush(Design.Primary);
            e.Graphics.FillRectangle(bar, 0, 10, 3, Height - 20);
        }
        else if (hover)
        {
            using var fill = new SolidBrush(Color.FromArgb(40, Design.Panel3));
            e.Graphics.FillPath(fill, path);
        }

        var fore = !Enabled ? Design.Faint : Active ? Design.TextStrong : Design.Muted;
        var iconColor = !Enabled ? Design.Faint : Active ? Design.Primary : Design.Faint;
        var iconBox = new Rectangle(14, (Height - 26) / 2, 26, 26);
        DrawGlyph(e.Graphics, iconBox, iconColor);

        TextRenderer.DrawText(e.Graphics, Text, Font,
            new Rectangle(50, 0, Width - 56, Height), fore,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);

        if (!string.IsNullOrWhiteSpace(Index))
        {
            TextRenderer.DrawText(e.Graphics, Index, Design.Mono(8, FontStyle.Bold),
                new Rectangle(Width - 34, 0, 26, Height),
                Active ? Design.Primary : Design.Faint,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.NoPadding);
        }
    }

    private void DrawGlyph(Graphics g, Rectangle box, Color color)
    {
        var cx = box.X + box.Width / 2;
        var cy = box.Y + box.Height / 2;
        using var pen = new Pen(color, 2f);

        switch (Glyph)
        {
            case NavGlyph.Home:
                g.DrawLines(pen, new[] { new Point(cx - 8, cy), new Point(cx, cy - 8), new Point(cx + 8, cy), new Point(cx + 6, cy + 8), new Point(cx - 6, cy + 8), new Point(cx - 8, cy) });
                g.DrawLine(pen, cx - 2, cy + 8, cx - 2, cy + 3); g.DrawLine(pen, cx + 2, cy + 8, cx + 2, cy + 3); g.DrawLine(pen, cx - 2, cy + 3, cx + 2, cy + 3);
                break;
            case NavGlyph.Transfers:
            case NavGlyph.Send:
                g.DrawLines(pen, new[] { new Point(cx - 7, cy + 7), new Point(cx + 7, cy - 7), new Point(cx + 1, cy - 7), new Point(cx + 7, cy - 7), new Point(cx + 7, cy - 1) });
                g.DrawLines(pen, new[] { new Point(cx - 8, cy - 2), new Point(cx - 2, cy - 8), new Point(cx - 8, cy - 8), new Point(cx - 8, cy - 2), new Point(cx - 2, cy - 2) });
                break;
            case NavGlyph.Receive:
                g.DrawLines(pen, new[] { new Point(cx + 7, cy - 7), new Point(cx - 7, cy + 7), new Point(cx - 1, cy + 7), new Point(cx - 7, cy + 7), new Point(cx - 7, cy + 1) });
                break;
            case NavGlyph.Friends:
                g.DrawEllipse(pen, cx - 10, cy - 7, 10, 10);
                g.DrawEllipse(pen, cx + 1, cy - 7, 10, 10);
                g.DrawArc(pen, cx - 13, cy + 1, 26, 14, 190, 160);
                break;
            case NavGlyph.History:
                g.DrawEllipse(pen, cx - 8, cy - 8, 16, 16);
                g.DrawLines(pen, new[] { new Point(cx, cy - 4), new Point(cx, cy), new Point(cx + 4, cy + 2) });
                break;
            case NavGlyph.Settings:
                g.DrawEllipse(pen, cx - 3, cy - 3, 6, 6);
                g.DrawRectangle(pen, cx - 8, cy - 8, 16, 16);
                break;
            case NavGlyph.About:
                g.DrawEllipse(pen, cx - 8, cy - 8, 16, 16);
                g.DrawLine(pen, cx, cy - 1, cx, cy + 5);
                using (var dot = new SolidBrush(color)) g.FillEllipse(dot, cx - 1, cy - 5, 3, 3);
                break;
            case NavGlyph.Profile:
                g.DrawEllipse(pen, cx - 6, cy - 9, 12, 12);
                g.DrawArc(pen, cx - 10, cy - 1, 20, 20, 15, 150);
                break;
            case NavGlyph.Update:
                g.DrawArc(pen, cx - 8, cy - 8, 16, 16, 35, 285);
                g.DrawLines(pen, new[] { new Point(cx + 8, cy - 7), new Point(cx + 8, cy - 1), new Point(cx + 2, cy - 1) });
                break;
        }
    }
}

internal sealed class StatusChip : Control
{
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color DotColor { get; set; } = Design.Accent2;

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color CanvasColor { get; set; } = Design.Bg;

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
        using var canvas = new SolidBrush(CanvasColor);
        e.Graphics.FillRectangle(canvas, ClientRectangle);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using var path = UiShapes.RoundedRect(rect, 8);
        using var brush = new SolidBrush(BackColor);
        e.Graphics.FillPath(brush, path);
        using var pen = new Pen(Design.BorderSoft);
        e.Graphics.DrawPath(pen, path);

        using var dot = new SolidBrush(DotColor);
        e.Graphics.FillEllipse(dot, 10, Height / 2 - 4, 8, 8);

        TextRenderer.DrawText(e.Graphics, Text, Font,
            new Rectangle(24, 0, Width - 30, Height), ForeColor,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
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
        using var canvas = new SolidBrush(Design.Panel3);
        e.Graphics.FillRectangle(canvas, ClientRectangle);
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
        using var canvas = new SolidBrush(Design.Panel);
        e.Graphics.FillRectangle(canvas, ClientRectangle);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = UiShapes.RoundedRect(new Rectangle(0, 0, Width - 1, Height - 1), 7);
        using var brush = new SolidBrush(BackColor);
        e.Graphics.FillPath(brush, path);
    }
}

internal sealed class RoundedButton : Button
{
    private bool _pressed;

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
        FlatAppearance.MouseDownBackColor = Color.Transparent;
        FlatAppearance.MouseOverBackColor = Color.Transparent;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer, true);
        Font = Design.Ui(10.5f, FontStyle.Bold);
        Cursor = Cursors.Hand;
    }

    protected override void OnMouseDown(MouseEventArgs mevent) { _pressed = true; Invalidate(); base.OnMouseDown(mevent); }
    protected override void OnMouseUp(MouseEventArgs mevent) { _pressed = false; Invalidate(); base.OnMouseUp(mevent); }
    protected override void OnMouseLeave(EventArgs e) { _pressed = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseEnter(EventArgs e) { Invalidate(); base.OnMouseEnter(e); }

    protected override void OnPaintBackground(PaintEventArgs e) { }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var canvas = new SolidBrush(Parent?.BackColor ?? Design.Panel);
        e.Graphics.FillRectangle(canvas, ClientRectangle);
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using var path = UiShapes.RoundedRect(rect, Radius);

        if (!Enabled)
        {
            using var disabled = new SolidBrush(Color.FromArgb(40, 50, 70));
            e.Graphics.FillPath(disabled, path);
            using var disabledBorder = new Pen(Color.FromArgb(60, 70, 90));
            e.Graphics.DrawPath(disabledBorder, path);
            TextRenderer.DrawText(e.Graphics, Text, Font, rect, Design.Faint,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
            return;
        }

        var hover = ClientRectangle.Contains(PointToClient(MousePosition));
        var pressShift = _pressed ? 1 : 0;
        if (Primary)
        {
            var c1 = _pressed ? Design.AccentDeep : hover ? Color.FromArgb(52, 150, 255) : Design.Primary;
            var c2 = _pressed ? Color.FromArgb(90, 45, 220) : hover ? Color.FromArgb(130, 78, 255) : Design.Secondary;
            using var brush = new LinearGradientBrush(rect, c1, c2, LinearGradientMode.Horizontal);
            e.Graphics.FillPath(brush, path);
            using var glow = new Pen(Color.FromArgb(hover ? 90 : 40, 255, 255, 255));
            e.Graphics.DrawPath(glow, path);
        }
        else
        {
            var fill = FillColor ?? Design.Panel2;
            var bg = _pressed ? Design.Blend(fill, Color.Black, 0.15f) : hover ? Design.Panel3 : fill;
            using var brush = new SolidBrush(bg);
            e.Graphics.FillPath(brush, path);
            using var pen = new Pen(hover ? Design.BorderFocus : Design.Border);
            e.Graphics.DrawPath(pen, path);
        }

        var fore = Primary ? Design.OnAccent : Design.Text;
        var textRect = new Rectangle(rect.X, rect.Y + pressShift, rect.Width, rect.Height);
        TextRenderer.DrawText(e.Graphics, Text, Font, textRect, fore,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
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
        using var canvas = new SolidBrush(Design.Panel);
        e.Graphics.FillRectangle(canvas, ClientRectangle);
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
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string EmptyText { get; set; } = "Nenhum contato por aqui ainda.";

    public ContactList()
    {
        DrawMode = DrawMode.OwnerDrawFixed;
        ItemHeight = 68;
        IntegralHeight = false;
        BackColor = Design.Bg;
        ForeColor = Design.Text;
        BorderStyle = BorderStyle.None;
        Font = Design.Ui(10);
        SetStyle(ControlStyles.OptimizedDoubleBuffer, true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (Items.Count == 0 && !string.IsNullOrWhiteSpace(EmptyText))
        {
            TextRenderer.DrawText(e.Graphics, EmptyText, Design.Ui(10f), ClientRectangle, Design.Faint,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (m.Msg == 0x000F && Items.Count == 0 && !string.IsNullOrWhiteSpace(EmptyText)) // WM_PAINT
        {
            using var g = Graphics.FromHwnd(Handle);
            TextRenderer.DrawText(g, EmptyText, Design.Ui(10f), ClientRectangle, Design.Faint,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }

    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= Items.Count) return;
        if (Items[e.Index] is not Contact contact) return;

        e.DrawBackground();
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var row = new Rectangle(e.Bounds.X + 4, e.Bounds.Y + 3, e.Bounds.Width - 8, e.Bounds.Height - 6);
        var selected = (e.State & DrawItemState.Selected) != 0;

        using (var path = UiShapes.RoundedRect(row, 12))
        {
            using var fill = new SolidBrush(selected ? Color.FromArgb(48, 22, 133, 255) : Design.Panel);
            g.FillPath(fill, path);
            using var border = new Pen(selected ? Color.FromArgb(110, Design.Primary) : Design.BorderSoft);
            g.DrawPath(border, path);
        }
        if (selected)
        {
            using var marker = new SolidBrush(Design.Primary);
            g.FillRectangle(marker, row.X + 1, row.Y + 12, 3, row.Height - 24);
        }

        var color = Design.ColorFromHex(contact.AvatarColor);
        var avatarRect = new Rectangle(row.X + 12, row.Y + 11, 42, 42);
        using (var avatarPath = new GraphicsPath())
        {
            avatarPath.AddEllipse(avatarRect);
            using var avatarBrush = new LinearGradientBrush(avatarRect, color, Design.Blend(color, Design.Secondary, 0.45f), LinearGradientMode.ForwardDiagonal);
            g.FillPath(avatarBrush, avatarPath);
        }

        var initials = string.Concat(contact.DisplayName.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Take(2).Select(p => char.ToUpperInvariant(p[0])));
        if (initials.Length == 0) initials = "FS";
        TextRenderer.DrawText(g, initials, Design.Ui(11, FontStyle.Bold), avatarRect, Color.White,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

        var textX = avatarRect.Right + 14;
        var statusW = 110;
        TextRenderer.DrawText(g, contact.DisplayName + (contact.Blocked ? " (bloqueado)" : ""), Design.Ui(11, FontStyle.Bold),
            new Rectangle(textX, row.Y + 10, row.Width - textX - statusW, 22), Design.TextStrong,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        TextRenderer.DrawText(g, ProfileStore.ShortId(contact.Id), Design.Mono(8.8f),
            new Rectangle(textX, row.Y + 34, row.Width - textX - statusW, 18), Design.Muted,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding);

        var (status, statusColor) = contact.Blocked
            ? ("bloqueado", Design.Danger)
            : contact.Online == true
                ? ("online", Design.Success)
                : contact.Online == false
                    ? ("offline", Design.Muted)
                    : contact.Endpoints.Count > 0
                        ? ("pronto", Design.Success)
                        : ("sem endereço", Design.Warn);
        var pill = new Rectangle(row.Right - statusW + 6, row.Y + 22, statusW - 18, 24);
        using (var pillPath = UiShapes.RoundedRect(pill, 12))
        using (var pillBg = new SolidBrush(Color.FromArgb(40, statusColor)))
        using (var pillBorder = new Pen(Color.FromArgb(90, statusColor)))
        {
            g.FillPath(pillBg, pillPath);
            g.DrawPath(pillBorder, pillPath);
        }
        using var dot = new SolidBrush(statusColor);
        g.FillEllipse(dot, pill.X + 8, pill.Y + 8, 7, 7);
        TextRenderer.DrawText(g, status, Design.Ui(8.8f, FontStyle.Bold),
            new Rectangle(pill.X + 18, pill.Y, pill.Width - 22, pill.Height), statusColor,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
    }
}

internal sealed class TopBar : Panel
{
    public TopBar()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer, true);
        BackColor = Design.BgSoft;
    }

    protected override void OnPaintBackground(PaintEventArgs e) { }

    protected override void OnPaint(PaintEventArgs e)
    {
        using var fill = new SolidBrush(Design.Background);
        e.Graphics.FillRectangle(fill, ClientRectangle);
        using var line = new Pen(Design.BorderSoft);
        e.Graphics.DrawLine(line, 0, Height - 1, Width, Height - 1);
    }
}

internal sealed class CardHead : Control
{
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Index { get; set; } = "";

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Title { get; set; } = "";

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Subtitle { get; set; } = "";

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Meta { get; set; } = "";

    public CardHead()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Design.Panel;
        ForeColor = Design.Text;
        Font = Design.Ui(13f, FontStyle.Bold);
        Size = new Size(600, 64);
    }

    protected override void OnPaintBackground(PaintEventArgs e) { }

    protected override void OnPaint(PaintEventArgs e)
    {
        using var canvas = new SolidBrush(BackColor);
        e.Graphics.FillRectangle(canvas, ClientRectangle);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

        if (Index.Length > 0)
        {
            var badge = new Rectangle(20, 16, 32, 32);
            using var path = UiShapes.RoundedRect(badge, 9);
            using var fill = new LinearGradientBrush(badge, Design.Primary, Design.Secondary, LinearGradientMode.ForwardDiagonal);
            e.Graphics.FillPath(fill, path);
            TextRenderer.DrawText(e.Graphics, Index, Design.Ui(9.5f, FontStyle.Bold), badge,
                Design.OnAccent, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        var textX = Index.Length > 0 ? 64 : 20;
        var metaW = Meta.Length > 0 ? 170 : 0;
        var titleWidth = Math.Max(80, Width - textX - metaW - 16);
        TextRenderer.DrawText(e.Graphics, Title, Font,
            new Rectangle(textX, 12, titleWidth, 24), Design.TextStrong,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        TextRenderer.DrawText(e.Graphics, Subtitle, Design.Ui(9.5f),
            new Rectangle(textX, 36, titleWidth, 18), Design.Muted,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

        if (Meta.Length > 0)
        {
            TextRenderer.DrawText(e.Graphics, Meta, Design.Mono(8.5f, FontStyle.Bold),
                new Rectangle(Width - metaW - 16, 20, metaW, 24), Design.Primary,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }

        using var line = new Pen(Color.FromArgb(40, 80, 110, 150));
        e.Graphics.DrawLine(line, 20, Height - 1, Width - 20, Height - 1);
    }
}

internal class DarkInput : TextBox
{
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Cue { get; set; } = "";

    public DarkInput()
    {
        BorderStyle = BorderStyle.None;
        BackColor = Design.Bg;
        ForeColor = Design.Text;
        Font = Design.Ui(Design.FieldFontSize);
        Padding = new Padding(12, 6, 12, 6);
        MinimumSize = new Size(80, Design.FieldHeight);
    }

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (m.Msg != 0x000F || Width <= 0 || Height <= 0) return; // WM_PAINT
        using var g = Graphics.FromHwnd(Handle);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using var path = UiShapes.RoundedRect(rect, Design.RadiusSm);
        var borderColor = !Enabled ? Color.FromArgb(60, 70, 90) : Focused ? Design.BorderFocus : Design.Border;
        using var pen = new Pen(borderColor, Focused ? 1.6f : 1.2f);
        g.DrawPath(pen, path);
        if (Focused)
        {
            using var glow = new Pen(Color.FromArgb(35, Design.Primary));
            var inner = new Rectangle(rect.X + 1, rect.Y + 1, rect.Width - 2, rect.Height - 2);
            using var innerPath = UiShapes.RoundedRect(inner, Math.Max(1, Design.RadiusSm - 1));
            g.DrawPath(glow, innerPath);
        }
    }
}

/// <summary>Campo que aceita arrastar arquivos/pastas do Windows Explorer.</summary>
internal sealed class DropInput : DarkInput
{
    private const int WmDropFiles = 0x0233;
    private const int WsExAcceptFiles = 0x00000010;
    private bool _dragActive;

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern uint DragQueryFile(IntPtr hDrop, uint index, StringBuilder? buffer, uint capacity);

    [DllImport("shell32.dll")]
    private static extern void DragFinish(IntPtr hDrop);

    public event EventHandler<string[]>? PathsDropped;

    public DropInput()
    {
        AllowDrop = true;
        Cue = "Arraste aqui";
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var parameters = base.CreateParams;
            parameters.ExStyle |= WsExAcceptFiles;
            return parameters;
        }
    }

    private static bool HasFiles(DragEventArgs e) => e.Data?.GetDataPresent(DataFormats.FileDrop) == true;

    private static string[] ReadDropFiles(IntPtr hDrop)
    {
        var count = (int)DragQueryFile(hDrop, uint.MaxValue, null, 0);
        if (count <= 0) return Array.Empty<string>();
        var paths = new string[count];
        for (var i = 0; i < count; i++)
        {
            var length = (int)DragQueryFile(hDrop, (uint)i, null, 0);
            var buffer = new StringBuilder(length + 2);
            DragQueryFile(hDrop, (uint)i, buffer, (uint)buffer.Capacity);
            paths[i] = buffer.ToString();
        }
        return paths;
    }

    protected override void OnDragEnter(DragEventArgs e)
    {
        if (HasFiles(e))
        {
            e.Effect = DragDropEffects.Copy;
            _dragActive = true;
            Invalidate();
            return;
        }
        base.OnDragEnter(e);
    }

    protected override void OnDragOver(DragEventArgs e)
    {
        if (HasFiles(e))
        {
            e.Effect = DragDropEffects.Copy;
            return;
        }
        base.OnDragOver(e);
    }

    protected override void OnDragLeave(EventArgs e)
    {
        _dragActive = false;
        Invalidate();
        base.OnDragLeave(e);
    }

    protected override void OnDragDrop(DragEventArgs e)
    {
        _dragActive = false;
        Invalidate();
        if (HasFiles(e) && e.Data?.GetData(DataFormats.FileDrop) is string[] paths && paths.Length > 0)
            PathsDropped?.Invoke(this, paths);
        base.OnDragDrop(e);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WmDropFiles)
        {
            var drop = m.WParam;
            try
            {
                var paths = ReadDropFiles(drop);
                if (paths.Length > 0) PathsDropped?.Invoke(this, paths);
            }
            finally
            {
                DragFinish(drop);
                m.Result = IntPtr.Zero;
            }
            return;
        }

        base.WndProc(ref m);
        if (m.Msg != 0x000F || Width <= 0 || Height <= 0) return; // WM_PAINT
        using var g = Graphics.FromHwnd(Handle);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        if (_dragActive)
        {
            using var path = UiShapes.RoundedRect(rect, Design.RadiusSm);
            using var pen = new Pen(Design.Accent, 2f);
            g.DrawPath(pen, path);
        }
        if (TextLength == 0 && !string.IsNullOrWhiteSpace(Cue))
        {
            TextRenderer.DrawText(g, Cue, Design.Ui(Design.FieldFontSize),
                new Rectangle(Padding.Left, 0, Width - Padding.Left - Padding.Right, Height),
                Design.Faint, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }
    }
}

internal sealed class WindowButton : Control
{
    private bool _hover;
    private bool _pressed;

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool DangerHover { get; set; }

    public WindowButton()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer, true);
        SetStyle(ControlStyles.Selectable, false);
        BackColor = Design.Background;
        ForeColor = Design.Muted;
        Font = Design.Ui(14);
        Cursor = Cursors.Hand;
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { _pressed = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; Invalidate(); base.OnMouseUp(e); }

    protected override void OnPaintBackground(PaintEventArgs e) { }

    protected override void OnPaint(PaintEventArgs e)
    {
        var bg = !_hover ? BackColor : DangerHover ? Color.FromArgb(180, 60, 70) : Design.Panel2;
        if (_pressed) bg = DangerHover ? Color.FromArgb(150, 40, 50) : Design.Panel3;
        using var brush = new SolidBrush(bg);
        e.Graphics.FillRectangle(brush, ClientRectangle);
        var fore = _hover && DangerHover ? Color.White : _hover ? Design.TextStrong : ForeColor;
        TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, fore,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }
}

internal sealed class DarkCheckBox : Control
{
    private bool _checked;

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Checked
    {
        get => _checked;
        set
        {
            if (_checked == value) return;
            _checked = value;
            Invalidate();
            CheckedChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public event EventHandler? CheckedChanged;

    public DarkCheckBox()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable, true);
        BackColor = Design.Panel;
        ForeColor = Design.Muted;
        Font = Design.Ui(9.5f);
        Cursor = Cursors.Hand;
    }

    protected override void OnClick(EventArgs e)
    {
        if (!Enabled) return;
        Checked = !Checked;
        base.OnClick(e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (Enabled && (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter))
        {
            Checked = !Checked;
            e.SuppressKeyPress = true;
        }
        base.OnKeyDown(e);
    }

    protected override void OnPaintBackground(PaintEventArgs e) { }

    protected override void OnPaint(PaintEventArgs e)
    {
        using var canvas = new SolidBrush(BackColor);
        e.Graphics.FillRectangle(canvas, ClientRectangle);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var box = new Rectangle(1, (Height - 15) / 2, 15, 15);
        var border = Enabled ? (_checked ? Design.Accent : Design.Border) : Design.Faint;
        var mark = Enabled ? Design.Accent2 : Design.Faint;

        using var bg = new SolidBrush(Design.Bg);
        using var pen = new Pen(border, 1.5f);
        e.Graphics.FillRectangle(bg, box);
        e.Graphics.DrawRectangle(pen, box);

        if (_checked)
        {
            using var check = new Pen(mark, 2.2f);
            e.Graphics.DrawLines(check, new[]
            {
                new Point(box.X + 3, box.Y + 8),
                new Point(box.X + 6, box.Y + 11),
                new Point(box.X + 12, box.Y + 4),
            });
        }

        TextRenderer.DrawText(e.Graphics, Text, Font,
            new Rectangle(22, 0, Math.Max(0, Width - 22), Height),
            Enabled ? ForeColor : Design.Faint,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding);
    }
}

internal sealed class DarkNumberBox : Control
{
    private readonly TextBox _text = new();
    private readonly SpinnerButton _up;
    private readonly SpinnerButton _down;
    private bool _updating;
    private int _minimum = int.MinValue;
    private int _maximum = int.MaxValue;

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Minimum
    {
        get => _minimum;
        set
        {
            _minimum = value;
            if (_maximum < _minimum) _maximum = _minimum;
            Value = Value;
        }
    }

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Maximum
    {
        get => _maximum;
        set
        {
            _maximum = value;
            if (_minimum > _maximum) _minimum = _maximum;
            Value = Value;
        }
    }

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Value
    {
        get
        {
            if (int.TryParse(_text.Text, out var value)) return Math.Clamp(value, Minimum, Maximum);
            return Minimum;
        }
        set
        {
            var clamped = Math.Clamp(value, Minimum, Maximum);
            if (_text.Text == clamped.ToString()) return;
            _updating = true;
            _text.Text = clamped.ToString();
            _updating = false;
            ValueChanged?.Invoke(this, EventArgs.Empty);
            Invalidate();
        }
    }

    public event EventHandler? ValueChanged;

    public DarkNumberBox()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer, true);
        BackColor = Design.Bg;
        ForeColor = Design.Text;
        Font = Design.Ui(Design.FieldFontSize);

        _text.Location = new Point(12, 12);
        _text.BorderStyle = BorderStyle.None;
        _text.BackColor = Design.Bg;
        _text.ForeColor = Design.Text;
        _text.Font = Font;
        _text.TextAlign = HorizontalAlignment.Center;
        _text.Size = new Size(60, 20);
        _text.TextChanged += (_, _) =>
        {
            if (_updating) return;
            ValueChanged?.Invoke(this, EventArgs.Empty);
            Invalidate();
        };
        _text.Leave += (_, _) => Value = Value;
        _text.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Up) { Step(1); e.SuppressKeyPress = true; }
            else if (e.KeyCode == Keys.Down) { Step(-1); e.SuppressKeyPress = true; }
        };
        Controls.Add(_text);

        _up = new SpinnerButton(true);
        _down = new SpinnerButton(false);
        _up.Click += (_, _) => Step(1);
        _down.Click += (_, _) => Step(-1);
        Controls.Add(_up);
        Controls.Add(_down);

        Size = new Size(100, Design.FieldHeight);
    }

    public override bool Focused => base.Focused || _text.Focused;

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (_up is null || _down is null) return;
        var spinnerWidth = 30;
        // TextBox de uma linha mantém altura fixa pelo Windows; centralizamos
        // manualmente o texto dentro do campo de 44 px.
        _text.Location = new Point(12, Math.Max(0, (Height - _text.Height) / 2));
        _text.Width = Math.Max(30, Width - spinnerWidth - 20);
        _up.Location = new Point(Width - spinnerWidth - 2, 2);
        _up.Size = new Size(spinnerWidth, Math.Max(12, Height / 2 - 3));
        _down.Location = new Point(Width - spinnerWidth - 2, Height / 2 + 1);
        _down.Size = new Size(spinnerWidth, Math.Max(12, Height - Height / 2 - 3));
    }

    public void Step(int delta)
    {
        if (!Enabled) return;
        var step = Math.Max(1, Math.Abs(delta) * (ModifierKeys.HasFlag(Keys.Shift) ? 10 : 1));
        Value = Value + Math.Sign(delta) * step;
        _text.Focus();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left && !_text.Bounds.Contains(e.Location)) _text.Focus();
        base.OnMouseDown(e);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if (Enabled) Step(e.Delta > 0 ? 1 : -1);
        if (e is HandledMouseEventArgs handled) handled.Handled = true;
        base.OnMouseWheel(e);
    }

    protected override void OnPaintBackground(PaintEventArgs e) { }

    protected override void OnPaint(PaintEventArgs e)
    {
        using var canvas = new SolidBrush(BackColor);
        e.Graphics.FillRectangle(canvas, ClientRectangle);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using var path = UiShapes.RoundedRect(rect, Design.RadiusSm);
        using var brush = new SolidBrush(Design.Bg);
        e.Graphics.FillPath(brush, path);
        using var pen = new Pen(Enabled ? Design.Border : Design.Faint);
        e.Graphics.DrawPath(pen, path);
    }

    private sealed class SpinnerButton : Control
    {
        private readonly bool _up;
        private bool _hover;

        public SpinnerButton(bool up)
        {
            _up = up;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer, true);
            BackColor = Design.Bg;
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaintBackground(PaintEventArgs e) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            using var fill = new SolidBrush(_hover && Enabled ? Design.Panel2 : BackColor);
            e.Graphics.FillRectangle(fill, ClientRectangle);

            var cx = Width / 2;
            var cy = Height / 2;
            var dir = _up ? -1 : 1;
            var fore = !Enabled ? Design.Faint : _hover ? Design.Accent2 : Design.Muted;
            using var pen = new Pen(fore, 2.2f);
            e.Graphics.DrawLines(pen, new[]
            {
                new Point(cx - 5, cy + dir * 1),
                new Point(cx, cy - dir * 4),
                new Point(cx + 5, cy + dir * 1),
            });
        }
    }
}

internal sealed class DarkCombo : Control
{
    private readonly DarkComboItemCollection _items = new();
    private ComboPopup? _popup;
    private int _selected = -1;
    private bool _suppressClick;
    private long _lastPopupCloseTick;

    public DarkComboItemCollection Items => _items;

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int SelectedIndex
    {
        get => _selected;
        set
        {
            if (value < -1 || value >= _items.Count || value == _selected) return;
            _selected = value;
            SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
            Invalidate();
        }
    }

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public object? SelectedItem
    {
        get => _selected >= 0 && _selected < _items.Count ? _items[_selected] : null;
        set
        {
            if (value is null) { SelectedIndex = -1; return; }
            var idx = _items.Items.ToList().FindIndex(x => string.Equals(x, value.ToString(), StringComparison.Ordinal));
            if (idx >= 0) SelectedIndex = idx;
        }
    }

    public string SelectedText => _selected >= 0 && _selected < _items.Count ? _items[_selected] : "";

    public event EventHandler? SelectedIndexChanged;

    public DarkCombo()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable, true);
        BackColor = Design.Bg;
        ForeColor = Design.Text;
        Font = Design.Ui(Design.FieldFontSize);
        Size = new Size(190, Design.FieldHeight);
        Cursor = Cursors.Hand;
    }

    private void TogglePopup()
    {
        if (!Enabled) return;
        if (_popup is not null)
        {
            ClosePopup();
            return;
        }

        // Evita reabrir logo após o popup ter sido fechado pelo clique no próprio combo.
        if (Environment.TickCount64 - _lastPopupCloseTick < 120) return;

        var popup = new ComboPopup(this);
        _popup = popup;
        popup.FormClosed += (_, _) =>
        {
            if (ReferenceEquals(_popup, popup)) _popup = null;
            _lastPopupCloseTick = Environment.TickCount64;
            Invalidate();
        };
        var owner = FindForm();
        if (owner is null) popup.Show();
        else popup.Show(owner);
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left)
        {
            TogglePopup();
            _suppressClick = true;
        }
    }

    protected override void OnClick(EventArgs e)
    {
        if (_suppressClick)
        {
            _suppressClick = false;
            return;
        }
        base.OnClick(e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        switch (e.KeyCode)
        {
            case Keys.Up:
                MoveSelection(-1);
                e.SuppressKeyPress = true;
                break;
            case Keys.Down:
                MoveSelection(1);
                e.SuppressKeyPress = true;
                break;
            case Keys.Enter:
            case Keys.Space:
                TogglePopup();
                e.SuppressKeyPress = true;
                break;
            case Keys.Escape:
                ClosePopup();
                e.SuppressKeyPress = true;
                break;
        }
        base.OnKeyDown(e);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        MoveSelection(e.Delta > 0 ? -1 : 1);
        if (e is HandledMouseEventArgs handled) handled.Handled = true;
        base.OnMouseWheel(e);
    }

    private void MoveSelection(int delta)
    {
        if (!Enabled || _items.Count == 0) return;
        var next = _selected + delta;
        if (next < 0) next = _items.Count - 1;
        if (next >= _items.Count) next = 0;
        SelectedIndex = next;
    }

    protected override void OnPaintBackground(PaintEventArgs e) { }

    protected override void OnPaint(PaintEventArgs e)
    {
        using var canvas = new SolidBrush(BackColor);
        e.Graphics.FillRectangle(canvas, ClientRectangle);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using var path = UiShapes.RoundedRect(rect, Design.RadiusSm);
        using var brush = new SolidBrush(Design.Bg);
        e.Graphics.FillPath(brush, path);
        using var pen = new Pen(_popup is not null ? Design.Accent : Enabled ? Design.Border : Design.Faint);
        e.Graphics.DrawPath(pen, path);

        TextRenderer.DrawText(e.Graphics, SelectedText, Font,
            new Rectangle(12, 0, Math.Max(1, Width - 46), Height),
            Enabled ? ForeColor : Design.Faint,
            TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

        var cx = Width - 22;
        var cy = Height / 2;
        var arrowColor = Enabled ? Design.Muted : Design.Faint;
        using var arrow = new Pen(arrowColor, 2.2f);
        e.Graphics.DrawLines(arrow, new[]
        {
            new Point(cx - 5, cy - 2),
            new Point(cx, cy + 3),
            new Point(cx + 5, cy - 2),
        });
    }

    internal void ClosePopup() => _popup?.Close();

    public sealed class DarkComboItemCollection
    {
        private readonly List<string> _list = new();
        public int Count => _list.Count;
        public string this[int index] => _list[index];
        public IReadOnlyList<string> Items => _list;

        public void Add(string item) => _list.Add(item ?? "");

        public void AddRange(IEnumerable<object> items)
        {
            foreach (var item in items) Add(item?.ToString() ?? "");
        }

        public void Clear() => _list.Clear();
    }

    private sealed class ComboPopup : Form
    {
        private const int RowHeight = Design.ComboRowHeight;
        private const int RowTop = 6;
        private readonly DarkCombo _owner;
        private readonly Panel _list;
        private int _hover = -1;

        public ComboPopup(DarkCombo owner)
        {
            _owner = owner;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            BackColor = Design.Panel;
            ForeColor = Design.Text;
            KeyPreview = true;
            Location = owner.PointToScreen(new Point(0, owner.Height + 4));
            Size = new Size(owner.Width, Math.Max(RowHeight, owner.Items.Count * RowHeight) + RowTop * 2);

            _list = new ComboListPanel { Dock = DockStyle.Fill, BackColor = Design.Panel };
            _list.Paint += List_Paint;
            _list.MouseDown += List_MouseDown;
            _list.MouseMove += List_MouseMove;
            _list.MouseLeave += (_, _) => { _hover = -1; _list.Invalidate(); };
            Controls.Add(_list);

            KeyDown += (_, e) =>
            {
                if (e.KeyCode == Keys.Escape) Close();
            };
            Deactivate += (_, _) => Close();
        }

        private void List_Paint(object? sender, PaintEventArgs e)
        {
            using var canvas = new SolidBrush(BackColor);
            e.Graphics.FillRectangle(canvas, ClientRectangle);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var path = UiShapes.RoundedRect(new Rectangle(0, 0, Width - 1, Height - 1), Design.RadiusSm);
            using var brush = new SolidBrush(Design.Panel);
            e.Graphics.FillPath(brush, path);
            using var pen = new Pen(Design.Border);
            e.Graphics.DrawPath(pen, path);

            for (var i = 0; i < _owner.Items.Count; i++)
            {
                var row = new Rectangle(6, RowTop + i * RowHeight, Width - 13, RowHeight - 4);
                if (i == _owner.SelectedIndex || i == _hover)
                {
                    var color = i == _owner.SelectedIndex ? Design.Panel3 : Design.Panel2;
                    using var selected = new SolidBrush(color);
                    using var selectedPath = UiShapes.RoundedRect(row, 8);
                    e.Graphics.FillPath(selected, selectedPath);
                }
                TextRenderer.DrawText(e.Graphics, _owner.Items[i], _owner.Font,
                    new Rectangle(row.X + 10, row.Y, row.Width - 10, row.Height),
                    i == _owner.SelectedIndex ? Design.TextStrong : Design.Muted,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
                if (i < _owner.Items.Count - 1)
                {
                    using var line = new Pen(Color.FromArgb(18, 255, 255, 255));
                    e.Graphics.DrawLine(line, row.X + 6, row.Bottom, row.Right - 6, row.Bottom);
                }
            }
        }

        private void List_MouseMove(object? sender, MouseEventArgs e)
        {
            var index = (e.Y - RowTop) / RowHeight;
            if (index < 0 || index >= _owner.Items.Count) index = -1;
            if (index == _hover) return;
            _hover = index;
            _list.Invalidate();
        }

        private void List_MouseDown(object? sender, MouseEventArgs e)
        {
            var index = (e.Y - RowTop) / RowHeight;
            if (index < 0 || index >= _owner.Items.Count) return;
            _owner.SelectedIndex = index;
            Close();
        }

        private sealed class ComboListPanel : Panel
        {
            public ComboListPanel()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                         ControlStyles.OptimizedDoubleBuffer, true);
            }
        }
    }
}

internal sealed class SpeedChart : Control
{
    private readonly List<double> _samples = new();
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string EmptyText { get; set; } = "Aguardando dados reais de transferência";

    public SpeedChart()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Design.Panel;
        ForeColor = Design.Muted;
    }

    public void SetSamples(IEnumerable<double> samples)
    {
        _samples.Clear();
        foreach (var s in samples.Where(v => v >= 0).TakeLast(60)) _samples.Add(s);
        Invalidate();
    }

    public void ClearSamples() { _samples.Clear(); Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var bg = new SolidBrush(Design.Panel);
        e.Graphics.FillRectangle(bg, ClientRectangle);
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using var border = new Pen(Design.BorderSoft);
        using var path = UiShapes.RoundedRect(rect, 10);
        e.Graphics.DrawPath(border, path);
        var plot = Rectangle.Inflate(rect, -12, -12);
        if (plot.Width < 20 || plot.Height < 20) return;
        using var grid = new Pen(Color.FromArgb(28, 120, 150, 200));
        for (int i = 1; i < 4; i++)
        {
            var y = plot.Top + (plot.Height * i / 4);
            e.Graphics.DrawLine(grid, plot.Left, y, plot.Right, y);
        }
        if (_samples.Count < 2)
        {
            TextRenderer.DrawText(e.Graphics, EmptyText, Design.Ui(9.5f), plot, Design.Faint,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            return;
        }
        var max = Math.Max(1.0, _samples.Max());
        PointF Pt(int i, double v)
        {
            var x = plot.Left + (plot.Width * i / (double)(_samples.Count - 1));
            var y = plot.Bottom - (float)((v / max) * plot.Height);
            return new PointF((float)x, y);
        }
        var pts = _samples.Select((v, i) => Pt(i, v)).ToArray();
        using var areaPath = new GraphicsPath();
        areaPath.AddLines(pts);
        areaPath.AddLine(pts[^1].X, plot.Bottom, pts[0].X, plot.Bottom);
        areaPath.CloseFigure();
        using var areaBrush = new LinearGradientBrush(plot, Color.FromArgb(70, Design.Primary), Color.FromArgb(8, Design.Secondary), LinearGradientMode.Vertical);
        e.Graphics.FillPath(areaBrush, areaPath);
        using var linePen = new Pen(Design.Primary, 2.2f);
        e.Graphics.DrawLines(linePen, pts);
        using var dotBrush = new SolidBrush(Design.Success);
        var last = pts[^1];
        e.Graphics.FillEllipse(dotBrush, last.X - 3, last.Y - 3, 6, 6);
        TextRenderer.DrawText(e.Graphics, $"{max:0.0} MB/s pico", Design.Mono(8.5f, FontStyle.Bold), new Rectangle(plot.Left, plot.Top - 2, 140, 18), Design.Faint, TextFormatFlags.NoPadding);
    }
}
