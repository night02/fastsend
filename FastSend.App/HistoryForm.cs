using System.Diagnostics;

namespace FastSend.App;

/// <summary>Histórico completo deste PC (os 30 registros salvos).</summary>
internal sealed class HistoryForm : Form
{
    private readonly LocalSettings _settings;
    private readonly List<TransferHistoryItem> _visible = new();
    private readonly DarkInput _search;
    private readonly ListBox _list;
    private readonly Label _count;

    public HistoryForm(LocalSettings settings)
    {
        _settings = settings;
        Text = "Histórico de transferências";
        ClientSize = new Size(900, 560);
        MinimumSize = new Size(760, 480);
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        BackColor = Design.Bg;
        ForeColor = Design.Text;

        Controls.Add(new Label
        {
            Text = "HISTÓRICO COMPLETO · SOMENTE NESTE PC",
            Font = Design.Ui(10, FontStyle.Bold),
            ForeColor = Design.Accent,
            BackColor = Design.Bg,
            Location = new Point(24, 20),
            Size = new Size(500, 22),
        });

        _search = new DarkInput
        {
            Location = new Point(24, 52),
            Size = new Size(620, 40),
            Cue = "Buscar por nome, data, tamanho ou status",
        };
        _search.TextChanged += (_, _) => ApplyFilter();
        Controls.Add(_search);

        _count = new Label
        {
            Text = "",
            Font = Design.Ui(9.5f),
            ForeColor = Design.Muted,
            BackColor = Design.Bg,
            Location = new Point(660, 58),
            Size = new Size(216, 28),
            TextAlign = ContentAlignment.MiddleRight,
        };
        Controls.Add(_count);

        _list = new ListBox
        {
            Location = new Point(24, 104),
            Size = new Size(852, 380),
            DrawMode = DrawMode.OwnerDrawFixed,
            ItemHeight = 52,
            IntegralHeight = false,
            BorderStyle = BorderStyle.None,
            BackColor = Design.Bg,
            ForeColor = Design.Text,
            Font = Design.Ui(10),
        };
        _list.DrawItem += List_DrawItem;
        _list.DoubleClick += (_, _) => OpenFolder();
        Controls.Add(_list);

        var open = new RoundedButton
        {
            Text = "Abrir pasta",
            Location = new Point(24, 504),
            Size = new Size(170, 36),
        };
        open.Click += (_, _) => OpenFolder();
        Controls.Add(open);

        var clear = new RoundedButton
        {
            Text = "Limpar histórico",
            Location = new Point(208, 504),
            Size = new Size(190, 36),
        };
        clear.Click += (_, _) =>
        {
            if (AppDialog.Show("Apagar todos os registros de transferência deste PC?", "FastSend",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question, this) != DialogResult.Yes) return;
            _settings.ClearHistory();
            ApplyFilter();
        };
        Controls.Add(clear);

        var close = new RoundedButton
        {
            Text = "Fechar",
            Location = new Point(706, 504),
            Size = new Size(170, 36),
            Primary = true,
            DialogResult = DialogResult.OK,
        };
        Controls.Add(close);
        AcceptButton = close;
        CancelButton = close;

        ApplyFilter();
    }

    private void ApplyFilter()
    {
        var query = _search.Text.Trim();
        _visible.Clear();
        _visible.AddRange(_settings.History.Where(h =>
            query.Length == 0 ||
            h.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            h.At.ToString("dd/MM/yyyy HH:mm").Contains(query, StringComparison.OrdinalIgnoreCase) ||
            FormatBytes(h.Bytes).Contains(query, StringComparison.OrdinalIgnoreCase) ||
            (h.Success ? "concluído sucesso" : "falha erro").Contains(query, StringComparison.OrdinalIgnoreCase)));

        _list.BeginUpdate();
        _list.Items.Clear();
        _list.Items.AddRange(_visible.Cast<object>().ToArray());
        if (_list.Items.Count > 0) _list.SelectedIndex = 0;
        _list.EndUpdate();
        _count.Text = $"{_visible.Count} de {_settings.History.Count} registro(s)";
    }

    private void List_DrawItem(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _visible.Count) return;
        var item = _visible[e.Index];
        e.DrawBackground();
        var g = e.Graphics;
        var row = new Rectangle(e.Bounds.X + 3, e.Bounds.Y + 2, e.Bounds.Width - 6, e.Bounds.Height - 4);

        if ((e.State & DrawItemState.Selected) != 0)
        {
            using var selected = new SolidBrush(Design.Panel2);
            g.FillRectangle(selected, row);
        }

        var color = item.Success ? Design.Success : Design.Danger;
        var arrow = item.Direction == "envio" ? "↑" : "↓";
        TextRenderer.DrawText(g, arrow, Design.Ui(14, FontStyle.Bold),
            new Rectangle(row.X + 10, row.Y + 8, 28, 34), color,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        TextRenderer.DrawText(g, item.Name, Design.Ui(11, FontStyle.Bold),
            new Rectangle(row.X + 46, row.Y + 5, row.Width - 250, 22), Design.TextStrong,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding);
        var detail = $"{item.At:dd/MM/yyyy HH:mm}  ·  {FormatBytes(item.Bytes)}  ·  {(item.Success ? "concluído" : "falhou")}" +
                     (string.IsNullOrWhiteSpace(item.Duration) ? "" : $"  ·  {item.Duration}") +
                     (string.IsNullOrWhiteSpace(item.AvgSpeed) ? "" : $"  ·  {item.AvgSpeed}") +
                     (string.IsNullOrWhiteSpace(item.StatusDetail) ? "" : $"  ·  {item.StatusDetail}");
        TextRenderer.DrawText(g, detail,
            Design.Ui(9.5f), new Rectangle(row.X + 46, row.Y + 28, row.Width - 250, 18), Design.Muted,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
    }

    private void OpenFolder()
    {
        if (_list.SelectedIndex < 0 || _list.SelectedIndex >= _visible.Count) return;
        var path = _visible[_list.SelectedIndex].Path;
        if (string.IsNullOrWhiteSpace(path) || (!Directory.Exists(path) && !File.Exists(path)))
        {
            AppDialog.Show("Este registro não tem uma pasta disponível neste PC.", "FastSend",
                MessageBoxButtons.OK, MessageBoxIcon.Information, this);
            return;
        }

        try
        {
            var select = File.Exists(path);
            var args = select ? $"/select,\"{path}\"" : $"\"{path}\"";
            Process.Start(new ProcessStartInfo("explorer.exe", args) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            AppLog.Error(ex, "history-open");
        }
    }

    private static string FormatBytes(long bytes)
    {
        double value = Math.Max(0, bytes);
        string[] units = { "B", "KB", "MB", "GB", "TB" };
        var i = 0;
        while (value >= 1024 && i < units.Length - 1) { value /= 1024; i++; }
        return $"{value:0.0} {units[i]}";
    }
}
