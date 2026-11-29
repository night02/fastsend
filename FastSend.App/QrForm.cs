using QRCoder;

namespace FastSend.App;

internal sealed class QrForm : Form
{
    private readonly PictureBox _qr = new();

    public QrForm(string code, string title)
    {
        Text = title;
        Size = new Size(470, 570);
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = false;
        MaximizeBox = false;
        BackColor = Design.Panel;
        ForeColor = Design.Text;

        Controls.Add(new Label
        {
            Text = "Escaneie ou mande o código para a outra pessoa.",
            Font = Design.Ui(10),
            ForeColor = Design.Muted,
            Location = new Point(24, 20),
            Size = new Size(420, 22),
        });

        _qr.Location = new Point(63, 54);
        _qr.Size = new Size(330, 330);
        _qr.BackColor = Color.White;
        _qr.SizeMode = PictureBoxSizeMode.Zoom;
        Controls.Add(_qr);

        var codeBox = new DarkInput
        {
            Location = new Point(24, 404),
            Size = new Size(412, 66),
            BackColor = Design.Bg,
            ForeColor = Design.Text,
            Font = Design.Mono(10.5f),
            TextAlign = HorizontalAlignment.Center,
            Multiline = true,
            ReadOnly = true,
            Text = code,
        };
        Controls.Add(codeBox);

        var copy = new RoundedButton
        {
            Text = "Copiar código",
            Location = new Point(24, 486),
            Size = new Size(200, 38),
            Primary = true,
        };
        copy.Click += (_, _) =>
        {
            try { Clipboard.SetText(code); } catch (Exception ex) { AppLog.Error(ex, "qr-copy"); }
        };
        Controls.Add(copy);

        var close = new RoundedButton
        {
            Text = "Fechar",
            Location = new Point(236, 486),
            Size = new Size(200, 38),
            DialogResult = DialogResult.OK,
        };
        Controls.Add(close);
        AcceptButton = close;

        try
        {
            var generator = new QRCodeGenerator();
            var data = generator.CreateQrCode(code, QRCodeGenerator.ECCLevel.Q);
            var qr = new QRCode(data);
            _qr.Image = qr.GetGraphic(6, Color.FromArgb(11, 16, 24), Color.White, true);
        }
        catch (Exception ex)
        {
            AppLog.Error(ex, "qr-render");
            Controls.Add(new Label
            {
                Text = "Não foi possível desenhar o QR. Use o código acima.",
                Font = Design.Ui(9),
                ForeColor = Design.Warn,
                Location = new Point(63, 190),
                Size = new Size(330, 40),
            });
        }

        FormClosed += (_, _) => _qr.Image?.Dispose();
    }
}
