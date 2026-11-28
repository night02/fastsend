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
        BorderStyle = BorderStyle.None;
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

/// <summary>
/// Painel transparente sem o fundo branco que o Panel nativo herda quando o pai
/// é desenhado por UserPaint. Usado apenas como agrupador de labels.
/// </summary>
internal sealed class HeaderPanel : Control
{
    public HeaderPanel()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
    }

    protected override void OnPaintBackground(PaintEventArgs e) { }
    protected override void OnPaint(PaintEventArgs e) { }
}

internal sealed class WindowButton : Control
{
    private bool _hover;

    public WindowButton()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer, true);
        SetStyle(ControlStyles.Selectable, false);
        BackColor = Design.BgSoft;
        ForeColor = Design.Muted;
        Font = Design.Ui(16);
        Cursor = Cursors.Hand;
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaintBackground(PaintEventArgs e) { }

    protected override void OnPaint(PaintEventArgs e)
    {
        using var brush = new SolidBrush(_hover ? Design.Panel2 : BackColor);
        e.Graphics.FillRectangle(brush, ClientRectangle);
        TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, ForeColor,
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
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor |
                 ControlStyles.Selectable, true);
        BackColor = Color.Transparent;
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
        Font = Design.Ui(10);

        _text.Location = new Point(7, 3);
        _text.BorderStyle = BorderStyle.None;
        _text.BackColor = Design.Bg;
        _text.ForeColor = Design.Text;
        _text.Font = Font;
        _text.Width = 60;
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

        Size = new Size(100, 32);
    }

    public override bool Focused => base.Focused || _text.Focused;

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (_up is null || _down is null) return;
        _text.Location = new Point(7, 3);
        _text.Width = Math.Max(20, Width - 32);
        _text.Height = Math.Max(18, Height - 6);
        _up.Location = new Point(Width - 22, 1);
        _up.Size = new Size(20, Math.Max(8, Height / 2 - 1));
        _down.Location = new Point(Width - 22, Height / 2);
        _down.Size = new Size(20, Math.Max(8, Height - Height / 2 - 1));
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

    protected override void OnPaintBackground(PaintEventArgs e) { }

    protected override void OnPaint(PaintEventArgs e)
    {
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
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaintBackground(PaintEventArgs e) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (_hover && Enabled)
            {
                using var hover = new SolidBrush(Design.Panel2);
                e.Graphics.FillRectangle(hover, ClientRectangle);
            }

            var cx = Width / 2;
            var cy = Height / 2;
            var dir = _up ? -1 : 1;
            var fore = !Enabled ? Design.Faint : _hover ? Design.Accent2 : Design.Muted;
            using var pen = new Pen(fore, 2);
            e.Graphics.DrawLines(pen, new[]
            {
                new Point(cx - 4, cy + dir * 1),
                new Point(cx, cy - dir * 3),
                new Point(cx + 4, cy + dir * 1),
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

    public string SelectedText => _selected >= 0 && _selected < _items.Count ? _items[_selected] : "";

    public event EventHandler? SelectedIndexChanged;

    public DarkCombo()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable, true);
        BackColor = Design.Bg;
        ForeColor = Design.Text;
        Font = Design.Ui(10);
        Size = new Size(190, 32);
        Cursor = Cursors.Hand;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (_popup is not null)
        {
            _suppressClick = true;
            ClosePopup();
        }
        base.OnMouseDown(e);
    }

    protected override void OnClick(EventArgs e)
    {
        if (!Enabled) return;
        if (_suppressClick || Environment.TickCount64 - _lastPopupCloseTick < 250)
        {
            _suppressClick = false;
            base.OnClick(e);
            return;
        }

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
                if (_popup is not null) ClosePopup();
                else OnClick(EventArgs.Empty);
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
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using var path = UiShapes.RoundedRect(rect, Design.RadiusSm);
        using var brush = new SolidBrush(Design.Bg);
        e.Graphics.FillPath(brush, path);
        using var pen = new Pen(_popup is not null ? Design.Accent : Enabled ? Design.Border : Design.Faint);
        e.Graphics.DrawPath(pen, path);

        TextRenderer.DrawText(e.Graphics, SelectedText, Font,
            new Rectangle(9, 0, Math.Max(1, Width - 34), Height),
            Enabled ? ForeColor : Design.Faint,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

        var cx = Width - 18;
        var cy = Height / 2;
        var arrowColor = Enabled ? Design.Muted : Design.Faint;
        using var arrow = new Pen(arrowColor, 2);
        e.Graphics.DrawLines(arrow, new[]
        {
            new Point(cx - 4, cy - 1),
            new Point(cx, cy + 3),
            new Point(cx + 4, cy - 1),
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
        private const int RowHeight = 30;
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
            Location = owner.PointToScreen(new Point(0, owner.Height + 3));
            Size = new Size(owner.Width, Math.Max(RowHeight, owner.Items.Count * RowHeight) + 10);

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
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var path = UiShapes.RoundedRect(new Rectangle(0, 0, Width - 1, Height - 1), Design.RadiusSm);
            using var brush = new SolidBrush(Design.Panel);
            e.Graphics.FillPath(brush, path);
            using var pen = new Pen(Design.Border);
            e.Graphics.DrawPath(pen, path);

            for (var i = 0; i < _owner.Items.Count; i++)
            {
                var row = new Rectangle(5, 5 + i * RowHeight, Width - 11, RowHeight - 2);
                if (i == _owner.SelectedIndex || i == _hover)
                {
                    var color = i == _owner.SelectedIndex ? Design.Panel3 : Design.Panel2;
                    using var selected = new SolidBrush(color);
                    using var selectedPath = UiShapes.RoundedRect(row, 7);
                    e.Graphics.FillPath(selected, selectedPath);
                }
                TextRenderer.DrawText(e.Graphics, _owner.Items[i], _owner.Font, row,
                    i == _owner.SelectedIndex ? Design.TextStrong : Design.Muted,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding);
                if (i < _owner.Items.Count - 1)
                {
                    using var line = new Pen(Color.FromArgb(18, 255, 255, 255));
                    e.Graphics.DrawLine(line, row.X + 6, row.Bottom, row.Right - 6, row.Bottom);
                }
            }
        }

        private void List_MouseMove(object? sender, MouseEventArgs e)
        {
            var index = (e.Y - 5) / RowHeight;
            if (index < 0 || index >= _owner.Items.Count) index = -1;
            if (index == _hover) return;
            _hover = index;
            _list.Invalidate();
        }

        private void List_MouseDown(object? sender, MouseEventArgs e)
        {
            var index = (e.Y - 5) / RowHeight;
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
