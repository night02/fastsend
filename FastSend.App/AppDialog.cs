namespace FastSend.App;

/// <summary>
/// Caixa de diálogo própria, no mesmo tema do restante do app. A MessageBox
/// nativa herda o tema claro do Windows e quebra a interface escura.
/// </summary>
internal sealed class AppDialog : Form
{
    private AppDialog(string text, string title, MessageBoxButtons buttons, MessageBoxIcon icon)
    {
        Text = title;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        FormBorderStyle = FormBorderStyle.None;
        ClientSize = new Size(480, 210);
        BackColor = Design.Panel;
        ForeColor = Design.Text;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

        var bar = new Panel { Dock = DockStyle.Top, Height = 44, BackColor = Design.BgSoft };
        bar.Controls.Add(new Label
        {
            Text = title,
            Font = Design.Ui(10.5f, FontStyle.Bold),
            ForeColor = Design.TextStrong,
            Location = new Point(18, 12),
            Size = new Size(400, 22),
        });
        var close = new WindowButton
        {
            Text = "×",
            Dock = DockStyle.Right,
            Width = 44,
            ForeColor = Design.Danger,
            BackColor = Design.BgSoft,
        };
        close.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };
        close.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
                Close();
            }
        };
        bar.Controls.Add(close);
        Controls.Add(bar);

        var (mark, color) = icon switch
        {
            MessageBoxIcon.Error => ("!", Design.Danger),
            MessageBoxIcon.Warning => ("!", Design.Warn),
            MessageBoxIcon.Question => ("?", Design.Accent2),
            MessageBoxIcon.Information => ("i", Design.Accent2),
            _ => ("•", Design.Accent),
        };
        Controls.Add(new Label
        {
            Text = mark,
            Font = Design.Ui(22, FontStyle.Bold),
            ForeColor = color,
            Location = new Point(22, 64),
            Size = new Size(32, 34),
            TextAlign = ContentAlignment.MiddleCenter,
        });

        Controls.Add(new Label
        {
            Text = text,
            Font = Design.Ui(10.5f),
            ForeColor = Design.Text,
            Location = new Point(66, 62),
            Size = new Size(390, 88),
        });

        var (negative, positive, includeCancel) = buttons switch
        {
            MessageBoxButtons.YesNo => ("Não", "Sim", false),
            MessageBoxButtons.YesNoCancel => ("Não", "Sim", true),
            MessageBoxButtons.OKCancel => ("Cancelar", "OK", false),
            _ => ("", "OK", false),
        };

        RoundedButton? cancel = null;
        if (includeCancel)
        {
            cancel = AddButton("Cancelar", 170, DialogResult.Cancel, false);
        }
        if (negative.Length > 0)
        {
            var negativeButton = AddButton(negative, 270, DialogResult.No, false);
            if (negative == "Cancelar") cancel = negativeButton;
        }
        var accept = AddButton(positive, 370, DialogResult.OK, true);
        AcceptButton = accept;
        CancelButton = cancel;
        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
                Close();
            }
        };
    }

    private RoundedButton AddButton(string text, int x, DialogResult result, bool primary)
    {
        var button = new RoundedButton
        {
            Text = text,
            Location = new Point(x, 160),
            Size = new Size(90, 34),
            Primary = primary,
            DialogResult = result,
        };
        Controls.Add(button);
        return button;
    }

    protected override void OnPaintBackground(PaintEventArgs e) { }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width <= 0 || Height <= 0) return;
        using var canvas = new SolidBrush(Design.Bg);
        e.Graphics.FillRectangle(canvas, ClientRectangle);
        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using var path = UiShapes.RoundedRect(rect, Design.Radius);
        using var brush = new SolidBrush(Design.Panel);
        e.Graphics.FillPath(brush, path);
        using var pen = new Pen(Design.Border);
        e.Graphics.DrawPath(pen, path);
    }

    public static DialogResult Show(
        string text,
        string title = "FastSend",
        MessageBoxButtons buttons = MessageBoxButtons.OK,
        MessageBoxIcon icon = MessageBoxIcon.None,
        IWin32Window? owner = null)
    {
        using var dialog = new AppDialog(text, title, buttons, icon);
        return owner is null ? dialog.ShowDialog() : dialog.ShowDialog(owner);
    }
}
