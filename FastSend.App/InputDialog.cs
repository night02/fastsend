namespace FastSend.App;

/// <summary>Diálogo de texto curto, no tema escuro, para apelidos locais.</summary>
internal sealed class InputDialog : Form
{
    private readonly DarkInput _input;

    private InputDialog(string prompt, string title, string current)
    {
        Text = title;
        ClientSize = new Size(470, 182);
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        BackColor = Design.Panel;
        ForeColor = Design.Text;

        Controls.Add(new Label
        {
            Text = prompt,
            Font = Design.Ui(10.5f),
            ForeColor = Design.Text,
            BackColor = Design.Panel,
            Location = new Point(24, 22),
            Size = new Size(422, 34),
        });

        _input = new DarkInput
        {
            Location = new Point(24, 64),
            Size = new Size(422, 42),
            Text = current,
            Cue = "Apelido (máximo 24 caracteres)",
        };
        _input.MaxLength = 24;
        Controls.Add(_input);

        var save = new RoundedButton
        {
            Text = "Salvar",
            Location = new Point(276, 124),
            Size = new Size(170, 38),
            Primary = true,
            DialogResult = DialogResult.OK,
            Enabled = !string.IsNullOrWhiteSpace(current),
        };
        save.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(_input.Text)) DialogResult = DialogResult.None;
        };
        Controls.Add(save);
        AcceptButton = save;

        var cancel = new RoundedButton
        {
            Text = "Cancelar",
            Location = new Point(90, 124),
            Size = new Size(170, 38),
            DialogResult = DialogResult.Cancel,
        };
        Controls.Add(cancel);
        CancelButton = cancel;
    }

    public string Value => _input.Text.Trim();

    public static string? Show(string prompt, string title, string current, IWin32Window? owner = null)
    {
        using var dialog = new InputDialog(prompt, title, current);
        var result = owner is null ? dialog.ShowDialog() : dialog.ShowDialog(owner);
        return result == DialogResult.OK ? dialog.Value : null;
    }
}
