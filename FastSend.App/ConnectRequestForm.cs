namespace FastSend.App;

internal sealed class ConnectRequestForm : Form
{
    private readonly TextBox _destination = new();
    private readonly System.Windows.Forms.Timer _timer;

    public string Destination => _destination.Text.Trim();

    public ConnectDecision Decision { get; private set; } = new(false, "", "Pedido recusado.");

    public ConnectRequestForm(LocalProfile peer, string sourceName)
    {
        Text = "Pedido de conexão";
        Size = new Size(540, 306);
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        TopMost = true;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = false;
        MaximizeBox = false;
        BackColor = Design.Panel;
        ForeColor = Design.Text;

        Controls.Add(new AvatarCircle
        {
            Location = new Point(24, 24),
            BackColor = Design.ColorFromHex(peer.AvatarColor),
            Text = Initials(peer.Nickname),
        });
        Controls.Add(new Label
        {
            Text = peer.Nickname,
            Font = Design.Ui(14, FontStyle.Bold),
            ForeColor = Design.TextStrong,
            Location = new Point(82, 22),
            Size = new Size(420, 24),
        });
        Controls.Add(new Label
        {
            Text = "quer enviar arquivos para o seu PC.",
            Font = Design.Ui(11),
            ForeColor = Design.Muted,
            Location = new Point(82, 50),
            Size = new Size(420, 22),
        });
        Controls.Add(new Label
        {
            Text = "Arquivo/Pasta: " + (string.IsNullOrWhiteSpace(sourceName) ? "—" : sourceName),
            Font = Design.Ui(9.5f),
            ForeColor = Design.Accent2,
            Location = new Point(24, 86),
            Size = new Size(490, 22),
        });

        Controls.Add(new Label
        {
            Text = "SALVAR EM",
            Font = Design.Ui(9, FontStyle.Bold),
            ForeColor = Design.Faint,
            Location = new Point(24, 122),
            Size = new Size(120, 18),
        });

        _destination.Location = new Point(24, 144);
        _destination.Size = new Size(380, 34);
        _destination.BackColor = Design.Bg;
        _destination.ForeColor = Design.Text;
        _destination.BorderStyle = BorderStyle.FixedSingle;
        _destination.Font = Design.Ui(10);
        _destination.ReadOnly = true;
        _destination.Text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "FastSend");
        Controls.Add(_destination);

        var pick = new RoundedButton
        {
            Text = "Escolher",
            Location = new Point(414, 144),
            Size = new Size(100, 34),
        };
        pick.Click += (_, _) =>
        {
            using var dialog = new FolderPickerForm("Onde salvar os arquivos recebidos", _destination.Text);
            if (dialog.ShowDialog(this) == DialogResult.OK) _destination.Text = dialog.SelectedPath;
        };
        Controls.Add(pick);

        var note = new DesignPanel
        {
            Location = new Point(24, 190),
            Size = new Size(490, 36),
            Radius = 10,
            BackColor = Design.Bg,
        };
        note.Controls.Add(new Label
        {
            Text = "O download só começa se você aceitar. Nenhum arquivo é lido sem autorização.",
            Font = Design.Ui(9),
            ForeColor = Design.Faint,
            Location = new Point(12, 9),
            Size = new Size(466, 18),
        });
        Controls.Add(note);

        var deny = new RoundedButton
        {
            Text = "Recusar",
            Location = new Point(306, 240),
            Size = new Size(100, 38),
            DialogResult = DialogResult.Cancel,
        };
        var accept = new RoundedButton
        {
            Text = "Aceitar e receber",
            Location = new Point(416, 240),
            Size = new Size(100, 38),
            Primary = true,
        };
        accept.Click += (_, _) =>
        {
            if (!Directory.Exists(Destination))
            {
                MessageBox.Show("Escolha uma pasta de destino válida.", "FastSend", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                DialogResult = DialogResult.None;
                return;
            }
            Decision = new ConnectDecision(true, Destination, "");
            DialogResult = DialogResult.OK;
            Close();
        };
        Controls.Add(deny);
        Controls.Add(accept);
        CancelButton = deny;

        _timer = new System.Windows.Forms.Timer { Interval = 120_000 };
        _timer.Tick += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };
        _timer.Start();
        FormClosed += (_, _) => _timer.Dispose();
    }

    private static string Initials(string name)
    {
        var parts = (name ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var text = string.Concat(parts.Take(2).Select(p => char.ToUpperInvariant(p[0])));
        return string.IsNullOrEmpty(text) ? "FS" : text;
    }
}
