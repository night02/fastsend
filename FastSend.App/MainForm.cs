using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace FastSend.App;

internal sealed class MainForm : Form
{
    private Sender? _sender;
    private bool _busy;
    private UpdateInfo? _pendingUpdate;
    private bool _updating;

    private readonly StatusChip _chipStatus;
    private readonly StatusChip _chipUpdate;

    private readonly NavButton _navSend;
    private readonly NavButton _navRecv;
    private readonly NavButton _navUpdate;

    private readonly DesignPanel _sendCard;
    private readonly DesignPanel _codeCard;
    private readonly DesignPanel _recvCard;
    private readonly DesignPanel _updateCard;
    private readonly DesignPanel _progressCard;

    private readonly TextBox _source;
    private readonly NumericUpDown _port;
    private readonly NumericUpDown _chunk;
    private readonly ComboBox _profile;
    private readonly Label _hint;
    private readonly Button _create;
    private readonly TextBox _code;
    private readonly Button _copyCode;

    private readonly TextBox _recvCode;
    private readonly TextBox _dest;
    private readonly NumericUpDown _workers;
    private readonly ComboBox _recvProfile;
    private readonly CheckBox _force;
    private readonly Button _download;

    private readonly Label _updateVersion;
    private readonly Label _updateStatus;
    private readonly TextBox _notes;
    private readonly Button _checkUpdate;
    private readonly Button _installUpdate;

    private readonly MeterHost _progressTrack;
    private readonly GradientPanel _progressFill;
    private readonly Label _file;
    private readonly Label _percent;
    private readonly Label _done;
    private readonly Label _speed;
    private readonly Label _eta;
    private readonly Label _conns;
    private readonly Label _status;

