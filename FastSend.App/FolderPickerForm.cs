namespace FastSend.App;

/// <summary>
/// Seletor de pastas próprio, no mesmo design do app. Evita o
/// FolderBrowserDialog nativo, que travava a thread da UI nesta máquina.
/// </summary>
internal sealed class FolderPickerForm : Form
{
    private readonly TreeView _tree = new();
    private readonly DarkInput _path = new();

    public string SelectedPath => _path.Text.Trim();

    public FolderPickerForm(string title, string initialPath = "")
    {
        Text = title;
        Size = new Size(760, 540);
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = false;
        MaximizeBox = false;
        BackColor = Design.Panel;
        ForeColor = Design.Text;

        Controls.Add(new Label
        {
            Text = "CAMINHO",
            Font = Design.Ui(9, FontStyle.Bold),
            ForeColor = Design.Accent2,
            Location = new Point(20, 20),
            Size = new Size(100, 18),
        });

        _path.Location = new Point(20, 42);
        _path.Size = new Size(510, Design.FieldHeight);
        _path.BackColor = Design.Bg;
        _path.ForeColor = Design.Text;
        _path.Font = Design.Ui(Design.FieldFontSize);
        _path.Text = initialPath;
        Controls.Add(_path);

        Controls.Add(MakeButton("OK", 545, 42, 85, Design.FieldHeight, true));
        Controls.Add(MakeButton("Cancelar", 640, 42, 90, Design.FieldHeight));

        _tree.Location = new Point(20, 100);
        _tree.Size = new Size(710, 376);
        _tree.BackColor = Design.Bg;
        _tree.ForeColor = Design.Text;
        _tree.BorderStyle = BorderStyle.FixedSingle;
        _tree.HideSelection = false;
        _tree.BeforeExpand += TreeBeforeExpand;
        _tree.NodeMouseClick += (_, e) =>
        {
            if (e.Node?.Tag is string fullPath) _path.Text = fullPath;
        };
        Controls.Add(_tree);

        Controls.Add(new Label
        {
            Text = "Dica: você também pode digitar o caminho completo acima.",
            Font = Design.Ui(9),
            ForeColor = Design.Faint,
            Location = new Point(20, 490),
            Size = new Size(700, 22),
        });

        LoadDrives();
    }

    private void LoadDrives()
    {
        try
        {
            foreach (var drive in Environment.GetLogicalDrives())
            {
                var node = new TreeNode(drive) { Tag = drive };
                node.Nodes.Add(new TreeNode("..."));
                _tree.Nodes.Add(node);
            }
        }
        catch (Exception ex)
        {
            LogError(ex);
        }
    }

    private static void TreeBeforeExpand(object? sender, TreeViewCancelEventArgs e)
    {
        var node = e.Node;
        if (node?.Tag is not string fullPath) return;

        node.Nodes.Clear();
        try
        {
            foreach (var dir in Directory.GetDirectories(fullPath).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
            {
                var name = Path.GetFileName(dir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                var child = new TreeNode(name) { Tag = dir };
                child.Nodes.Add(new TreeNode("..."));
                node.Nodes.Add(child);
            }
        }
        catch (Exception ex)
        {
            LogError(ex);
        }
    }

    private static Button MakeButton(string text, int x, int y, int w, int h, bool primary = false)
    {
        var button = new RoundedButton
        {
            Text = text,
            Location = new Point(x, y),
            Size = new Size(w, h),
            Radius = Design.RadiusSm,
            Primary = primary,
            Font = Design.Ui(9.5f, FontStyle.Bold),
            Cursor = Cursors.Hand,
            DialogResult = primary ? DialogResult.OK : DialogResult.Cancel,
        };

        if (primary)
        {
            button.Click += (_, _) =>
            {
                var form = (FolderPickerForm)button.FindForm()!;
                if (!Directory.Exists(form.SelectedPath))
                {
                    AppDialog.Show("Pasta não encontrada.", "FastSend", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    button.DialogResult = DialogResult.None;
                }
            };
        }

        return button;
    }

    private static void LogError(Exception ex)
    {
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "fastsend-error.log");
            File.AppendAllText(path, $"{DateTime.Now:o} | {ex.GetType().Name}: {ex.Message}\n---\n");
        }
        catch
        {
            // ignore
        }
    }
}
