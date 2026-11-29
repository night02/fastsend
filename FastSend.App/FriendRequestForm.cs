namespace FastSend.App;

internal sealed class FriendRequestForm : Form
{
    private readonly System.Windows.Forms.Timer _timer;

    public FriendRequestForm(LocalProfile peer, int pendingCount = 0)
    {
        Text = "Pedido de amizade";
        Size = new Size(470, 246);
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        TopMost = true;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = false;
        MaximizeBox = false;
        BackColor = Design.Panel;
        ForeColor = Design.Text;

        var avatar = new AvatarCircle
        {
            Location = new Point(24, 28),
            BackColor = Design.ColorFromHex(peer.AvatarColor),
            Text = Initials(peer.Nickname),
        };
        Controls.Add(avatar);

        Controls.Add(new Label
        {
            Text = peer.Nickname,
            Font = Design.Ui(14, FontStyle.Bold),
            ForeColor = Design.TextStrong,
            Location = new Point(82, 26),
            Size = new Size(350, 24),
        });
        Controls.Add(new Label
        {
            Text = "quer te adicionar como amigo.",
            Font = Design.Ui(11),
            ForeColor = Design.Muted,
            Location = new Point(82, 54),
            Size = new Size(350, 22),
        });
        Controls.Add(new Label
        {
            Text = ProfileStore.ShortId(peer.Id),
            Font = Design.Mono(9),
            ForeColor = Design.Accent2,
            Location = new Point(82, 80),
            Size = new Size(350, 20),
        });

        var note = new DesignPanel
        {
            Location = new Point(24, 112),
            Size = new Size(420, 42),
            Radius = 10,
            BackColor = Design.Bg,
        };
        note.Controls.Add(new Label
        {
            Text = pendingCount > 0
                ? $"Você tem {pendingCount} pedido(s) pendente(s) de resposta. Nada é enviado sem sua autorização."
                : "Nada é enviado sem sua autorização. A conexão é direta, sem servidor.",
            Font = Design.Ui(9.5f),
            ForeColor = Design.Faint,
            Location = new Point(12, 6),
            Size = new Size(396, 32),
        });
        Controls.Add(note);

        var deny = new RoundedButton
        {
            Text = "Recusar",
            Location = new Point(244, 168),
            Size = new Size(94, 38),
            DialogResult = DialogResult.Cancel,
        };
        var accept = new RoundedButton
        {
            Text = "Aceitar",
            Location = new Point(350, 168),
            Size = new Size(94, 38),
            Primary = true,
            DialogResult = DialogResult.OK,
        };
        Controls.Add(deny);
        Controls.Add(accept);
        AcceptButton = accept;
        CancelButton = deny;

        _timer = new System.Windows.Forms.Timer { Interval = 90_000 };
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