    public MainForm()
    {
        Text = "FastSend";
        Size = new Size(1120, 760);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.None;
        BackColor = Design.Bg;
        ForeColor = Design.Text;
        DoubleBuffered = true;

        // ---------- Barra de título ----------
        var top = new Panel { Dock = DockStyle.Top, Height = 52, BackColor = Design.BgSoft };
        top.Controls.Add(new BrandMark { Location = new Point(18, 8) });
        top.Controls.Add(new Label
        {
            Text = "FAST",
            Font = Design.Ui(14, FontStyle.Bold),
            ForeColor = Design.TextStrong,
            Location = new Point(66, 12),
            Size = new Size(48, 28),
        });
        top.Controls.Add(new Label
        {
            Text = "SEND",
            Font = Design.Ui(14, FontStyle.Bold),
            ForeColor = Design.Accent2,
            Location = new Point(112, 12),
            Size = new Size(56, 28),
        });
        top.Controls.Add(new StatusChip
        {
            Text = "v" + UpdateService.CurrentVersion,
            Location = new Point(178, 13),
            Size = new Size(78, 26),
            DotColor = Design.Accent,
        });
        top.Controls.Add(new Label
        {
            Text = "convite 1:1 · criptografado · usa o seu upload",
            Font = Design.Ui(9.5f),
            ForeColor = Design.Muted,
            Location = new Point(272, 17),
            Size = new Size(520, 20),
        });

        var minimize = MakeWindowButton("—", 1020);
        minimize.Click += (_, _) => WindowState = FormWindowState.Minimized;
        var close = MakeWindowButton("×", 1066);
        close.ForeColor = Design.Danger;
        close.Click += (_, _) => Close();
        top.Controls.Add(minimize);
        top.Controls.Add(close);
        top.MouseDown += Top_MouseDown;
        Controls.Add(top);

        // ---------- Sidebar ----------
        var sidebar = new SidebarHost { Location = new Point(0, 52), Size = new Size(240, 708) };
        sidebar.Controls.Add(MakeSection("TRANSFERÊNCIA", 26));
        _navSend = MakeNav("Enviar", 52, true);
        _navRecv = MakeNav("Receber", 100, false);
        _navUpdate = MakeNav("Atualizações", 166, false);
        _navSend.Click += (_, _) => ShowSection(0);
        _navRecv.Click += (_, _) => ShowSection(1);
        _navUpdate.Click += (_, _) => ShowSection(2);
        sidebar.Controls.Add(_navSend);
        sidebar.Controls.Add(_navRecv);
        sidebar.Controls.Add(MakeSection("SISTEMA", 142));
        sidebar.Controls.Add(_navUpdate);

        var badge = new DesignPanel
        {
            Location = new Point(18, 560),
            Size = new Size(204, 118),
            Radius = 12,
            BackColor = Design.Panel,
        };
        badge.Controls.Add(new Label
        {
            Text = "●  100% local",
            Font = Design.Ui(10, FontStyle.Bold),
            ForeColor = Design.Success,
            Location = new Point(14, 12),
            Size = new Size(180, 22),
        });
        badge.Controls.Add(new Label
        {
            Text = "Sem servidor, sem nuvem.\nConexão direta 1:1.",
            Font = Design.Ui(9.5f),
            ForeColor = Design.Muted,
            Location = new Point(14, 40),
            Size = new Size(180, 40),
        });
        badge.Controls.Add(new Label
        {
            Text = "Use apenas arquivos seus\nou licenciados.",
            Font = Design.Ui(9),
            ForeColor = Design.Faint,
            Location = new Point(14, 82),
            Size = new Size(180, 30),
        });
        sidebar.Controls.Add(badge);
        Controls.Add(sidebar);

        // ---------- Conteúdo ----------
        var content = new ContentHost { Location = new Point(240, 52), Size = new Size(880, 708) };
        Controls.Add(content);

        content.Controls.Add(MakeEyebrow("TRANSFERÊNCIA DE ARQUIVOS", 28, 24));
        content.Controls.Add(MakeHeading("Compartilhe sua pasta", 28, 44));
        content.Controls.Add(new Label
        {
            Text = "Gere um convite e deixe a outra pessoa baixar usando o seu upload.",
            Font = Design.Ui(11),
            ForeColor = Design.Muted,
            Location = new Point(28, 78),
            Size = new Size(560, 22),
        });

        _chipStatus = new StatusChip
        {
            Text = "Pronto",
            Location = new Point(610, 26),
            Size = new Size(112, 28),
            DotColor = Design.Success,
        };
        _chipUpdate = new StatusChip
        {
            Text = "Atualizado",
            Location = new Point(730, 26),
            Size = new Size(122, 28),
            DotColor = Design.Accent2,
        };
        _chipUpdate.Click += ChipUpdate_Click;
        content.Controls.Add(_chipStatus);
        content.Controls.Add(_chipUpdate);

        // Envio
        _sendCard = MakeCard(28, 118, 824, 250);
        _sendCard.Controls.Add(MakeCardHead("Pasta ou arquivo para enviar", "O host é quem está com o arquivo."));
        _source = MakeInput(20, 66, 520, 34);
        _source.ReadOnly = true;
        _sendCard.Controls.Add(_source);

        var pickFolder = MakeButton("Escolher pasta", 550, 66, 120, 34);
        pickFolder.Click += PickFolder_Click;
        _sendCard.Controls.Add(pickFolder);
        var pickFile = MakeButton("Escolher arquivo", 678, 66, 126, 34);
        pickFile.Click += PickFile_Click;
        _sendCard.Controls.Add(pickFile);

        _sendCard.Controls.Add(MakeFieldLabel("Porta", 20, 116));
        _port = MakeNumber(20, 140, 100, 32, 7777, 1024, 65535);
        _sendCard.Controls.Add(_port);

        _sendCard.Controls.Add(MakeFieldLabel("Chunk", 140, 116));
        _chunk = MakeNumber(140, 140, 100, 32, 32, 1, 255);
        _sendCard.Controls.Add(_chunk);

        _sendCard.Controls.Add(MakeFieldLabel("Perfil de conexão", 260, 116));
        _profile = MakeCombo(260, 140, 190, 32);
        _profile.Items.AddRange(new object[] { "LAN / Gigabit", "500 Mbps (recomendado)", "Internet instável" });
        _sendCard.Controls.Add(_profile);

        _hint = new Label
        {
            Text = "500 Mbps: ~56 min para 209 GB",
            Font = Design.Ui(9.5f),
            ForeColor = Design.Accent2,
            Location = new Point(470, 146),
            Size = new Size(200, 26),
        };
        _sendCard.Controls.Add(_hint);

        _create = MakeButton("Criar convite e hospedar", 470, 190, 334, 38, true);
        _create.Click += Create_Click;
        _sendCard.Controls.Add(_create);
        content.Controls.Add(_sendCard);

        _codeCard = MakeCard(28, 380, 824, 88);
        _codeCard.Controls.Add(MakeCardHead("Convite gerado", "Mande este código para a outra pessoa."));
        _code = MakeInput(20, 46, 680, 32);
        _code.Font = Design.Mono(10);
        _codeCard.Controls.Add(_code);
        _copyCode = MakeButton("Copiar", 710, 46, 94, 32);
        _copyCode.Click += (_, _) => TryCopy(_code.Text);
        _codeCard.Controls.Add(_copyCode);
        content.Controls.Add(_codeCard);

        // Recebimento
        _recvCard = MakeCard(28, 118, 824, 250);
        _recvCard.Controls.Add(MakeCardHead("Entrar com código", "Cole o FS-... recebido e escolha onde salvar."));
        _recvCode = MakeInput(20, 66, 680, 34);
        _recvCode.Font = Design.Mono(10);
        _recvCard.Controls.Add(_recvCode);
        var paste = MakeButton("Colar", 710, 66, 94, 34);
        paste.Click += Paste_Click;
        _recvCard.Controls.Add(paste);

        _recvCard.Controls.Add(MakeFieldLabel("Salvar em", 20, 116));
        _dest = MakeInput(20, 140, 520, 32);
        _recvCard.Controls.Add(_dest);
        var pickDest = MakeButton("Escolher pasta", 550, 140, 120, 32);
        pickDest.Click += PickDest_Click;
        _recvCard.Controls.Add(pickDest);
        _force = new CheckBox
        {
            Text = "Sobrescrever",
            ForeColor = Design.Muted,
            Font = Design.Ui(9.5f),
            Location = new Point(680, 143),
            Size = new Size(130, 26),
        };
        _recvCard.Controls.Add(_force);

        _recvCard.Controls.Add(MakeFieldLabel("Conexões", 20, 190));
        _workers = MakeNumber(20, 214, 100, 32, 12, 1, 32);
        _recvCard.Controls.Add(_workers);
        _recvCard.Controls.Add(MakeFieldLabel("Perfil", 140, 190));
        _recvProfile = MakeCombo(140, 214, 190, 32);
        _recvProfile.Items.AddRange(new object[] { "LAN / Gigabit", "500 Mbps (recomendado)", "Internet instável" });
        _recvCard.Controls.Add(_recvProfile);
        _download = MakeButton("Baixar agora", 470, 190, 334, 56, true);
        _download.Click += Download_Click;
        _recvCard.Controls.Add(_download);
        content.Controls.Add(_recvCard);

        // Atualizações
        _updateCard = MakeCard(28, 118, 824, 250);
        _updateCard.Controls.Add(MakeCardHead("Atualizações automáticas", "Build e release gerados no GitHub."));
        _updateVersion = new Label
        {
            Text = "Versão instalada: v" + UpdateService.CurrentVersion,
            Font = Design.Ui(12, FontStyle.Bold),
            ForeColor = Design.TextStrong,
            Location = new Point(20, 64),
            Size = new Size(400, 24),
        };
        _updateCard.Controls.Add(_updateVersion);
        _updateStatus = new Label
        {
            Text = "Verificando atualizações...",
            Font = Design.Ui(10),
            ForeColor = Design.Muted,
            Location = new Point(20, 92),
            Size = new Size(780, 22),
        };
        _updateCard.Controls.Add(_updateStatus);
        _notes = new TextBox
        {
            Location = new Point(20, 122),
            Size = new Size(784, 60),
            BackColor = Design.Bg,
            ForeColor = Design.Muted,
            BorderStyle = BorderStyle.FixedSingle,
            Font = Design.Ui(9.5f),
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
        };
        _updateCard.Controls.Add(_notes);
        _checkUpdate = MakeButton("Verificar agora", 20, 194, 180, 34);
        _checkUpdate.Click += (_, _) => _ = CheckUpdatesAsync(false);
        _updateCard.Controls.Add(_checkUpdate);
        _installUpdate = MakeButton("Instalar atualização", 210, 194, 180, 34, true);
        _installUpdate.Click += (_, _) => InstallPending_Click();
        _updateCard.Controls.Add(_installUpdate);
        var releaseLink = new LinkLabel
        {
            Text = "Ver releases no GitHub",
            Location = new Point(410, 203),
            Size = new Size(180, 22),
            LinkColor = Design.Accent2,
            ActiveLinkColor = Design.Warn,
            VisitedLinkColor = Design.Accent2,
        };
        releaseLink.Click += (_, _) => OpenReleases();
        _updateCard.Controls.Add(releaseLink);
        content.Controls.Add(_updateCard);

        // Progresso
        _progressCard = MakeCard(28, 486, 824, 210);
        _file = new Label
        {
            Text = "—",
            Font = Design.Ui(13, FontStyle.Bold),
            ForeColor = Design.TextStrong,
            Location = new Point(20, 16),
            Size = new Size(780, 26),
        };
        _progressCard.Controls.Add(_file);
        _progressTrack = new MeterHost { Location = new Point(20, 54), Size = new Size(784, 10) };
        _progressFill = new GradientPanel
        {
            Location = Point.Empty,
            Size = new Size(0, 10),
            Color1 = Design.Accent,
            Color2 = Design.Accent2,
        };
        _progressTrack.Controls.Add(_progressFill);
        _progressCard.Controls.Add(_progressTrack);

        _percent = MakeStat(_progressCard, 20, 80, "0%", "Progresso");
        _done = MakeStat(_progressCard, 200, 80, "—", "Transferido");
        _speed = MakeStat(_progressCard, 380, 80, "—", "Velocidade");
        _eta = MakeStat(_progressCard, 560, 80, "—", "ETA");
        _conns = MakeStat(_progressCard, 740, 80, "0", "Conexões", 64);

        _status = new Label
        {
            Text = "Pronto.",
            Font = Design.Ui(10.5f),
            ForeColor = Design.Muted,
            Location = new Point(20, 142),
            Size = new Size(780, 24),
        };
        _progressCard.Controls.Add(_status);
        _progressCard.Controls.Add(new Label
        {
            Text = "Dica: mantenha o app aberto enquanto a transferência estiver ativa.",
            Font = Design.Ui(9),
            ForeColor = Design.Faint,
            Location = new Point(20, 180),
            Size = new Size(780, 20),
        });
        content.Controls.Add(_progressCard);

        _profile.SelectedIndexChanged += (_, _) => ApplyProfile(_profile.SelectedIndex);
        _recvProfile.SelectedIndexChanged += (_, _) => ApplyProfile(_recvProfile.SelectedIndex);
        _profile.SelectedIndex = 1;
        _recvProfile.SelectedIndex = 1;
        ApplyProfile(1);

        ShowSection(0);
        Load += async (_, _) => await CheckUpdatesAsync(true);
    }

    // ---------- Navegação ----------

    private void ShowSection(int index)
    {
        _navSend.Active = index == 0;
        _navRecv.Active = index == 1;
        _navUpdate.Active = index == 2;
        _navSend.Invalidate();
        _navRecv.Invalidate();
        _navUpdate.Invalidate();

        _sendCard.Visible = index == 0;
        _codeCard.Visible = index == 0;
        _recvCard.Visible = index == 1;
        _updateCard.Visible = index == 2;
        _progressCard.Visible = index != 2;
    }

    private void ApplyProfile(int index)
    {
        switch (index)
        {
            case 0:
                _chunk.Value = 64;
                _workers.Value = 16;
                _hint.Text = "1 Gbps: ~28 min para 209 GB";
                break;
            case 2:
                _chunk.Value = 8;
                _workers.Value = 4;
                _hint.Text = "100 Mbps: ~4h40 para 209 GB";
                break;
            default:
                _chunk.Value = 32;
                _workers.Value = 12;
                _hint.Text = "500 Mbps: ~56 min para 209 GB";
                break;
        }
    }

    // ---------- Seletores ----------

    private void PickFolder_Click(object? sender, EventArgs e)
    {
        try
        {
            using var dialog = new FolderPickerForm("Escolha a pasta para compartilhar", _source.Text);
            if (dialog.ShowDialog(this) == DialogResult.OK) _source.Text = dialog.SelectedPath;
        }
        catch (Exception ex)
        {
            Fail(ex, "Erro ao abrir seletor");
        }
    }

    private void PickFile_Click(object? sender, EventArgs e)
    {
        try
        {
            using var dialog = new OpenFileDialog { Title = "Escolha o arquivo", CheckFileExists = true };
            if (dialog.ShowDialog(this) == DialogResult.OK) _source.Text = dialog.FileName;
        }
        catch (Exception ex)
        {
            Fail(ex, "Erro ao abrir seletor");
        }
    }

    private void PickDest_Click(object? sender, EventArgs e)
    {
        try
        {
            using var dialog = new FolderPickerForm("Onde salvar o download", _dest.Text);
            if (dialog.ShowDialog(this) == DialogResult.OK) _dest.Text = dialog.SelectedPath;
        }
        catch (Exception ex)
        {
            Fail(ex, "Erro ao abrir seletor");
        }
    }

    private void Paste_Click(object? sender, EventArgs e)
    {
        try
        {
            if (Clipboard.ContainsText()) _recvCode.Text = Clipboard.GetText().Trim();
        }
        catch (Exception ex)
        {
            LogError(ex);
        }
    }

    // ---------- Envio / recebimento ----------

    private async void Create_Click(object? sender, EventArgs e)
    {
        if (_busy || _updating) return;
        var source = _source.Text.Trim();
        if (!Directory.Exists(source) && !File.Exists(source))
        {
            MessageBox.Show("Escolha uma pasta ou arquivo válido.", "FastSend", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _busy = true;
        _create.Enabled = false;
        _create.Text = "Preparando...";
        _chipStatus.Text = "Preparando";
        _chipStatus.DotColor = Design.Warn;
        try
        {
            var port = (int)_port.Value;
            var chunk = (int)_chunk.Value;
            var root = RandomNumberGenerator.GetBytes(16);
            var inviteCode = InviteCode.Build(root, port, NetHelpers.LocalEndpoints(port), chunk);

            _sender = await Task.Run(() => Sender.StartAsync(source, port, root, chunk, OnStatus));

            _code.Text = inviteCode;
            TryCopy(inviteCode);
            MessageBox.Show("Convite criado e copiado!\nMande o código para a outra pessoa.", "FastSend");
        }
        catch (Exception ex)
        {
            Fail(ex, "Erro ao criar convite");
        }
        finally
        {
            _busy = false;
            _create.Enabled = true;
            _create.Text = "Criar convite e hospedar";
            TryAutoInstallPending();
        }
    }

    private async void Download_Click(object? sender, EventArgs e)
    {
        if (_busy || _updating) return;
        if (string.IsNullOrWhiteSpace(_recvCode.Text))
        {
            MessageBox.Show("Cole o código recebido.", "FastSend", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        if (string.IsNullOrWhiteSpace(_dest.Text))
        {
            MessageBox.Show("Escolha onde salvar.", "FastSend", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _busy = true;
        _download.Enabled = false;
        _download.Text = "Baixando...";
        _chipStatus.Text = "Baixando";
        _chipStatus.DotColor = Design.Accent2;
        try
        {
            var invite = InviteCode.Parse(_recvCode.Text);
            await Task.Run(() => Receiver.RunAsync(invite, _dest.Text.Trim(), (int)_workers.Value, _force.Checked, OnStatus));
            MessageBox.Show("Download concluído e verificado!", "FastSend");
        }
        catch (Exception ex)
        {
            Fail(ex, "Erro no download");
        }
        finally
        {
            _busy = false;
            _download.Enabled = true;
            _download.Text = "Baixar agora";
            TryAutoInstallPending();
        }
    }

    private void OnStatus(TransferStatus status)
    {
        Ui(() =>
        {
            _file.Text = status.FileName;
            var ratio = status.Total > 0 ? Math.Clamp((double)status.Done / status.Total, 0, 1) : 0;
            _progressFill.Width = (int)(_progressTrack.Width * ratio);
            _percent.Text = (ratio * 100).ToString("0.0") + "%";
            _done.Text = $"{FormatBytes(status.Done)} / {FormatBytes(status.Total)}";

            var elapsed = Math.Max(0.5, (DateTime.UtcNow - status.StartedAt).TotalSeconds);
            var speed = status.Done / elapsed;
            _speed.Text = FormatBytes((long)speed) + "/s";
            _eta.Text = speed > 0 ? FormatTime((status.Total - status.Done) / speed) : "—";
            _conns.Text = status.Connections.ToString();
            _status.Text = status.Error is not null ? "erro: " + status.Error : status.Text;

            if (status.Error is null && ratio >= 1 && status.Text == "concluído")
            {
                _chipStatus.Text = "Concluído";
                _chipStatus.DotColor = Design.Success;
            }
            else if (status.Error is null && !_busy)
            {
                _chipStatus.Text = "Pronto";
                _chipStatus.DotColor = Design.Success;
            }
        });
    }

    // ---------- Atualizações ----------

    private async Task CheckUpdatesAsync(bool autoInstall)
    {
        if (_updating) return;
        try
        {
            Ui(() => _updateStatus.Text = "Verificando no GitHub...");
            var info = await Task.Run(() => UpdateService.CheckAsync());
            if (info is null)
            {
                Ui(() =>
                {
                    _updateStatus.Text = "Você está na versão mais recente.";
                    _notes.Text = $"Versão instalada: v{UpdateService.CurrentVersion}\nRepositório: {UpdateService.Repo}";
                    _chipUpdate.Text = "Atualizado";
                    _chipUpdate.DotColor = Design.Success;
                });
                return;
            }

            _pendingUpdate = info;
            Ui(() =>
            {
                _updateStatus.Text = $"v{info.Version} disponível — download e instalação automáticos.";
                _notes.Text = string.IsNullOrWhiteSpace(info.Notes) ? "Release sem notas." : info.Notes;
                _chipUpdate.Text = $"v{info.Version} disponível";
                _chipUpdate.DotColor = Design.Warn;
                _installUpdate.Enabled = true;
            });

            if (autoInstall) TryAutoInstallPending();
        }
        catch (Exception ex)
        {
            LogError(ex);
            Ui(() => _updateStatus.Text = "Não foi possível verificar: " + ex.Message);
        }
    }

    private void TryAutoInstallPending()
    {
        if (_pendingUpdate is null || _busy || _updating || IsDisposed) return;
        _ = InstallUpdateAsync(_pendingUpdate);
    }

    private void InstallPending_Click()
    {
        if (_pendingUpdate is null) return;
        _ = InstallUpdateAsync(_pendingUpdate);
    }

    private async Task InstallUpdateAsync(UpdateInfo info)
    {
        if (_updating) return;
        _updating = true;
        try
        {
            Ui(() =>
            {
                _installUpdate.Enabled = false;
                _updateStatus.Text = $"Baixando v{info.Version}...";
                _chipStatus.Text = "Atualizando";
                _chipStatus.DotColor = Design.Warn;
            });

            var progress = new Progress<double>(p => Ui(() =>
                _updateStatus.Text = $"Baixando v{info.Version}... {p:P0}"));
            var exe = await UpdateService.DownloadAsync(info, progress);

            Ui(() => _updateStatus.Text = "Instalando e reiniciando...");
            UpdateService.ApplyAndRestart(exe, info.Version);
            _pendingUpdate = null;
            await Task.Delay(400);
            Ui(Close);
        }
        catch (Exception ex)
        {
            LogError(ex);
            Ui(() =>
            {
                _updateStatus.Text = "Falha na atualização: " + ex.Message;
                _installUpdate.Enabled = true;
                _chipStatus.Text = "Pronto";
                _chipStatus.DotColor = Design.Success;
            });
        }
        finally
        {
            _updating = false;
        }
    }

    private void ChipUpdate_Click(object? sender, EventArgs e) => OpenReleases();

    private static void OpenReleases()
    {
        try
        {
            Process.Start(new ProcessStartInfo($"https://github.com/{UpdateService.Repo}/releases")
            {
                UseShellExecute = true,
            });
        }
        catch { }
    }

    // ---------- Helpers ----------

    private void Ui(Action action)
    {
        if (IsDisposed) return;
        if (InvokeRequired) BeginInvoke(action);
        else action();
    }

    private void Fail(Exception ex, string title)
    {
        LogError(ex);
        MessageBox.Show(ex.Message, title, MessageBoxButtons.OK, MessageBoxIcon.Error);
        Ui(() =>
        {
            _chipStatus.Text = "Erro";
            _chipStatus.DotColor = Design.Danger;
        });
    }

    private static void TryCopy(string text)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(text)) Clipboard.SetText(text);
        }
        catch (Exception ex)
        {
            LogError(ex);
        }
    }

    private static void LogError(Exception ex)
    {
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "fastsend-error.log");
            File.AppendAllText(path, $"{DateTime.Now:o} | {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}\n---\n");
        }
        catch
        {
            // Não deixa o log quebrar a UI.
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        _sender?.Dispose();
        base.OnFormClosing(e);
    }

    private static string FormatBytes(double bytes)
    {
        if (!double.IsFinite(bytes)) return "—";
        string[] units = { "B", "KB", "MB", "GB", "TB" };
        var i = 0;
        while (bytes >= 1024 && i < units.Length - 1) { bytes /= 1024; i++; }
        return bytes.ToString(i == 0 ? "0" : "0.0") + " " + units[i];
    }

    private static string FormatTime(double seconds)
    {
        if (!double.IsFinite(seconds) || seconds < 0) return "—";
        if (seconds < 60) return Math.Ceiling(seconds) + "s";
        if (seconds < 3600) return Math.Floor(seconds / 60) + "m " + Math.Ceiling(seconds % 60) + "s";
        return Math.Floor(seconds / 3600) + "h " + Math.Floor((seconds % 3600) / 60) + "m";
    }

    // ---------- Construção de controles ----------

    private static Label MakeEyebrow(string text, int x, int y) => new()
    {
        Text = text,
        Font = Design.Ui(9, FontStyle.Bold),
        ForeColor = Design.Accent2,
        Location = new Point(x, y),
        Size = new Size(500, 18),
    };

    private static Label MakeHeading(string text, int x, int y) => new()
    {
        Text = text,
        Font = Design.Ui(21, FontStyle.Bold),
        ForeColor = Design.TextStrong,
        Location = new Point(x, y),
        Size = new Size(560, 32),
    };

    private static Label MakeSection(string text, int y) => new()
    {
        Text = text,
        Font = Design.Ui(9, FontStyle.Bold),
        ForeColor = Design.Faint,
        Location = new Point(24, y),
        Size = new Size(200, 20),
    };

    private static NavButton MakeNav(string text, int y, bool active) => new()
    {
        Text = text,
        Location = new Point(16, y),
        Size = new Size(208, 42),
        Active = active,
    };

    private static Button MakeWindowButton(string text, int x) => new Button
    {
        Text = text,
        Location = new Point(x, 0),
        Size = new Size(46, 52),
        FlatStyle = FlatStyle.Flat,
        BackColor = Color.Transparent,
        ForeColor = Design.Muted,
        Font = Design.Ui(16),
    };

    private static DesignPanel MakeCard(int x, int y, int w, int h) => new()
    {
        Location = new Point(x, y),
        Size = new Size(w, h),
        Radius = Design.Radius,
        BackColor = Design.Panel,
    };

    private static Panel MakeCardHead(string title, string subtitle)
    {
        var head = new Panel
        {
            Location = new Point(0, 0),
            Size = new Size(820, 58),
            BackColor = Color.Transparent,
        };
        head.Controls.Add(new Label
        {
            Text = title,
            Font = Design.Ui(13, FontStyle.Bold),
            ForeColor = Design.TextStrong,
            Location = new Point(20, 12),
            Size = new Size(500, 22),
        });
        head.Controls.Add(new Label
        {
            Text = subtitle,
            Font = Design.Ui(9.5f),
            ForeColor = Design.Muted,
            Location = new Point(20, 34),
            Size = new Size(600, 18),
        });
        return head;
    }

    private static Label MakeFieldLabel(string text, int x, int y) => new()
    {
        Text = text,
        Font = Design.Ui(9.5f, FontStyle.Bold),
        ForeColor = Design.Muted,
        Location = new Point(x, y),
        Size = new Size(160, 20),
    };

    private static TextBox MakeInput(int x, int y, int w, int h) => new()
    {
        Location = new Point(x, y),
        Size = new Size(w, h),
        BackColor = Design.Bg,
        ForeColor = Design.Text,
        BorderStyle = BorderStyle.FixedSingle,
        Font = Design.Ui(10),
        Padding = new Padding(6, 6, 6, 6),
    };

    private static NumericUpDown MakeNumber(int x, int y, int w, int h, int value, int min, int max) => new()
    {
        Location = new Point(x, y),
        Size = new Size(w, h),
        BackColor = Design.Bg,
        ForeColor = Design.Text,
        BorderStyle = BorderStyle.FixedSingle,
        Minimum = min,
        Maximum = max,
        Value = value,
        Font = Design.Ui(10),
    };

    private static ComboBox MakeCombo(int x, int y, int w, int h) => new()
    {
        Location = new Point(x, y),
        Size = new Size(w, h),
        BackColor = Design.Bg,
        ForeColor = Design.Text,
        FlatStyle = FlatStyle.Flat,
        DropDownStyle = ComboBoxStyle.DropDownList,
        Font = Design.Ui(10),
    };

    private static RoundedButton MakeButton(string text, int x, int y, int w, int h, bool primary = false) => new()
    {
        Text = text,
        Location = new Point(x, y),
        Size = new Size(w, h),
        Primary = primary,
        Radius = Design.RadiusSm,
    };

    private static Label MakeStat(Control parent, int x, int y, string value, string caption, int width = 180)
    {
        var v = new Label
        {
            Text = value,
            ForeColor = Design.TextStrong,
            Font = Design.Ui(14, FontStyle.Bold),
            Location = new Point(x, y),
            Size = new Size(width, 24),
        };
        var c = new Label
        {
            Text = caption,
            ForeColor = Design.Muted,
            Font = Design.Ui(9),
            Location = new Point(x, y + 26),
            Size = new Size(width, 18),
        };
        parent.Controls.Add(v);
        parent.Controls.Add(c);
        return v;
    }

    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    private void Top_MouseDown(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        ReleaseCapture();
        SendMessage(Handle, 0x00A1, new IntPtr(2), IntPtr.Zero); // WM_NCLBUTTONDOWN / HTCAPTION
    }
}
