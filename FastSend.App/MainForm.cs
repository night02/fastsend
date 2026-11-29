using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace FastSend.App;

internal sealed class MainForm : Form
{
    private static readonly string[] AvatarPalette =
    {
        "#6366F1", "#22D3EE", "#34D399", "#FBBF24", "#FB7185", "#A78BFA", "#60A5FA",
    };

    private Sender? _sender;
    private readonly TransferGate _gate = new();
    private readonly ProfileStore _store = null!;
    private readonly LocalSettings _settings = null!;
    private readonly RoomStore _rooms = null!;
    private readonly DiscoveryService _discovery = null!;
    private readonly FriendService _friends = null!;
    private NotifyIcon _tray = null!;
    private bool _allowClose;
    private string? _historyKey;
    private bool _busy;
    private UpdateInfo? _pendingUpdate;
    private bool _updating;
    private readonly bool _startMinimized;
    private string _avatarColor = Design.Accent.Name;
    private (string Code, string Destination, string From)? _queuedDownload;
    private string? _currentFullInvite;
    private string? _currentRoomCode;
    private string[] _sourcePaths = Array.Empty<string>();
    private string? _lastTransferPath;
    private TransferStatus? _lastStatus;
    private string? _lastFailureMode;
    private string? _partialPath;
    private double _emaBytesPerSec; // média móvel (EMA) da velocidade em bytes/s
    private string? _lastTransferTransport;
    private double _lastTransferRttMs;
    private readonly Dictionary<string, bool> _presence = new(StringComparer.OrdinalIgnoreCase);
    private readonly System.Windows.Forms.Timer _roomTimer = new() { Interval = 15_000 };
    private readonly System.Windows.Forms.Timer _presenceTimer = new() { Interval = 30_000 };

    private readonly StatusChip _chipStatus = null!;
    private readonly StatusChip _chipUpdate = null!;
    private readonly StatusChip _chipProfile = null!;
    private readonly StatusChip _chipNetwork = null!;

    private readonly NavButton _navHome = null!;
    private readonly NavButton _navTransfers = null!;
    private readonly NavButton _navFriends = null!;
    private readonly NavButton _navHistory = null!;
    private readonly NavButton _navSettings = null!;
    private readonly NavButton _navAbout = null!;
    // Compatibilidade com automação/testes legados
    private readonly NavButton _navSend = null!;
    private readonly NavButton _navRecv = null!;
    private readonly NavButton _navProfile = null!;
    private readonly NavButton _navUpdate = null!;

    private readonly Label _eyebrow = null!;
    private readonly Label _heading = null!;
    private readonly Label _subtitle = null!;
    private readonly Label _sidebarStatus = null!;
    private readonly ContentHost _content = null!;

    private readonly DesignPanel _homeCard = null!;
    private readonly DesignPanel _sendCard = null!;
    private readonly DesignPanel _codeCard = null!;
    private readonly DesignPanel _recvCard = null!;
    private readonly DesignPanel _friendsCard = null!;
    private readonly DesignPanel _addFriendCard = null!;
    private readonly DesignPanel _profileCard = null!;
    private readonly DesignPanel _updateCard = null!;
    private readonly DesignPanel _historyCard = null!;
    private readonly DesignPanel _progressCard = null!;
    private readonly DesignPanel _settingsCard = null!;
    private readonly DesignPanel _aboutCard = null!;
    private readonly FlowLayoutPanel _recentTransfers = null!;
    private readonly List<double> _speedSamples = new();
    private readonly Label _speedChartLabel = null!;
    private readonly SpeedChart _speedChart = null!;
    private bool _showSendMode = true;
    private RoundedButton _modeSend = null!;
    private RoundedButton _modeRecv = null!;

    private readonly DropInput _source = null!;
    private readonly DarkNumberBox _port = null!;
    private readonly DarkNumberBox _chunk = null!;
    private readonly DarkCombo _profile = null!;
    private readonly Label _hint = null!;
    private readonly TextBox _publicHost = null!;
    private readonly DarkNumberBox _speedLimit = null!;
    private readonly Button _testConnection = null!;
    private readonly Label _networkStatus = null!;
    private readonly Button _create = null!;
    private readonly TextBox _code = null!;
    private readonly Button _copyCode = null!;
    private readonly Button _copyFullCode = null!;
    private readonly Label _roomHint = null!;
    private readonly DarkCheckBox _settingAutoUpdate = null!;
    private readonly DarkCheckBox _settingTray = null!;
    private readonly DarkCheckBox _settingNotify = null!;
    private readonly DarkCheckBox _settingStartWithWindows = null!;
    private readonly DarkCheckBox _settingStartMinimized = null!;
    private readonly DarkCheckBox _settingOverwrite = null!;
    private readonly DarkCheckBox _settingRelayEnabled = null!;
    private readonly DarkInput _settingDownloadDir = null!;
    private readonly DarkInput _settingRelayUrl = null!;
    private readonly DarkInput _settingStunServer = null!;
    private readonly Label _diagLabel = null!;
    private readonly ToolTip _tips = new();

    private readonly TextBox _recvCode = null!;
    private readonly DropInput _dest = null!;
    private readonly DarkNumberBox _workers = null!;
    private readonly DarkCombo _recvProfile = null!;
    private readonly DarkCheckBox _force = null!;
    private readonly Button _download = null!;

    private readonly ContactList _contacts = null!;
    private readonly ContactList _nearby = null!;
    private readonly TextBox _nickFilter = null!;
    private readonly Button _nickSearch = null!;
    private readonly TextBox _friendCode = null!;
    private readonly Label _friendStatus = null!;
    private readonly Button _addFriend = null!;
    private readonly Button _makeFriendInvite = null!;
    private readonly Button _resendFriend = null!;
    private readonly Button _checkFriend = null!;

    private readonly AvatarCircle _avatar = null!;
    private readonly TextBox _nickname = null!;
    private readonly Label _profileId = null!;
    private readonly Label _profileStatus = null!;
    private readonly Button _saveProfile = null!;
    private readonly Button _profileInvite = null!;

    private readonly Label _updateVersion = null!;
    private readonly Label _updateStatus = null!;
    private readonly TextBox _notes = null!;
    private readonly TextBox _historyList = null!;
    private DarkInput _historySearch = null!;
    private DarkCombo _historyFilter = null!;
    private readonly Button _checkUpdate = null!;
    private readonly Button _installUpdate = null!;
    private readonly Button _copyDiagnostics = null!;

    private readonly MeterHost _progressTrack = null!;
    private readonly GradientPanel _progressFill = null!;
    private readonly Label _file = null!;
    private readonly Label _percent = null!;
    private readonly Label _done = null!;
    private readonly Label _speed = null!;
    private readonly Label _eta = null!;
    private readonly Label _conns = null!;
    private readonly Label _status = null!;
    private readonly RoundedButton _pause = null!;
    private readonly RoundedButton _cancel = null!;
    private readonly RoundedButton _revokeRoom = null!;
    private readonly RoundedButton _historyAll = null!;
    private readonly RoundedButton _renameFriend = null!;
    private readonly RoundedButton _blockFriend = null!;

    public MainForm(bool startMinimized = false)
    {
        _startMinimized = startMinimized;
        _store = new ProfileStore();
        _settings = LocalSettings.Load();
        _rooms = new RoomStore();
        _avatarColor = _store.Profile.AvatarColor;

        Text = "FastSend";
        Size = new Size(1440, 900);
        MinimumSize = new Size(1024, 680);
        MaximumSize = Size.Empty;
        AutoScaleMode = AutoScaleMode.Dpi;
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.None;
        BackColor = Design.Background;
        ForeColor = Design.Text;
        DoubleBuffered = true;
        _tips.AutoPopDelay = 8000;
        _tips.InitialDelay = 350;
        _tips.ReshowDelay = 100;
        _tips.ShowAlways = true;

        // ---------- Barra superior ----------
        var top = new TopBar { Dock = DockStyle.Top, Height = 64 };
        top.Controls.Add(new BrandMark { Location = new Point(20, 15), Size = new Size(34, 34) });
        top.Controls.Add(new Label
        {
            Text = "FAST",
            Font = Design.Ui(13, FontStyle.Bold),
            ForeColor = Design.TextStrong,
            BackColor = Design.Background,
            Location = new Point(64, 18),
            Size = new Size(52, 28),
        });
        top.Controls.Add(new Label
        {
            Text = "SEND",
            Font = Design.Ui(13, FontStyle.Bold),
            ForeColor = Design.Primary,
            BackColor = Design.Background,
            Location = new Point(114, 18),
            Size = new Size(60, 28),
        });
        top.Controls.Add(new StatusChip
        {
            Text = "v" + UpdateService.CurrentVersion,
            Location = new Point(182, 18),
            Size = new Size(96, 28),
            DotColor = Design.Secondary,
            CanvasColor = Design.Background,
            BackColor = Design.Panel2,
        });
        _chipProfile = new StatusChip
        {
            Text = "Perfil: " + _store.Profile.Nickname,
            Location = new Point(286, 18),
            Size = new Size(190, 28),
            DotColor = Design.ColorFromHex(_store.Profile.AvatarColor),
            CanvasColor = Design.Background,
            BackColor = Design.Panel2,
        };
        _chipProfile.Click += (_, _) => ShowSection(4);
        top.Controls.Add(_chipProfile);
        _chipNetwork = new StatusChip
        {
            Text = "Rede: detectando",
            Location = new Point(484, 18),
            Size = new Size(160, 28),
            DotColor = Design.Warn,
            CanvasColor = Design.Background,
            BackColor = Design.Panel2,
        };
        _chipNetwork.Click += (_, _) => UpdateNetworkStatus();
        top.Controls.Add(_chipNetwork);
        var tagline = new Label
        {
            Text = "TRANSFERÊNCIA DIRETA  •  CRIPTOGRAFIA REAL  •  SEM NUVEM",
            Font = Design.Ui(8.5f, FontStyle.Bold),
            ForeColor = Design.Faint,
            BackColor = Design.Background,
            Location = new Point(654, 22),
            Size = new Size(420, 20),
        };
        top.Controls.Add(tagline);
        Resize += (_, _) => { tagline.Visible = ClientSize.Width >= 1260; LayoutContent(); };
        tagline.Visible = ClientSize.Width >= 1260;

        var minimize = MakeWindowButton("—", ClientSize.Width - 96);
        minimize.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        minimize.Location = new Point(ClientSize.Width - 96, 0);
        minimize.Click += (_, _) => WindowState = FormWindowState.Minimized;
        var close = MakeWindowButton("×", ClientSize.Width - 48);
        close.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        close.Location = new Point(ClientSize.Width - 48, 0);
        close.DangerHover = true;
        close.ForeColor = Design.Muted;
        close.Click += (_, _) => ExitApplication();
        top.Controls.Add(minimize);
        top.Controls.Add(close);
        _tips.SetToolTip(minimize, "Minimizar");
        _tips.SetToolTip(close, "Fechar");
        top.MouseDown += Top_MouseDown;

        // ---------- Navegação lateral ----------
        var sidebar = new SidebarHost { Dock = DockStyle.Left, Width = 248 };
        sidebar.Controls.Add(MakeSection("FASTSEND", 22));
        _navHome = MakeNav("Início", "", NavGlyph.Home, 54, true);
        _navTransfers = MakeNav("Transferências", "", NavGlyph.Transfers, 106, false);
        _navFriends = MakeNav("Amigos", "", NavGlyph.Friends, 158, false);
        _navHistory = MakeNav("Histórico", "", NavGlyph.History, 210, false);
        _navSettings = MakeNav("Configurações", "", NavGlyph.Settings, 262, false);
        _navAbout = MakeNav("Sobre", "", NavGlyph.About, 314, false);
        _navSend = _navTransfers; _navRecv = _navTransfers; _navProfile = _navSettings; _navUpdate = _navSettings;
        _navHome.Click += (_, _) => ShowSection(0);
        _navTransfers.Click += (_, _) => ShowSection(1);
        _navFriends.Click += (_, _) => ShowSection(2);
        _navHistory.Click += (_, _) => ShowSection(3);
        _navSettings.Click += (_, _) => ShowSection(4);
        _navAbout.Click += (_, _) => ShowSection(5);
        sidebar.Controls.AddRange(new Control[] { _navHome, _navTransfers, _navFriends, _navHistory, _navSettings, _navAbout });

        var localCard = new DesignPanel
        {
            Location = new Point(14, 500),
            Size = new Size(220, 170),
            Radius = 12,
            AccentBar = false,
            BackColor = Design.Panel,
            Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
        };
        localCard.Controls.Add(new Label
        {
            Text = "STATUS DO SISTEMA",
            Font = Design.Ui(8.5f, FontStyle.Bold),
            ForeColor = Design.Primary,
            BackColor = Design.Panel,
            Location = new Point(14, 14),
            Size = new Size(180, 18),
        });
        _sidebarStatus = new Label
        {
            Text = "Preparando...",
            Font = Design.Ui(9.5f),
            ForeColor = Design.Muted,
            BackColor = Design.Panel,
            Location = new Point(14, 38),
            Size = new Size(190, 118),
        };
        localCard.Controls.Add(_sidebarStatus);
        sidebar.Controls.Add(localCard);
        sidebar.Controls.Add(new Label
        {
            Text = "FASTSEND  ·  v" + UpdateService.CurrentVersion,
            Font = Design.Mono(8, FontStyle.Bold),
            ForeColor = Design.Faint,
            BackColor = Design.Sidebar,
            Location = new Point(18, 690),
            Size = new Size(210, 20),
            Anchor = AnchorStyles.Bottom | AnchorStyles.Left,
        });

        // ---------- Conteúdo ----------
        _content = new ContentHost { Dock = DockStyle.Fill, AutoScroll = true };
        _content.AutoScrollMinSize = new Size(1120, 900);
        Controls.Add(_content);
        Controls.Add(sidebar);
        Controls.Add(top);

        _chipStatus = new StatusChip
        {
            Text = "Pronto",
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Location = new Point(ClientSize.Width - 360, 18),
            Size = new Size(112, 30),
            DotColor = Design.Success,
            CanvasColor = Design.Background,
            BackColor = Design.Panel2,
        };
        _chipUpdate = new StatusChip
        {
            Text = "Atualizado",
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Location = new Point(ClientSize.Width - 240, 18),
            Size = new Size(128, 30),
            DotColor = Design.Primary,
            CanvasColor = Design.Background,
            BackColor = Design.Panel2,
            Cursor = Cursors.Hand,
        };
        _chipUpdate.Click += ChipUpdate_Click;
        top.Controls.Add(_chipStatus);
        top.Controls.Add(_chipUpdate);
        _tips.SetToolTip(_chipUpdate, "Clique para abrir releases no GitHub");

        _eyebrow = MakeEyebrow("INÍCIO", 28, 20);
        _heading = MakeHeading("Envie arquivos com velocidade e segurança.", 28, 44);
        _subtitle = new Label
        {
            Text = "Transferência direta, criptografia real e controle total da sua conexão.",
            Font = Design.Ui(11),
            ForeColor = Design.Muted,
            BackColor = Design.Background,
            Location = new Point(28, 90),
            Size = new Size(980, 24),
        };
        _content.Controls.Add(_eyebrow);
        _content.Controls.Add(_heading);
        _content.Controls.Add(_subtitle);

        // ---------- Home ----------
        _modeSend = MakeButton("Enviar", 28, 132, 120, 34, true);
        _modeSend.Click += (_, _) => SetTransferMode(true);
        _modeRecv = MakeButton("Receber", 156, 132, 120, 34, false);
        _modeRecv.Click += (_, _) => SetTransferMode(false);
        _content.Controls.Add(_modeSend);
        _content.Controls.Add(_modeRecv);
        _homeCard = MakeCard(28, 132, 1040, 640);
        _homeCard.Controls.Add(MakeCardHead("00", "Central FastSend", "Comece um envio ou receba arquivos com segurança ponta a ponta.", "HOME", 1040));
        var hero = new Label
        {
            Text = "Arraste arquivos ou pastas para começar",
            Font = Design.Ui(22, FontStyle.Bold),
            ForeColor = Design.TextStrong,
            BackColor = Design.Panel,
            Location = new Point(28, 78),
            Size = new Size(980, 42),
        };
        _homeCard.Controls.Add(hero);
        var heroSub = new Label
        {
            Text = "Sem nuvem. Sem conta. Criptografia AES-128-GCM, retomada e verificação SHA-256 integradas ao motor.",
            Font = Design.Ui(10.5f),
            ForeColor = Design.Muted,
            BackColor = Design.Panel,
            Location = new Point(28, 122),
            Size = new Size(980, 24),
        };
        _homeCard.Controls.Add(heroSub);
        var homeDrop = MakeDropInput(28, 160, 984, 132, "Solte arquivos/pastas aqui para enviar");
        homeDrop.ReadOnly = true;
        homeDrop.Cursor = Cursors.Hand;
        homeDrop.PathsDropped += (_, paths) => { ApplyDroppedSource(paths); ShowSection(1); SetTransferMode(true); };
        _homeCard.Controls.Add(homeDrop);
        var homeSend = MakeButton("Enviar arquivos", 28, 308, 220, 44, true);
        homeSend.Click += (_, _) => { ShowSection(1); SetTransferMode(true); };
        _tips.SetToolTip(homeSend, "Escolha arquivos/pastas e gere um convite seguro");
        _homeCard.Controls.Add(homeSend);
        var homeRecv = MakeButton("Receber arquivos", 260, 308, 220, 44);
        homeRecv.Click += (_, _) => { ShowSection(1); SetTransferMode(false); _recvCode.Focus(); };
        _tips.SetToolTip(homeRecv, "Cole o código FS- ou sala de 6 caracteres");
        _homeCard.Controls.Add(homeRecv);
        var homeDiag = MakeButton("Ver diagnóstico", 492, 308, 180, 44);
        homeDiag.Click += (_, _) => { ShowSection(4); };
        _tips.SetToolTip(homeDiag, "Rede, relay, STUN e estado do motor");
        _homeCard.Controls.Add(homeDiag);

        var featY = 372;
        (string title, string desc)[] feats = {
            ("Criptografia ponta a ponta", "AES-128-GCM + HKDF no protocolo."),
            ("Retomada automática", "Continue de onde parou, sem reenviar tudo."),
            ("Sem limite artificial", "Velocidade limitada só pela sua rede."),
            ("Sem nuvem / sem conta", "Direto entre dispositivos, dados locais."),
        };
        for (int i = 0; i < feats.Length; i++)
        {
            var f = new DesignPanel { Location = new Point(28 + i * 250, featY), Size = new Size(234, 78), BackColor = Design.Panel2, Radius = 12, AccentBar = false };
            f.Controls.Add(new Label { Text = feats[i].title, Font = Design.Ui(10, FontStyle.Bold), ForeColor = Design.TextStrong, BackColor = Design.Panel2, Location = new Point(14, 14), Size = new Size(206, 22) });
            f.Controls.Add(new Label { Text = feats[i].desc, Font = Design.Ui(9f), ForeColor = Design.Muted, BackColor = Design.Panel2, Location = new Point(14, 38), Size = new Size(206, 32) });
            _homeCard.Controls.Add(f);
        }
        _homeCard.Controls.Add(new Label { Text = "TRANSFERÊNCIAS RECENTES", Font = Design.Ui(9, FontStyle.Bold), ForeColor = Design.Primary, BackColor = Design.Panel, Location = new Point(28, 468), Size = new Size(300, 20) });
        _recentTransfers = new FlowLayoutPanel { Location = new Point(28, 494), Size = new Size(984, 124), BackColor = Design.Panel, AutoScroll = true, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        _homeCard.Controls.Add(_recentTransfers);
        _content.Controls.Add(_homeCard);

        _settingsCard = MakeCard(28, 132, 1040, 760);
        _settingsCard.Controls.Add(MakeCardHead("04", "Configurações", "Ajustes reais do FastSend. Opções sem fonte real ficam indisponíveis.", "SETTINGS", 1040));

        int sy = 72;
        void SLabel(string t, int x, int y, int w = 300) => _settingsCard.Controls.Add(new Label { Text = t, Font = Design.Ui(9f, FontStyle.Bold), ForeColor = Design.Primary, BackColor = Design.Panel, Location = new Point(x, y), Size = new Size(w, 18) });
        SLabel("APLICATIVO", 28, sy); sy += 24;
        _settingAutoUpdate = new DarkCheckBox { Text = "Verificar atualizações automaticamente", Location = new Point(28, sy), Size = new Size(340, 30), Checked = _settings.AutoCheckUpdates, BackColor = Design.Panel, ForeColor = Design.Text };
        _settingTray = new DarkCheckBox { Text = "Minimizar para bandeja ao fechar", Location = new Point(380, sy), Size = new Size(300, 30), Checked = _settings.MinimizeToTray, BackColor = Design.Panel, ForeColor = Design.Text };
        _settingNotify = new DarkCheckBox { Text = "Notificar ao concluir transferência", Location = new Point(690, sy), Size = new Size(320, 30), Checked = _settings.NotifyOnComplete, BackColor = Design.Panel, ForeColor = Design.Text };
        _settingStartWithWindows = new DarkCheckBox { Text = "Iniciar com o Windows", Location = new Point(28, sy + 34), Size = new Size(300, 30), Checked = _settings.StartWithWindows, BackColor = Design.Panel, ForeColor = Design.Text };
        _settingStartMinimized = new DarkCheckBox { Text = "Iniciar minimizado na bandeja", Location = new Point(380, sy + 34), Size = new Size(320, 30), Checked = _settings.StartMinimized, BackColor = Design.Panel, ForeColor = Design.Text };
        _settingsCard.Controls.AddRange(new Control[] { _settingAutoUpdate, _settingTray, _settingNotify, _settingStartWithWindows, _settingStartMinimized }); sy += 76;
        SLabel("REDE", 28, sy); sy += 24;
        _settingsCard.Controls.Add(MakeFieldLabel("DDNS / Host público", 28, sy, 300)); sy += 24;
        _settingsCard.Controls.Add(new Label { Text = "Usado no convite. Porta de transferência: configurada no envio (padrão 7777).", Font = Design.Ui(9f), ForeColor = Design.Faint, BackColor = Design.Panel, Location = new Point(340, sy + 10), Size = new Size(640, 20) });
        var ddnsMirror = new Label { Name = "DdnsMirror", Text = string.IsNullOrWhiteSpace(_settings.PublicHost) ? "Não configurado (configure em Transferências > Enviar)" : _settings.PublicHost, Font = Design.Ui(10f), ForeColor = Design.Text, BackColor = Design.Panel2, Location = new Point(28, sy), Size = new Size(300, 36), TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(8, 0, 0, 0) };
        _settingsCard.Controls.Add(ddnsMirror); sy += 52;
        _settingRelayEnabled = new DarkCheckBox { Text = "Usar relay quando conexão direta falhar", Location = new Point(28, sy), Size = new Size(360, 30), Checked = _settings.RelayEnabled, BackColor = Design.Panel, ForeColor = Design.Text };
        _settingsCard.Controls.Add(_settingRelayEnabled); sy += 34;
        _settingsCard.Controls.Add(MakeFieldLabel("URL do relay (tcp/host:porta)", 28, sy, 300));
        _settingsCard.Controls.Add(MakeFieldLabel("Servidor STUN", 540, sy, 300)); sy += 24;
        _settingRelayUrl = new DarkInput { Location = new Point(28, sy), Size = new Size(500, 40), Text = _settings.RelayUrl ?? "", Cue = "127.0.0.1:8080 ou relay.seudominio.com:8080" };
        _settingStunServer = new DarkInput { Location = new Point(540, sy), Size = new Size(472, 40), Text = _settings.StunServer ?? "stun.l.google.com:19302", Cue = "stun.l.google.com:19302" };
        _settingsCard.Controls.AddRange(new Control[] { _settingRelayUrl, _settingStunServer });
        sy += 52;
        _settingsCard.Controls.Add(new Label { Text = "Relay é fallback opcional: ambos os lados precisam sair à internet. O conteúdo continua criptografado ponta-a-ponta pelo FastSend.", Font = Design.Ui(9f), ForeColor = Design.Faint, BackColor = Design.Panel, Location = new Point(28, sy), Size = new Size(980, 20) }); sy += 32;
        SLabel("TRANSFERÊNCIAS", 28, sy); sy += 24;
        _settingsCard.Controls.Add(MakeFieldLabel("Pasta padrão de download", 28, sy, 300));
        _settingsCard.Controls.Add(MakeFieldLabel("Sobrescrever por padrão", 700, sy, 220)); sy += 24;
        _settingDownloadDir = new DarkInput { Location = new Point(28, sy), Size = new Size(560, 40), Text = _settings.DownloadDir ?? "", Cue = "Vazio = perguntar/última usada" };
        var pickDefaultDest = MakeButton("Escolher", 596, sy, 90, 40);
        pickDefaultDest.Click += (_, _) => { using var f = new FolderBrowserDialog(); if (f.ShowDialog(this) == DialogResult.OK) _settingDownloadDir.Text = f.SelectedPath; };
        _settingOverwrite = new DarkCheckBox { Text = "Sobrescrever arquivos existentes", Location = new Point(700, sy + 4), Size = new Size(300, 30), Checked = _settings.OverwriteDefault, BackColor = Design.Panel, ForeColor = Design.Text };
        _settingsCard.Controls.AddRange(new Control[] { _settingDownloadDir, pickDefaultDest, _settingOverwrite }); sy += 56;
        _settingsCard.Controls.Add(new Label { Text = "Limite de velocidade global: use MB/s em Transferências > Enviar (0 = sem limite). Chunk/buffer por transferência.", Font = Design.Ui(9f), ForeColor = Design.Faint, BackColor = Design.Panel, Location = new Point(28, sy), Size = new Size(980, 20) }); sy += 30;

        var saveSettings = MakeButton("Salvar configurações", 28, sy, 200, 40, true);
        saveSettings.Click += (_, _) => { SaveRemoteSettings(); SaveUiSettings(); AppDialog.Show("Configurações salvas neste PC.", "FastSend", MessageBoxButtons.OK, MessageBoxIcon.Information, this); };
        var resetSettings = MakeButton("Restaurar padrões", 240, sy, 180, 40);
        resetSettings.Click += (_, _) => { _settingAutoUpdate.Checked = true; _settingTray.Checked = true; _settingNotify.Checked = true; _settingStartWithWindows.Checked = false; _settingStartMinimized.Checked = true; _settingOverwrite.Checked = false; _settingRelayEnabled.Checked = false; _settingRelayUrl.Text = ""; _settingStunServer.Text = "stun.l.google.com:19302"; _settingDownloadDir.Text = ""; _speedLimit.Value = 0; SaveRemoteSettings(); SaveUiSettings(); RefreshDiagnosticsPanel(); };
        _tips.SetToolTip(saveSettings, "Salva as configurações neste PC");
        _tips.SetToolTip(resetSettings, "Restaura valores padrão das configurações");
        _settingsCard.Controls.Add(saveSettings); _settingsCard.Controls.Add(resetSettings); sy += 56;

        var advToggle = new DarkCheckBox { Text = "Mostrar configurações avançadas e diagnóstico", Location = new Point(28, sy), Size = new Size(420, 28), Checked = false, BackColor = Design.Panel, ForeColor = Design.Text };
        _settingsCard.Controls.Add(advToggle); sy += 36;

        var advPanel = new Panel { Location = new Point(0, sy), Size = new Size(1040, 360), BackColor = Design.Panel, Visible = false, Name = "AdvPanel" };
        int ay = 0;
        void ALabel(string t, int x, int y, int w = 300) => advPanel.Controls.Add(new Label { Text = t, Font = Design.Ui(9f, FontStyle.Bold), ForeColor = Design.Primary, BackColor = Design.Panel, Location = new Point(x, y), Size = new Size(w, 18) });
        ALabel("SEGURANÇA / TRANSPORTE (REAL)", 28, ay); ay += 24;
        advPanel.Controls.Add(new Label { Text = "Criptografia: AES-128-GCM (obrigatória)  ·  Integridade: SHA-256 (obrigatória)  ·  QUIC: automático com fallback TCP\nRelay/STUN: configuráveis em Rede.  ·  NAT detalhado, perda de pacotes, upload/download e workers: Não disponível no motor atual.", Font = Design.Ui(9.5f), ForeColor = Design.Muted, BackColor = Design.Panel, Location = new Point(28, ay), Size = new Size(980, 40) }); ay += 52;
        ALabel("DIAGNÓSTICO DE REDE", 28, ay); ay += 24;
        _diagLabel = new Label { Name = "DiagLabel", Text = "Clique em Atualizar diagnóstico para coletar dados reais.", Font = Design.Mono(9.5f), ForeColor = Design.Muted, BackColor = Design.Panel2, Location = new Point(28, ay), Size = new Size(984, 170), Padding = new Padding(10) };
        var diagRefresh = MakeButton("Atualizar diagnóstico", 28, ay + 178, 180, 36);
        diagRefresh.Click += (_, _) => RefreshDiagnosticsPanel();
        var diagCopy = MakeButton("Copiar diagnóstico", 220, ay + 178, 180, 36);
        diagCopy.Click += CopyDiagnostics_Click;
        var diagExport = MakeButton("Exportar TXT", 412, ay + 178, 140, 36);
        diagExport.Click += (_, _) => ExportDiagnostics();
        _tips.SetToolTip(diagRefresh, "Coleta estado real de rede, relay e runtime");
        _tips.SetToolTip(diagCopy, "Copia diagnóstico sem segredos");
        _tips.SetToolTip(diagExport, "Exporta diagnóstico para arquivo TXT");
        advPanel.Controls.AddRange(new Control[] { _diagLabel, diagRefresh, diagCopy, diagExport });
        _settingsCard.Controls.Add(advPanel);
        advToggle.CheckedChanged += (_, _) => { advPanel.Visible = advToggle.Checked; LayoutContent(); };

        _settingsCard.Visible = false;
        _content.Controls.Add(_settingsCard);

        _aboutCard = MakeCard(28, 132, 1040, 520);
        _aboutCard.Controls.Add(MakeCardHead("05", "Sobre o FastSend", "Produto, versão e canais oficiais.", "ABOUT", 1040));
        _aboutCard.Controls.Add(new Label { Text = "FastSend envia arquivos direto entre dispositivos, com criptografia ponta a ponta, sem nuvem e sem conta.", Font = Design.Ui(11), ForeColor = Design.Text, BackColor = Design.Panel, Location = new Point(28, 80), Size = new Size(980, 48) });
        _aboutCard.Controls.Add(new Label { Text = $"Versão instalada: v{UpdateService.CurrentVersion}\nAutor/organização: night02 (GitHub)\nRepositório: github.com/{UpdateService.Repo}\nCriptografia: AES-128-GCM + HKDF-SHA256\nIntegridade: SHA-256\nTransporte: QUIC quando disponível, fallback TCP\nDiagnóstico: sem segredos/códigos", Font = Design.Ui(10.5f), ForeColor = Design.Muted, BackColor = Design.Panel, Location = new Point(28, 140), Size = new Size(980, 200) });
        var aboutReleases = MakeButton("Ver releases no GitHub", 28, 340, 220, 40);
        aboutReleases.Click += (_, _) => OpenReleases();
        _aboutCard.Controls.Add(aboutReleases);
        var aboutDiag = MakeButton("Copiar diagnóstico", 260, 340, 220, 40);
        aboutDiag.Click += CopyDiagnostics_Click;
        _aboutCard.Controls.Add(aboutDiag);
        _aboutCard.Visible = false;
        _content.Controls.Add(_aboutCard);

        // Envio
        _sendCard = MakeCard(28, 170, 1000, 336);
        _sendCard.Controls.Add(MakeCardHead("01", "Origem da transferência", "Arraste arquivos/pastas ou escolha pelos botões.", "ENVIO", 1000));
        _source = MakeDropInput(24, 72, 660, Design.FieldHeight, "Arraste arquivos ou pastas aqui...");
        _source.ReadOnly = true;
        _source.Cursor = Cursors.Hand;
        _source.PathsDropped += (_, paths) => ApplyDroppedSource(paths);
        _sendCard.Controls.Add(_source);
        var pickFolder = MakeButton("Escolher pasta", 696, 72, 140, 44);
        pickFolder.Click += PickFolder_Click;
        _tips.SetToolTip(pickFolder, "Selecionar uma pasta para enviar");
        _sendCard.Controls.Add(pickFolder);
        var pickFile = MakeButton("Escolher arquivo", 848, 72, 128, 44);
        pickFile.Click += PickFile_Click;
        _tips.SetToolTip(pickFile, "Selecionar um ou mais arquivos");
        _sendCard.Controls.Add(pickFile);

        _sendCard.Controls.Add(MakeFieldLabel("Porta", 24, 126, 110));
        _port = MakeNumber(24, 150, 110, Design.FieldHeight, 7777, 1024, 65535);
        _sendCard.Controls.Add(_port);
        _sendCard.Controls.Add(MakeFieldLabel("Chunk (MB)", 150, 126, 110));
        _chunk = MakeNumber(150, 150, 110, Design.FieldHeight, 32, 1, 255);
        _sendCard.Controls.Add(_chunk);
        _sendCard.Controls.Add(MakeFieldLabel("Perfil de conexão", 286, 126, 260));
        _profile = MakeCombo(286, 150, 260, Design.FieldHeight);
        _profile.Items.AddRange(new object[] { "LAN / Gigabit", "500 Mbps (recomendado)", "Internet instável" });
        _sendCard.Controls.Add(_profile);
        _hint = new Label
        {
            Text = "500 Mbps: ~56 min para 209 GB",
            Font = Design.Ui(9.5f),
            ForeColor = Design.Accent,
            BackColor = Design.Panel,
            TextAlign = ContentAlignment.MiddleRight,
            Location = new Point(580, 150),
            Size = new Size(210, 44),
        };
        _sendCard.Controls.Add(_hint);

        _sendCard.Controls.Add(MakeFieldLabel("Endereço público / DDNS", 24, 206, 320));
        _publicHost = MakeInput(24, 230, 320, Design.FieldHeight);
        _publicHost.Text = _settings.PublicHost;
        _sendCard.Controls.Add(_publicHost);
        _sendCard.Controls.Add(MakeFieldLabel("Limite MB/s", 345, 206, 120));
        _speedLimit = MakeNumber(360, 230, 90, Design.FieldHeight, _settings.SpeedLimitMb, 0, 1024);
        _sendCard.Controls.Add(_speedLimit);
        _testConnection = MakeButton("Testar conexão", 464, 230, 150, Design.FieldHeight);
        _testConnection.Click += TestConnection_Click;
        _sendCard.Controls.Add(_testConnection);
        _networkStatus = new Label
        {
            Text = "Rede: detectando...",
            Font = Design.Ui(9.5f),
            ForeColor = Design.Muted,
            BackColor = Design.Panel,
            Location = new Point(628, 208),
            Size = new Size(348, 66),
        };
        _sendCard.Controls.Add(_networkStatus);

        _create = MakeButton("Criar convite e hospedar", 646, 286, 330, Design.FieldHeight, true);
        _create.Click += Create_Click;
        _tips.SetToolTip(_create, "Gera código de sala/FS- e inicia hospedagem direta");
        _sendCard.Controls.Add(_create);
        _content.Controls.Add(_sendCard);

        _codeCard = MakeCard(28, 492, 1000, 96);
        _codeCard.Controls.Add(new Label
        {
            Text = "SALA GERADA",
            Font = Design.Ui(9, FontStyle.Bold),
            ForeColor = Design.Accent,
            BackColor = Design.Panel,
            Location = new Point(24, 14),
            Size = new Size(220, 18),
        });
        _roomHint = new Label
        {
            Text = "Mande só os 6 caracteres. O código FS-... completo continua aceito.",
            Font = Design.Ui(9.5f),
            ForeColor = Design.Muted,
            BackColor = Design.Panel,
            Location = new Point(252, 14),
            Size = new Size(720, 18),
        };
        _codeCard.Controls.Add(_roomHint);
        _code = MakeInput(24, 44, 520, Design.FieldHeight);
        _code.Font = Design.Mono(Design.FieldFontSize);
        _code.TextAlign = HorizontalAlignment.Center;
        _codeCard.Controls.Add(_code);
        _copyCode = MakeButton("Copiar sala", 556, 44, 118, Design.FieldHeight);
        _copyCode.Click += (_, _) => { TryCopy(_code.Text); _status.Text = "Código da sala copiado."; };
        _tips.SetToolTip(_copyCode, "Copia o código curto de 6 caracteres");
        _codeCard.Controls.Add(_copyCode);
        _copyFullCode = MakeButton("Copiar FS-...", 684, 44, 128, Design.FieldHeight);
        _copyFullCode.Click += (_, _) => { TryCopy(_currentFullInvite ?? _code.Text); _status.Text = "Convite FS- copiado."; };
        _tips.SetToolTip(_copyFullCode, "Copia o convite completo FS-");
        _codeCard.Controls.Add(_copyFullCode);
        var showRoomQr = MakeButton("QR", 822, 44, 60, Design.FieldHeight);
        showRoomQr.Click += ShowRoomQr_Click;
        _tips.SetToolTip(showRoomQr, "Mostrar QR Code do convite");
        _codeCard.Controls.Add(showRoomQr);
        _revokeRoom = MakeButton("Revogar", 892, 44, 84, Design.FieldHeight);
        _revokeRoom.Font = Design.Ui(9.5f, FontStyle.Bold);
        _revokeRoom.Click += RevokeRoom_Click;
        _tips.SetToolTip(_revokeRoom, "Invalidar a sala atual imediatamente");
        _codeCard.Controls.Add(_revokeRoom);
        _content.Controls.Add(_codeCard);

        // Recebimento
        _recvCard = MakeCard(28, 170, 1000, 388);
        _recvCard.Controls.Add(MakeCardHead("02", "Entrar na sala", "Cole o código recebido e arraste a pasta de destino ou escolha abaixo.", "DOWNLOAD", 1000));
        _recvCard.Controls.Add(MakeFieldLabel("CÓDIGO RECEBIDO · 6 CARACTERES (OU FS-...)", 24, 64, 760));
        _recvCode = MakeInput(24, 88, 760, Design.FieldHeight);
        _recvCode.Font = Design.Mono(Design.FieldFontSize);
        _recvCode.TextAlign = HorizontalAlignment.Center;
        _recvCard.Controls.Add(_recvCode);
        var paste = MakeButton("Colar", 796, 88, 180, Design.FieldHeight);
        paste.Click += Paste_Click;
        _recvCard.Controls.Add(paste);

        _recvCard.Controls.Add(MakeFieldLabel("Salvar em", 24, 142, 620));
        _dest = MakeDropInput(24, 166, 620, Design.FieldHeight, "Arraste a pasta de destino aqui");
        _dest.Text = _settings.DownloadDir ?? "";
        _dest.PathsDropped += (_, paths) => ApplyDroppedDestination(paths);
        _recvCard.Controls.Add(_dest);
        var pickDest = MakeButton("Escolher pasta", 656, 166, 140, Design.FieldHeight);
        pickDest.Click += PickDest_Click;
        _recvCard.Controls.Add(pickDest);
        _force = new DarkCheckBox
        {
            Text = "Sobrescrever",
            ForeColor = Design.Muted,
            BackColor = Design.Panel,
            Font = Design.Ui(10),
            Location = new Point(812, 170),
            Size = new Size(164, 36),
            Checked = _settings.OverwriteDefault,
        };
        _recvCard.Controls.Add(_force);

        _recvCard.Controls.Add(MakeFieldLabel("Conexões", 24, 226, 110));
        _workers = MakeNumber(24, 250, 110, Design.FieldHeight, 12, 1, 32);
        _recvCard.Controls.Add(_workers);
        _recvCard.Controls.Add(MakeFieldLabel("Perfil", 150, 226, 280));
        _recvProfile = MakeCombo(150, 250, 280, Design.FieldHeight);
        _recvProfile.Items.AddRange(new object[] { "LAN / Gigabit", "500 Mbps (recomendado)", "Internet instável" });
        _recvCard.Controls.Add(_recvProfile);
        _download = MakeButton("Baixar agora", 570, 244, 406, 58, true);
        _download.Click += Download_Click;
        _recvCard.Controls.Add(_download);
        _recvCard.Controls.Add(new Label
        {
            Text = "A conexão é direta com o host. Nada passa por servidores ou nuvem.",
            Font = Design.Ui(9),
            ForeColor = Design.Faint,
            BackColor = Design.Panel,
            Location = new Point(24, 324),
            Size = new Size(952, 22),
        });
        _content.Controls.Add(_recvCard);

        // Amigos
        _friendsCard = MakeCard(28, 140, 1000, 520);
        _friendsCard.Controls.Add(MakeCardHead("03", "Sua rede local", "Por nick na LAN ou por código/QR. Sem servidor.", "P2P", 1000));
        _friendsCard.Controls.Add(MakeFieldLabel("CONTATOS", 24, 68, 600));
        _contacts = new ContactList { Location = new Point(24, 92), Size = new Size(600, 210), EmptyText = "Nenhum contato ainda. Gere um convite ou adicione por nick na LAN." };
        _contacts.SelectedIndexChanged += Contact_SelectedIndexChanged;
        _friendsCard.Controls.Add(_contacts);
        _friendsCard.Controls.Add(MakeFieldLabel("PESSOAS POR PERTO · MESMA REDE", 24, 310, 600));
        _nearby = new ContactList { Location = new Point(24, 334), Size = new Size(600, 166), EmptyText = "Nenhum dispositivo FastSend detectado na rede local agora." };
        _nearby.SelectedIndexChanged += Nearby_SelectedIndexChanged;
        _friendsCard.Controls.Add(_nearby);
        _makeFriendInvite = MakeButton("Gerar meu convite + QR", 644, 76, 332, 44, true);
        _makeFriendInvite.Click += MakeFriendInvite_Click;
        _friendsCard.Controls.Add(_makeFriendInvite);
        var sendToFriend = MakeButton("Enviar arquivos", 644, 132, 332, 44);
        sendToFriend.Click += SendToFriend_Click;
        _friendsCard.Controls.Add(sendToFriend);
        _renameFriend = MakeButton("Renomear", 644, 188, 100, 44);
        _renameFriend.Font = Design.Ui(9.5f, FontStyle.Bold);
        _renameFriend.Click += RenameFriend_Click;
        _friendsCard.Controls.Add(_renameFriend);
        _blockFriend = MakeButton("Bloquear", 752, 188, 100, 44);
        _blockFriend.Font = Design.Ui(9.5f, FontStyle.Bold);
        _blockFriend.Click += BlockFriend_Click;
        _friendsCard.Controls.Add(_blockFriend);
        var removeFriend = MakeButton("Remover", 860, 188, 116, 44);
        removeFriend.Font = Design.Ui(9.5f, FontStyle.Bold);
        removeFriend.Click += RemoveFriend_Click;
        _friendsCard.Controls.Add(removeFriend);
        _friendStatus = new Label
        {
            Text = "Selecione um contato ou alguém por perto.",
            Font = Design.Ui(9.5f),
            ForeColor = Design.Muted,
            BackColor = Design.Panel,
            Location = new Point(644, 242),
            Size = new Size(332, 76),
        };
        _friendsCard.Controls.Add(_friendStatus);
        _friendsCard.Controls.Add(MakeFieldLabel("PEDIDO POR NICK", 644, 310, 332));
        _nickFilter = MakeInput(644, 334, 196, 44);
        _nickFilter.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter) { AddByNick_Click(this, EventArgs.Empty); e.SuppressKeyPress = true; }
        };
        _nickFilter.TextChanged += (_, _) => RefreshNearby();
        _friendsCard.Controls.Add(_nickFilter);
        _nickSearch = MakeButton("Adicionar", 848, 334, 128, 44, true);
        _nickSearch.Click += AddByNick_Click;
        _friendsCard.Controls.Add(_nickSearch);
        _resendFriend = MakeButton("Reenviar pedido", 644, 430, 172, 34);
        _resendFriend.Click += ResendFriend_Click;
        _resendFriend.Font = Design.Ui(9.5f, FontStyle.Bold);
        _friendsCard.Controls.Add(_resendFriend);
        _checkFriend = MakeButton("Verificar status", 824, 430, 152, 34);
        _checkFriend.Font = Design.Ui(9.5f, FontStyle.Bold);
        _checkFriend.Click += CheckFriend_Click;
        _friendsCard.Controls.Add(_checkFriend);
        _content.Controls.Add(_friendsCard);

        _addFriendCard = MakeCard(28, 676, 1000, 114);
        _addFriendCard.Controls.Add(new Label
        {
            Text = "ADICIONAR AMIGO",
            Font = Design.Ui(9, FontStyle.Bold),
            ForeColor = Design.Accent,
            BackColor = Design.Panel,
            Location = new Point(24, 14),
            Size = new Size(300, 18),
        });
        _friendCode = MakeInput(24, 40, 700, Design.FieldHeight);
        _friendCode.Font = Design.Mono(Design.FieldFontSize);
        _friendCode.TextAlign = HorizontalAlignment.Center;
        _addFriendCard.Controls.Add(_friendCode);
        _addFriend = MakeButton("Enviar pedido", 740, 40, 236, Design.FieldHeight, true);
        _addFriend.Click += AddFriend_Click;
        _addFriendCard.Controls.Add(_addFriend);
        _content.Controls.Add(_addFriendCard);

        // Perfil local
        _profileCard = MakeCard(28, 140, 1000, 500);
        _profileCard.Controls.Add(MakeCardHead("04", "Identidade local", "Salva apenas neste PC. Serve para amizade e pedidos de conexão.", "PERFIL", 1000));
        _avatar = new AvatarCircle
        {
            Location = new Point(28, 84),
            Size = new Size(112, 112),
            BackColor = Design.ColorFromHex(_avatarColor),
            Text = Initials(_store.Profile.Nickname),
            Font = Design.Ui(22, FontStyle.Bold),
        };
        _profileCard.Controls.Add(_avatar);
        _profileCard.Controls.Add(MakeFieldLabel("Nickname", 164, 84, 360));
        _nickname = MakeInput(164, 110, 360, Design.FieldHeight);
        _nickname.TextAlign = HorizontalAlignment.Center;
        _nickname.Text = _store.Profile.Nickname;
        _profileCard.Controls.Add(_nickname);
        _profileId = new Label
        {
            Text = "ID: " + _store.Profile.ShortId,
            Font = Design.Mono(10),
            ForeColor = Design.Accent2,
            BackColor = Design.Panel,
            Location = new Point(164, 164),
            Size = new Size(360, 30),
        };
        _profileCard.Controls.Add(_profileId);
        _profileCard.Controls.Add(MakeFieldLabel("Cor do avatar", 164, 212, 390));
        for (var i = 0; i < AvatarPalette.Length; i++)
        {
            var color = AvatarPalette[i];
            var swatch = new RoundedButton
            {
                Text = "",
                Location = new Point(164 + i * 50, 244),
                Size = new Size(40, 40),
                Radius = 18,
                Primary = string.Equals(color, _avatarColor, StringComparison.OrdinalIgnoreCase),
                FillColor = Design.ColorFromHex(color),
            };
            swatch.Click += (_, _) =>
            {
                _avatarColor = color;
                _avatar.BackColor = Design.ColorFromHex(color);
                _chipProfile.DotColor = Design.ColorFromHex(color);
                foreach (var child in _profileCard.Controls.OfType<RoundedButton>().Where(b => b.Radius == 18))
                {
                    child.Primary = string.Equals(child.FillColor?.Name, Design.ColorFromHex(color).Name, StringComparison.OrdinalIgnoreCase);
                    child.Invalidate();
                }
            };
            _profileCard.Controls.Add(swatch);
        }
        _saveProfile = MakeButton("Salvar perfil", 164, 316, 200, 44, true);
        _saveProfile.Click += SaveProfile_Click;
        _profileCard.Controls.Add(_saveProfile);
        _profileInvite = MakeButton("Gerar convite de amizade", 380, 316, 240, 44);
        _profileInvite.Click += MakeFriendInvite_Click;
        _profileCard.Controls.Add(_profileInvite);
        _profileStatus = new Label
        {
            Text = "Perfil criado localmente. Nenhuma senha ou conta é necessária.",
            Font = Design.Ui(10),
            ForeColor = Design.Muted,
            BackColor = Design.Panel,
            Location = new Point(28, 400),
            Size = new Size(944, 60),
        };
        _profileCard.Controls.Add(_profileStatus);

        var privacy = new DesignPanel
        {
            Location = new Point(664, 84),
            Size = new Size(308, 276),
            Radius = 10,
            AccentBar = true,
            BackColor = Design.Panel2,
        };
        privacy.Controls.Add(new Label
        {
            Text = "PRIVACIDADE",
            Font = Design.Ui(9.5f, FontStyle.Bold),
            ForeColor = Design.Accent,
            BackColor = Design.Panel2,
            Location = new Point(18, 20),
            Size = new Size(260, 20),
        });
        privacy.Controls.Add(new Label
        {
            Text = "Nada é sincronizado.\nNenhum arquivo é hospedado.\nNenhuma conta é criada.",
            Font = Design.Ui(10),
            ForeColor = Design.Text,
            BackColor = Design.Panel2,
            Location = new Point(18, 52),
            Size = new Size(260, 74),
        });
        privacy.Controls.Add(new Label
        {
            Text = "Seu nick aparece só na sua rede. FSF-... funciona fora dela.",
            Font = Design.Ui(9),
            ForeColor = Design.Muted,
            BackColor = Design.Panel2,
            Location = new Point(18, 142),
            Size = new Size(260, 72),
        });
        privacy.Controls.Add(new Label
        {
            Text = "LOCAL / E2E",
            Font = Design.Mono(9, FontStyle.Bold),
            ForeColor = Design.Accent2,
            BackColor = Design.Panel2,
            Location = new Point(18, 234),
            Size = new Size(260, 22),
        });
        _profileCard.Controls.Add(privacy);
        _content.Controls.Add(_profileCard);

        // Atualizações
        _updateCard = MakeCard(28, 140, 1000, 330);
        _updateCard.Controls.Add(MakeCardHead("05", "Atualizações automáticas", "Build e release gerados no GitHub.", "GITHUB", 1000));
        _updateVersion = new Label
        {
            Text = "Versão instalada: v" + UpdateService.CurrentVersion,
            Font = Design.Ui(16, FontStyle.Bold),
            ForeColor = Design.TextStrong,
            BackColor = Design.Panel,
            Location = new Point(24, 74),
            Size = new Size(500, 32),
        };
        _updateCard.Controls.Add(_updateVersion);
        _updateStatus = new Label
        {
            Text = "Verificando atualizações...",
            Font = Design.Ui(10.5f),
            ForeColor = Design.Muted,
            BackColor = Design.Panel,
            Location = new Point(24, 112),
            Size = new Size(940, 26),
        };
        _updateCard.Controls.Add(_updateStatus);
        _updateCard.Controls.Add(new Label
        {
            Text = "NOTAS DA RELEASE",
            Font = Design.Ui(9, FontStyle.Bold),
            ForeColor = Design.Accent,
            BackColor = Design.Panel,
            Location = new Point(24, 146),
            Size = new Size(320, 18),
        });
        _notes = new DarkInput
        {
            Location = new Point(24, 168),
            Size = new Size(952, 86),
            BackColor = Design.Bg,
            ForeColor = Design.Muted,
            Font = Design.Ui(10.5f),
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
        };
        _updateCard.Controls.Add(_notes);
        _checkUpdate = MakeButton("Verificar agora", 24, 270, 200, 38);
        _checkUpdate.Click += (_, _) => _ = CheckUpdatesAsync(false);
        _updateCard.Controls.Add(_checkUpdate);
        _installUpdate = MakeButton("Instalar atualização", 238, 270, 220, 38, true);
        _installUpdate.Click += (_, _) => InstallPending_Click();
        _updateCard.Controls.Add(_installUpdate);
        var releaseLink = new LinkLabel
        {
            Text = "Ver releases no GitHub",
            Location = new Point(482, 279),
            Size = new Size(220, 24),
            BackColor = Design.Panel,
            LinkColor = Design.Accent2,
            ActiveLinkColor = Design.Warn,
            VisitedLinkColor = Design.Accent2,
        };
        releaseLink.Click += (_, _) => OpenReleases();
        _updateCard.Controls.Add(releaseLink);
        _copyDiagnostics = MakeButton("Copiar diagnóstico", 720, 270, 256, 38);
        _copyDiagnostics.Click += CopyDiagnostics_Click;
        _updateCard.Controls.Add(_copyDiagnostics);
        _content.Controls.Add(_updateCard);

        _historyCard = MakeCard(28, 486, 1000, 216);
        _historyCard.Controls.Add(new Label
        {
            Text = "ÚLTIMAS TRANSFERÊNCIAS",
            Font = Design.Ui(9.5f, FontStyle.Bold),
            ForeColor = Design.Accent,
            BackColor = Design.Panel,
            Location = new Point(24, 20),
            Size = new Size(420, 20),
        });
        _historyCard.Controls.Add(new Label
        {
            Text = "SOMENTE NESTE PC",
            Font = Design.Mono(9, FontStyle.Bold),
            ForeColor = Design.Faint,
            BackColor = Design.Panel,
            Location = new Point(560, 20),
            Size = new Size(180, 20),
            TextAlign = ContentAlignment.MiddleRight,
        });
        _historyAll = MakeButton("Abrir completo", 756, 14, 220, 32);
        _historyAll.Font = Design.Ui(9.5f, FontStyle.Bold);
        _historyAll.Click += (_, _) =>
        {
            using var form = new HistoryForm(_settings);
            form.ShowDialog(this);
            RefreshHistory();
        };
        _historyCard.Controls.Add(_historyAll);
        _historySearch = new DarkInput { Location = new Point(24, 52), Size = new Size(360, 36), Cue = "Buscar por nome, status, data..." };
        _historySearch.TextChanged += (_, _) => RefreshHistory();
        _historyFilter = MakeCombo(396, 52, 180, 36);
        _historyFilter.Items.AddRange(new object[] { "Todos", "Envios", "Downloads", "Concluídos", "Falhas" });
        _historyFilter.SelectedIndex = 0;
        _historyFilter.SelectedIndexChanged += (_, _) => RefreshHistory();
        _historyCard.Controls.Add(_historySearch);
        _historyCard.Controls.Add(_historyFilter);
        _historyList = new DarkInput
        {
            Location = new Point(24, 96),
            Size = new Size(952, 100),
            BackColor = Design.Bg,
            ForeColor = Design.Muted,
            Font = Design.Ui(10.5f),
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
        };
        _historyCard.Controls.Add(_historyList);
        _content.Controls.Add(_historyCard);

        // Progresso
        _progressCard = MakeCard(28, 604, 1000, 320);
        _progressCard.Controls.Add(MakeCardHead("", "Progresso da transferência", "Status real, velocidade e verificação.", "AO VIVO", 1000));
        _file = new Label
        {
            Text = "Nenhuma transferência ativa",
            Font = Design.Ui(13, FontStyle.Bold),
            ForeColor = Design.TextStrong,
            BackColor = Design.Panel,
            Location = new Point(24, 68),
            Size = new Size(952, 24),
            AutoEllipsis = true,
        };
        _progressCard.Controls.Add(_file);
        _progressTrack = new MeterHost { Location = new Point(24, 98), Size = new Size(952, 12) };
        _progressFill = new GradientPanel
        {
            Location = Point.Empty,
            Size = new Size(0, 12),
            Color1 = Design.Accent,
            Color2 = Design.Accent2,
        };
        _progressTrack.Controls.Add(_progressFill);
        _progressCard.Controls.Add(_progressTrack);

        _percent = MakeStat(_progressCard, 24, 120, "0%", "Progresso", 170);
        _done = MakeStat(_progressCard, 214, 120, "—", "Transferido", 220);
        _speed = MakeStat(_progressCard, 454, 120, "—", "Velocidade", 180);
        _eta = MakeStat(_progressCard, 654, 120, "—", "ETA", 150);
        _conns = MakeStat(_progressCard, 824, 120, "0", "Conexões", 140);

        _status = new Label
        {
            Text = "Pronto para enviar ou receber.",
            Font = Design.Ui(10.5f),
            ForeColor = Design.Muted,
            BackColor = Design.Panel,
            Location = new Point(24, 170),
            Size = new Size(620, 22),
            AutoEllipsis = true,
        };
        _progressCard.Controls.Add(_status);
        _pause = MakeButton("Pausar", 652, 164, 150, 34);
        _pause.Click += Pause_Click;
        _tips.SetToolTip(_pause, "Pausar/retomar a transferência atual");
        _progressCard.Controls.Add(_pause);
        _cancel = MakeButton("Cancelar", 812, 164, 150, 34);
        _cancel.Click += Cancel_Click;
        _tips.SetToolTip(_cancel, "Cancelar a transferência atual");
        _progressCard.Controls.Add(_cancel);
        _speedChartLabel = new Label
        {
            Text = "VELOCIDADE EM TEMPO REAL",
            Font = Design.Ui(9, FontStyle.Bold),
            ForeColor = Design.Primary,
            BackColor = Design.Panel,
            Location = new Point(24, 206),
            Size = new Size(260, 18),
        };
        _progressCard.Controls.Add(_speedChartLabel);
        _speedChart = new SpeedChart { Location = new Point(24, 228), Size = new Size(640, 76) };
        _progressCard.Controls.Add(_speedChart);
        var metrics = new Label
        {
            Name = "TransferMetrics",
            Text = "Transporte: —\nRTT: Não medido\nVerificação SHA-256: aguardando\nPerda/NAT/workers: Não disponível",
            Font = Design.Ui(9),
            ForeColor = Design.Muted,
            BackColor = Design.Panel,
            Location = new Point(680, 228),
            Size = new Size(332, 76),
        };
        _progressCard.Controls.Add(metrics);
        _content.Controls.Add(_progressCard);

        _profile.SelectedIndexChanged += (_, _) => ApplyProfile(_profile.SelectedIndex);
        _recvProfile.SelectedIndexChanged += (_, _) => ApplyProfile(_recvProfile.SelectedIndex);
        _profile.SelectedIndex = 1;
        _recvProfile.SelectedIndex = 1;
        ApplyProfile(1);

        _discovery = DiscoveryService.Start(_store);
        _discovery.Updated = () => Ui(RefreshNearby);
        _friends = FriendService.Start(
            _store,
            CtrlProto.ControlPort,
            AskFriendRequestAsync,
            AskConnectAsync,
            OnFriendInvite,
            code => _rooms.Find(code) ?? _discovery.FindRoom(code));
        _friends.PublicHost = _settings.PublicHost;
        RefreshContacts();
        RefreshNearby();
        RefreshProfile();
        RefreshHistory();
        UpdateNetworkStatus();
        SetupTray();

        _pause.Enabled = false;
        _cancel.Enabled = false;
        _revokeRoom.Enabled = false;

        _roomTimer.Tick += (_, _) => RefreshRoomTimer();
        _roomTimer.Start();
        _presenceTimer.Tick += (_, _) => _ = RefreshPresenceAsync();
        _presenceTimer.Start();

        ShowSection(0);
        var version = UpdateService.CurrentVersion;
        var firstRunThisVersion = !string.Equals(_settings.LastSeenVersion, version, StringComparison.OrdinalIgnoreCase);

        if (_startMinimized)
        {
            ShowInTaskbar = false;
            WindowState = FormWindowState.Minimized;
            Opacity = 0;
        }

        Load += async (_, _) =>
        {
            if (_startMinimized)
            {
                Hide();
                Opacity = 1;
                _tray?.ShowBalloonTip(1500, "FastSend", "FastSend ativo na bandeja. Serviço de amigos rodando.", ToolTipIcon.Info);
            }

            _friendStatus.Text = _friends.Listening
                ? $"Serviço de amizade ativo na porta {CtrlProto.ControlPort}."
                : $"Serviço de amizade indisponível (porta {CtrlProto.ControlPort} ocupada).";
            RefreshFriendStatus();
            if (_settings.AutoCheckUpdates) await CheckUpdatesAsync(true);
            else _updateStatus.Text = "Verificação automática desativada nas configurações.";
            if (firstRunThisVersion)
            {
                Ui(() =>
                {
                    if (_notes.Text.StartsWith("Nenhuma atualização", StringComparison.OrdinalIgnoreCase) ||
                        _notes.Text.StartsWith("Não foi possível", StringComparison.OrdinalIgnoreCase) ||
                        string.IsNullOrWhiteSpace(_notes.Text))
                    {
                        _notes.Text = WhatsNew.Text(version);
                        _updateStatus.Text = "Novidades nesta versão. " + _updateStatus.Text;
                    }
                });
                _settings.MarkVersionSeen(version);
            }
            Ui(UpdateNetworkStatus);
            Ui(RefreshDiagnosticsPanel);
        };
        LayoutContent();
    }

    // ---------- Navegação ----------

    private void ShowSection(int index)
    {
        _navHome.Active = index == 0;
        _navTransfers.Active = index == 1;
        _navFriends.Active = index == 2;
        _navHistory.Active = index == 3;
        _navSettings.Active = index == 4;
        _navAbout.Active = index == 5;
        foreach (var nav in new[] { _navHome, _navTransfers, _navFriends, _navHistory, _navSettings, _navAbout }) nav.Invalidate();

        (_eyebrow.Text, _heading.Text, _subtitle.Text) = index switch
        {
            0 => ("INÍCIO", "Envie arquivos com velocidade e segurança.", "Transferência direta, criptografia real e controle total da sua conexão."),
            1 => ("TRANSFERÊNCIAS", "Envie ou receba arquivos", "Convites FS-/FSF-, salas seguras, retomada e verificação de integridade."),
            2 => ("AMIGOS", "Sua rede de confiança", "Adicione por nick na LAN ou por convite FSF- com aprovação explícita."),
            3 => ("HISTÓRICO", "Transferências neste PC", "Registros locais reais. Nada é enviado para nuvem."),
            4 => ("CONFIGURAÇÕES", "Controle real do FastSend", "Ajustes aplicáveis ao motor atual, sem opções simuladas."),
            _ => ("SOBRE", "FastSend", "Produto, versão, segurança e diagnóstico."),
        };

        _modeSend.Visible = index == 1;
        _modeRecv.Visible = index == 1;
        _homeCard.Visible = index == 0;
        _sendCard.Visible = index == 1 && _showSendMode;
        _codeCard.Visible = index == 1 && _showSendMode;
        _recvCard.Visible = index == 1 && !_showSendMode;
        _progressCard.Visible = index == 1 || _busy;
        _friendsCard.Visible = index == 2;
        _addFriendCard.Visible = index == 2;
        _profileCard.Visible = index == 4;
        _updateCard.Visible = index == 4;
        _settingsCard.Visible = index == 4;
        _historyCard.Visible = index == 3;
        _aboutCard.Visible = index == 5;
        LayoutContent();
    }

    private void SetTransferMode(bool send)
    {
        _showSendMode = send;
        _modeSend.Primary = send;
        _modeRecv.Primary = !send;
        _modeSend.Invalidate();
        _modeRecv.Invalidate();
        if (_homeCard != null && !_homeCard.IsDisposed)
        {
            _sendCard.Visible = _navTransfers.Active && send;
            _codeCard.Visible = _navTransfers.Active && send;
            _recvCard.Visible = _navTransfers.Active && !send;
            LayoutContent();
        }
    }

    private void LayoutContent()
    {
        var w = Math.Max(980, _content.ClientSize.Width - 56);
        var cardW = Math.Min(1120, w);
        void Place(Control c, int x, int y, int cw, int h) { c.Location = new Point(x, y); c.Size = new Size(cw, h); }
        Place(_homeCard, 28, 132, cardW, 640);
        _modeSend.Location = new Point(28, 132);
        _modeRecv.Location = new Point(156, 132);
        Place(_sendCard, 28, 178, cardW, 360);
        Place(_codeCard, 28, 554, cardW, 96);
        Place(_recvCard, 28, 178, cardW, 388);
        Place(_progressCard, 28, _showSendMode ? 666 : 582, cardW, 320);
        Place(_friendsCard, 28, 132, cardW, 560);
        Place(_addFriendCard, 28, 708, cardW, 114);
        Place(_historyCard, 28, 132, cardW, Math.Max(420, _content.ClientSize.Height - 180));
        Place(_updateCard, 28, 132, cardW, 340);
        Place(_profileCard, 28, 488, cardW, 420);
        var adv = _settingsCard.Controls.Find("AdvPanel", false).FirstOrDefault();
        var settingsH = (adv?.Visible == true) ? Math.Max(920, adv.Top + adv.Height + 40) : 700;
        Place(_settingsCard, 28, 132, cardW, settingsH);
        Place(_aboutCard, 28, 132, cardW, 520);
        var bottom = 760;
        if (_homeCard.Visible) bottom = _homeCard.Bottom;
        if (_progressCard.Visible) bottom = Math.Max(bottom, _progressCard.Bottom);
        if (_friendsCard.Visible) bottom = Math.Max(bottom, _addFriendCard.Bottom);
        if (_historyCard.Visible) bottom = Math.Max(bottom, _historyCard.Bottom);
        if (_settingsCard.Visible) bottom = Math.Max(bottom, _settingsCard.Bottom);
        if (_aboutCard.Visible) bottom = Math.Max(bottom, _aboutCard.Bottom);
        _content.AutoScrollMinSize = new Size(cardW + 56, bottom + 40);
        LayoutSettingsCard(cardW);
        LayoutHomeCard(cardW);
        LayoutTransferCards(cardW);
        LayoutFriendsCard(cardW);
        LayoutHistoryCard(cardW);
        if (_recentTransfers != null) _recentTransfers.Width = Math.Max(300, _homeCard.Width - 56);
    }

    private void LayoutSettingsCard(int cardW)
    {
        if (_settingsCard == null || _settingsCard.IsDisposed) return;
        var pad = 28;
        var innerW = Math.Max(300, cardW - pad * 2);
        var halfW = (innerW - 12) / 2;
        var rightX = pad + halfW + 12;

        foreach (Control c in _settingsCard.Controls)
        {
            if (c.Name == "DdnsMirror") c.Width = Math.Min(420, innerW);
            if (c == _settingRelayUrl) { c.Location = new Point(pad, c.Location.Y); c.Width = halfW; }
            if (c == _settingStunServer) { c.Location = new Point(rightX, c.Location.Y); c.Width = innerW - halfW - 12; }
            if (c == _settingDownloadDir) c.Width = Math.Max(240, innerW - 420);
            if (c.Name == "AdvPanel") c.Width = cardW;
            if (c is Label l && l.Font.Size <= 9.6f && l.Location.X >= pad && l.Width > innerW - 40 && l.Height <= 60)
                l.Width = innerW;
        }

        foreach (Control c in _settingsCard.Controls)
        {
            if (c is Button b && b.Text == "Escolher" && _settingDownloadDir != null)
                b.Location = new Point(_settingDownloadDir.Right + 8, _settingDownloadDir.Top);
            if (c is DarkCheckBox cb && cb.Text.Contains("Sobrescrever arquivos existentes") && _settingDownloadDir != null)
            {
                var x = Math.Max(_settingDownloadDir.Right + 110, rightX);
                cb.Location = new Point(x, _settingDownloadDir.Top + 4);
                cb.Width = Math.Min(300, Math.Max(180, cardW - x - 24));
            }
            if (c is Label l && l.Text.ToUpperInvariant().Contains("SERVIDOR STUN")) l.Location = new Point(rightX, l.Location.Y);
        }

        var adv = _settingsCard.Controls.Find("AdvPanel", false).FirstOrDefault() as Panel;
        if (adv != null)
        {
            adv.Width = cardW;
            foreach (Control c in adv.Controls)
            {
                if (c == _diagLabel) c.Width = innerW;
                if (c is Label l && l != _diagLabel && l.Location.X >= pad) l.Width = Math.Min(innerW, l.MaximumSize.Width > 0 ? Math.Min(innerW, l.MaximumSize.Width) : innerW);
                if (c is Button b && b.Text == "Atualizar diagnóstico") b.Location = new Point(pad, b.Location.Y);
                if (c is Button b2 && b2.Text == "Copiar diagnóstico") b2.Location = new Point(220, b2.Location.Y);
                if (c is Button b3 && b3.Text == "Exportar TXT") b3.Location = new Point(412, b3.Location.Y);
            }
        }
    }

    private void LayoutHomeCard(int cardW)
    {
        if (_homeCard == null || _homeCard.IsDisposed) return;
        var pad = 28;
        var inner = cardW - pad * 2;
        foreach (Control c in _homeCard.Controls)
        {
            if (c is DropInput di) di.Width = inner;
            if (c is FlowLayoutPanel fl && fl == _recentTransfers) { fl.Width = inner; fl.Height = Math.Max(100, _homeCard.Height - fl.Top - 24); }
            if (c is Label l && l.Font.Size >= 18f) l.Width = inner;
            if (c is Label l2 && l2.Text.StartsWith("Sem nuvem")) l2.Width = inner;
            if (c is Label l3 && l3.Text == "TRANSFERÊNCIAS RECENTES") l3.Width = inner;
        }
        // feature cards - 4 columns
        var feats = _homeCard.Controls.OfType<DesignPanel>().Where(p => p.Height == 78 && p.Width <= 260).ToList();
        if (feats.Count == 4)
        {
            var gap = 12;
            var fw = (inner - gap * 3) / 4;
            for (int i = 0; i < 4; i++)
            {
                feats[i].Location = new Point(pad + i * (fw + gap), feats[i].Top);
                feats[i].Width = fw;
                foreach (Control child in feats[i].Controls) if (child is Label cl) cl.Width = fw - 28;
            }
        }
        if (_recentTransfers != null)
        {
            foreach (Control row in _recentTransfers.Controls)
            {
                if (row is DesignPanel rp) { rp.Width = Math.Max(300, _recentTransfers.Width - 24); foreach (Control child in rp.Controls) if (child is Label rl && rl.TextAlign == ContentAlignment.MiddleRight) { rl.Left = rp.Width - 250; } }
            }
        }
    }

    private void LayoutTransferCards(int cardW)
    {
        var inner = cardW - 48;
        if (_sendCard is { IsDisposed: false })
        {
            foreach (Control c in _sendCard.Controls)
            {
                if (c == _source) c.Width = Math.Max(280, inner - 300);
                if (c is Button b && b.Text == "Escolher pasta" && c.Parent == _sendCard && c.Location.Y < 120) b.Location = new Point(_source.Right + 12, _source.Top);
                if (c is Button b2 && b2.Text == "Escolher arquivo" && c.Parent == _sendCard) b2.Location = new Point(_source.Right + 164, _source.Top);
                if (c == _hint) { c.Width = Math.Max(120, cardW - 640); c.Left = Math.Max(560, cardW - c.Width - 24); }
                if (c == _networkStatus) { c.Width = Math.Max(160, cardW - 648); c.Left = 628; }
                if (c == _create) { c.Left = Math.Max(24, cardW - c.Width - 24); }
            }
        }
        if (_codeCard is { IsDisposed: false })
        {
            foreach (Control c in _codeCard.Controls)
            {
                if (c == _code) c.Width = Math.Max(260, cardW - 500);
                if (c == _copyCode) c.Left = _code.Right + 12;
                if (c == _copyFullCode) c.Left = _copyCode.Right + 10;
                if (c is Button qb && qb.Text == "QR") qb.Left = _copyFullCode.Right + 10;
                if (c == _revokeRoom) c.Left = (cardW - 108);
                if (c == _roomHint) c.Width = Math.Max(200, cardW - 280);
            }
        }
        if (_recvCard is { IsDisposed: false })
        {
            foreach (Control c in _recvCard.Controls)
            {
                if (c == _recvCode) c.Width = Math.Max(260, cardW - 240);
                if (c is Button pb && pb.Text == "Colar" && c.Parent == _recvCard) pb.Left = _recvCode.Right + 12;
                if (c == _dest) c.Width = Math.Max(260, cardW - 380);
                if (c is Button db && db.Text == "Escolher pasta" && c.Parent == _recvCard && c.Location.Y > 140) db.Left = _dest.Right + 12;
                if (c == _force) c.Left = _dest.Right + 164;
                if (c == _download) { c.Width = Math.Max(260, cardW - 594); c.Left = Math.Max(570, cardW - c.Width - 24); }
                if (c is Label l && l.Text.StartsWith("A conexão é direta")) l.Width = Math.Max(200, cardW - 48);
            }
        }
        if (_progressCard is { IsDisposed: false })
        {
            foreach (Control c in _progressCard.Controls)
            {
                if (c == _file) c.Width = cardW - 48;
                if (c == _progressTrack) c.Width = cardW - 48;
                if (c == _status) c.Width = Math.Max(200, cardW - 380);
                if (c == _pause) c.Left = cardW - 372;
                if (c == _cancel) c.Left = cardW - 212;
                if (c == _speedChart) c.Width = Math.Max(300, cardW - 420);
                if (c.Name == "TransferMetrics") { c.Left = _speedChart.Right + 16; c.Width = Math.Max(180, cardW - c.Left - 24); }
            }
        }
    }

    private void LayoutFriendsCard(int cardW)
    {
        var inner = cardW - 48;
        var rightW = Math.Max(280, Math.Min(360, cardW / 3));
        var rightX = cardW - rightW - 24;
        var leftW = Math.Max(280, rightX - 36);
        if (_friendsCard is { IsDisposed: false })
        {
            foreach (Control c in _friendsCard.Controls)
            {
                if (c == _contacts) { c.Width = leftW; c.Height = 230; }
                if (c == _nearby) { c.Width = leftW; c.Top = 360; c.Height = Math.Max(120, _friendsCard.Height - 384); }
                if (c is Label l && l.Text.Contains("PESSOAS POR PERTO")) { l.Top = 336; l.Width = leftW; }
                if (c == _makeFriendInvite) { c.Left = rightX; c.Width = rightW; }
                if (c is Button b && b.Text == "Enviar arquivos" && c.Parent == _friendsCard) { b.Left = rightX; b.Width = rightW; }
                if (c == _renameFriend) { c.Left = rightX; c.Width = (rightW - 8) / 3; }
                if (c == _blockFriend) { c.Left = _renameFriend.Right + 4; c.Width = (rightW - 8) / 3; }
                if (c is Button rb && rb.Text == "Remover" && c.Parent == _friendsCard) { rb.Left = _blockFriend.Right + 4; rb.Width = rightW - (_blockFriend.Right - rightX) - 4; }
                if (c == _friendStatus) { c.Left = rightX; c.Width = rightW; }
                if (c is Label nl && nl.Text == "PEDIDO POR NICK") { nl.Left = rightX; nl.Width = rightW; nl.Top = 336; }
                if (c == _nickFilter) { c.Left = rightX; c.Width = rightW - 136; c.Top = 360; }
                if (c == _nickSearch) { c.Left = _nickFilter.Right + 8; c.Top = 360; c.Width = 128; }
                if (c == _resendFriend) { c.Left = rightX; c.Top = _nickFilter.Bottom + 12; c.Width = (rightW - 8) / 2; }
                if (c == _checkFriend) { c.Left = _resendFriend.Right + 8; c.Top = _nickFilter.Bottom + 12; c.Width = rightW - _resendFriend.Width - 8; }
                if (c is Label cl && cl.Text == "CONTATOS") cl.Width = leftW;
            }
        }
        if (_addFriendCard is { IsDisposed: false })
        {
            foreach (Control c in _addFriendCard.Controls)
            {
                if (c == _friendCode) c.Width = Math.Max(260, cardW - 320);
                if (c == _addFriend) c.Left = _friendCode.Right + 16;
            }
        }
    }

    private void LayoutHistoryCard(int cardW)
    {
        if (_historyCard == null || _historyCard.IsDisposed) return;
        var inner = cardW - 48;
        if (_historyList != null) { _historyList.Location = new Point(24, 96); _historyList.Size = new Size(inner, Math.Max(120, _historyCard.Height - 120)); }
        if (_historySearch != null) _historySearch.Width = Math.Min(360, Math.Max(180, cardW - 420));
        if (_historyFilter != null) _historyFilter.Location = new Point((_historySearch?.Right ?? 24) + 12, 52);
        foreach (Control c in _historyCard.Controls)
        {
            if (c == _historyAll) c.Left = cardW - c.Width - 24;
            if (c is Label l && l.Text == "SOMENTE NESTE PC") c.Left = Math.Max(200, cardW - 420);
        }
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

    // ---------- Sala segura ----------

    private void RefreshRoomTimer()
    {
        if (IsDisposed) return;
        Ui(() =>
        {
            if (string.IsNullOrWhiteSpace(_currentRoomCode))
            {
                _roomHint.Text = "Mande só os 6 caracteres. O código FS-... completo continua aceito.";
                _revokeRoom.Enabled = false;
                return;
            }
            var expires = _rooms.ExpiresAt(_currentRoomCode) ?? _discovery.RoomExpiresAt;
            if (expires is null || DateTime.UtcNow >= expires.Value)
            {
                RevokeRoom(silent: true);
                return;
            }
            var left = expires.Value - DateTime.UtcNow;
            _roomHint.Text = $"Sala ativa por mais {Math.Ceiling(left.TotalMinutes):0} min (até {expires.Value.ToLocalTime():HH:mm}). Mande só os 6 caracteres.";
            _revokeRoom.Enabled = true;
        });
    }

    private void RevokeRoom_Click(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_currentRoomCode)) return;
        if (AppDialog.Show("Revogar a sala agora? O convite deixa de valer e o envio é encerrado.",
                "FastSend", MessageBoxButtons.YesNo, MessageBoxIcon.Question, this) == DialogResult.Yes)
            RevokeRoom();
    }

    private void RevokeRoom(bool silent = false)
    {
        var code = _currentRoomCode;
        _discovery.StopRoom();
        if (!string.IsNullOrWhiteSpace(code)) _rooms.Remove(code);
        _sender?.Dispose();
        _sender = null;
        _currentRoomCode = null;
        _currentFullInvite = null;
        _code.Clear();
        _gate.Reset();
        SetPaused(false);
        _revokeRoom.Enabled = false;
        _roomHint.Text = "Mande só os 6 caracteres. O código FS-... completo continua aceito.";
        Ui(() =>
        {
            _status.Text = silent ? "sala expirada" : "sala revogada";
            _chipStatus.Text = "Pronto";
            _chipStatus.DotColor = Design.Success;
        });
    }

    // ---------- Perfil e amigos ----------

    private void RefreshProfile()
    {
        _nickname.Text = _store.Profile.Nickname;
        _profileId.Text = "ID: " + _store.Profile.ShortId;
        _avatar.BackColor = Design.ColorFromHex(_store.Profile.AvatarColor);
        _avatar.Text = Initials(_store.Profile.Nickname);
        _chipProfile.Text = "Perfil: " + _store.Profile.Nickname;
        _chipProfile.DotColor = Design.ColorFromHex(_store.Profile.AvatarColor);
    }

    private void RefreshHistory()
    {
        var query = _historySearch?.Text?.Trim() ?? "";
        var filter = _historyFilter?.SelectedItem?.ToString() ?? "Todos";
        IEnumerable<TransferHistoryItem> q = _settings.History;
        if (!string.IsNullOrWhiteSpace(query))
            q = q.Where(h => (h.Name?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false)
                || (h.Direction?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false)
                || (h.StatusDetail?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false)
                || h.At.ToString("dd/MM/yyyy HH:mm").Contains(query, StringComparison.OrdinalIgnoreCase)
                || (h.Success ? "concluído" : "falha").Contains(query, StringComparison.OrdinalIgnoreCase));
        q = filter switch
        {
            "Envios" => q.Where(h => h.Direction == "envio"),
            "Downloads" => q.Where(h => h.Direction == "download"),
            "Concluídos" => q.Where(h => h.Success),
            "Falhas" => q.Where(h => !h.Success),
            _ => q,
        };
        var items = q.Take(30).ToArray();
        _historyList.Text = items.Length == 0
            ? "Nenhuma transferência registrada para o filtro atual."
            : string.Join(Environment.NewLine, items.Select(h =>
                $"{h.At:dd/MM HH:mm}  ·  {(h.Direction == "envio" ? "↑" : "↓")} {h.Name}  ·  {FormatBytes(h.Bytes)}  ·  {(h.Success ? "concluído" : "falhou")}" +
                (string.IsNullOrWhiteSpace(h.Duration) ? "" : $"  ·  {h.Duration}") +
                (string.IsNullOrWhiteSpace(h.AvgSpeed) ? "" : $"  ·  {h.AvgSpeed}") +
                (string.IsNullOrWhiteSpace(h.Path) ? "" : $"  ·  {h.Path}")));

        if (_recentTransfers == null) return;
        _recentTransfers.SuspendLayout();
        _recentTransfers.Controls.Clear();
        foreach (var h in _settings.History.Take(5))
        {
            var row = new DesignPanel { Size = new Size(Math.Max(300, _recentTransfers.Width - 24), 34), BackColor = Design.Panel2, Radius = 8, AccentBar = false, Margin = new Padding(0, 0, 0, 6) };
            var color = h.Success ? Design.Success : Design.Danger;
            row.Controls.Add(new Label { Text = $"{(h.Direction == "envio" ? "↑" : "↓")} {h.Name}", Font = Design.Ui(9.5f, FontStyle.Bold), ForeColor = Design.Text, BackColor = Design.Panel2, Location = new Point(10, 7), Size = new Size(row.Width - 280, 20) });
            row.Controls.Add(new Label { Text = $"{FormatBytes(h.Bytes)} · {(h.Success ? "concluído" : "falhou")}", Font = Design.Ui(9f), ForeColor = color, BackColor = Design.Panel2, Location = new Point(row.Width - 250, 7), Size = new Size(240, 20), TextAlign = ContentAlignment.MiddleRight });
            _recentTransfers.Controls.Add(row);
        }
        if (_recentTransfers.Controls.Count == 0)
            _recentTransfers.Controls.Add(new Label { Text = "Nenhuma transferência recente.", ForeColor = Design.Muted, BackColor = Design.Panel, AutoSize = true });
        _recentTransfers.ResumeLayout();
    }

    private void RefreshContacts()
    {
        _contacts.Items.Clear();
        foreach (var contact in _store.Contacts)
            _contacts.Items.Add(_presence.TryGetValue(contact.Id, out var online) ? contact with { Online = online } : contact);
        if (_contacts.Items.Count > 0) _contacts.SelectedIndex = 0;
        else RefreshFriendStatus();
    }

    private void Contact_SelectedIndexChanged(object? sender, EventArgs e) => RefreshFriendStatus();

    private async Task RefreshPresenceAsync()
    {
        if (IsDisposed || _updating) return;
        var contacts = _store.Contacts.Where(c => !c.Blocked).ToArray();
        if (contacts.Length == 0) return;
        foreach (var contact in contacts)
        {
            try
            {
                var (online, _) = await _friends.PingContactAsync(contact);
                _presence[contact.Id] = online;
            }
            catch
            {
                _presence[contact.Id] = false;
            }
        }
        Ui(() =>
        {
            if (IsDisposed) return;
            RefreshContacts();
            RefreshFriendStatus();
        });
    }

    private void RefreshFriendStatus()
    {
        if (_contacts.SelectedItem is not Contact contact)
        {
            _friendStatus.Text = _settings.PendingRequests.Count > 0
                ? $"{_settings.PendingRequests.Count} pedido(s) pendente(s). Use “Reenviar pedido”."
                : "Selecione um contato para enviar arquivos.";
            _renameFriend.Enabled = false;
            _blockFriend.Enabled = false;
            return;
        }

        _renameFriend.Enabled = true;
        _blockFriend.Enabled = true;
        var endpoints = string.Join(", ", contact.Endpoints.Take(3).Select(e => e.Host));
        var state = contact.Blocked
            ? "bloqueado neste PC"
            : contact.Online switch
            {
                true => "online",
                false => "offline",
                _ => "presença desconhecida",
            };
        var alias = string.IsNullOrWhiteSpace(contact.Alias) ? "sem apelido local" : "apelido: " + contact.Alias;
        _friendStatus.Text =
            $"{contact.DisplayName} · {state} · {alias}\n" +
            $"Chave: {CtrlProto.KeyId(contact.Secret)}\n" +
            $"Endereços: {endpoints}";
        _renameFriend.Enabled = true;
        _blockFriend.Text = contact.Blocked ? "Desbloquear" : "Bloquear";
    }

    private void UpdateNetworkStatus()
    {
        var report = RemoteAccess.Inspect();
        _chipNetwork.Text = report.TailscaleDetected
            ? "Rede: Tailscale"
            : report.HasPublic ? "Rede: público" : "Rede: local";
        _chipNetwork.DotColor = report.TailscaleDetected || report.HasPublic
            ? Design.Success : Design.Warn;
        _networkStatus.Text = report.Summary;
        _networkStatus.ForeColor = report.TailscaleDetected || report.HasPublic
            ? Design.Success : Design.Warn;
        if (_sidebarStatus != null)
        {
            var online = _friends?.Listening == true ? "Online" : "Offline";
            var conn = report.TailscaleDetected ? "Tailscale" : report.HasPublic ? "Público" : report.HasPrivate ? "Rede local" : "Indisponível";
            var internet = report.HasPublic || report.HasPrivate || report.TailscaleDetected ? "Detectada" : "Não detectada";
            _sidebarStatus.Text = $"Status: {online}\nConexão: {conn}\nInternet: {internet}\nTransporte: {_lastTransferTransport ?? "—"}\nRTT: {(_lastTransferRttMs > 0 ? _lastTransferRttMs.ToString("0") + " ms" : "Não disponível")}\nVersão: v{UpdateService.CurrentVersion}";
        }
    }

    private async void TestConnection_Click(object? sender, EventArgs e)
    {
        if (_busy) return;
        SaveRemoteSettings();
        _testConnection.Enabled = false;
        _networkStatus.Text = "Testando portas...";
        try
        {
            // A porta de transferência só abre ao criar o convite; o teste usa a
            // porta de controle, que está sempre ativa, para validar o caminho.
            var control = RemoteAccess.BuildEndpoints(CtrlProto.ControlPort, _settings.PublicHost);
            var friend = await RemoteAccess.ProbeAsync(control, TimeSpan.FromSeconds(3));
            _networkStatus.Text = friend.Ok
                ? $"OK: {friend.Message} Transferência abre na porta {(int)_port.Value} ao gerar o convite."
                : $"Falha: {friend.Message} Verifique firewall, Tailscale ou port forwarding.";
            _networkStatus.ForeColor = friend.Ok ? Design.Success : Design.Danger;
        }
        finally
        {
            _testConnection.Enabled = true;
        }
    }

    private async void CheckFriend_Click(object? sender, EventArgs e)
    {
        if (_contacts.SelectedItem is not Contact contact) return;
        _checkFriend.Enabled = false;
        _friendStatus.Text = "Verificando " + contact.Name + "...";
        var (online, message) = await _friends.PingContactAsync(contact);
        _presence[contact.Id] = online;
        RefreshContacts();
        _friendStatus.Text = $"{(online ? "● online" : "● offline")} — {message}\n" +
                             $"Chave: {CtrlProto.KeyId(contact.Secret)}";
        _friendStatus.ForeColor = online ? Design.Success : Design.Warn;
        _checkFriend.Enabled = true;
    }

    private async void ResendFriend_Click(object? sender, EventArgs e)
    {
        if (_busy) return;
        _settings.PrunePending();
        if (_settings.PendingRequests.Count == 0)
        {
            AppDialog.Show("Nenhum pedido pendente.", "FastSend", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        _busy = true;
        _resendFriend.Enabled = false;
        foreach (var pending in _settings.PendingRequests.ToList())
        {
            try
            {
                var peer = await _friends.SendFriendRequestAsync(FriendCode.Parse(pending.Code));
                _settings.RemovePending(pending.Code);
                _friendStatus.Text = "Pedido aceito por " + peer.Nickname + ".";
                _friendStatus.ForeColor = Design.Success;
                RefreshContacts();
            }
            catch (Exception ex)
            {
                _friendStatus.Text = "Falha ao reenviar para " + pending.Name + ": " + ex.Message;
                _friendStatus.ForeColor = Design.Warn;
            }
        }
        _busy = false;
        _resendFriend.Enabled = true;
    }

    private void SaveRemoteSettings()
    {
        _settings.PublicHost = _publicHost.Text.Trim();
        _settings.SpeedLimitMb = (int)_speedLimit.Value;
        _settings.Save();
        _friends.PublicHost = _settings.PublicHost;
        var mirror = _settingsCard.Controls.Find("DdnsMirror", true).FirstOrDefault() as Label;
        if (mirror != null) mirror.Text = string.IsNullOrWhiteSpace(_settings.PublicHost) ? "Não configurado (configure em Transferências > Enviar)" : _settings.PublicHost;
    }

    private void SaveUiSettings()
    {
        _settings.AutoCheckUpdates = _settingAutoUpdate.Checked;
        _settings.MinimizeToTray = _settingTray.Checked;
        _settings.NotifyOnComplete = _settingNotify.Checked;
        _settings.OverwriteDefault = _settingOverwrite.Checked;
        _settings.StartWithWindows = _settingStartWithWindows.Checked;
        _settings.StartMinimized = _settingStartMinimized.Checked;
        _settings.DownloadDir = string.IsNullOrWhiteSpace(_settingDownloadDir.Text) ? null : _settingDownloadDir.Text.Trim();
        _settings.RelayEnabled = _settingRelayEnabled.Checked;
        _settings.RelayUrl = _settingRelayUrl.Text.Trim();
        _settings.StunServer = string.IsNullOrWhiteSpace(_settingStunServer.Text) ? "stun.l.google.com:19302" : _settingStunServer.Text.Trim();

        try
        {
            StartupService.Sync(_settings.StartWithWindows, _settings.StartMinimized);
        }
        catch (Exception ex)
        {
            _settings.StartWithWindows = StartupService.IsEnabled();
            _settingStartWithWindows.Checked = _settings.StartWithWindows;
            AppDialog.Show("Não foi possível atualizar a inicialização com o Windows:\n" + ex.Message, "FastSend", MessageBoxButtons.OK, MessageBoxIcon.Warning, this);
        }

        _settings.Save();
        _force.Checked = _settings.OverwriteDefault;
        if (!string.IsNullOrWhiteSpace(_settings.DownloadDir) && string.IsNullOrWhiteSpace(_dest.Text))
            _dest.Text = _settings.DownloadDir;
    }

    private void RefreshDiagnosticsPanel()
    {
        var net = RemoteAccess.Inspect();
        var quic = NetHelpers.IsQuicSupported ? "Suportado pelo runtime" : "Não suportado (fallback TCP)";
        var tcp = "Disponível (porta 7777 transferência / 7778 controle)";
        var relay = _settings.RelayEnabled
            ? (string.IsNullOrWhiteSpace(_settings.RelayUrl) ? "Ativado, mas URL não configurada" : $"Configurado ({_settings.RelayUrl.Trim()})")
            : "Desativado";
        var nat = "Não disponível (detecção NAT não exposta)";
        var loss = "Não disponível (não medido pelo motor)";
        var updown = "Não disponível (medição não implementada)";
        var rtt = _lastTransferRttMs > 0 ? _lastTransferRttMs.ToString("0") + " ms (última transferência)" : "Não medido";
        var workers = "Não disponível (não exposto pelo motor)";
        var tail = net.TailscaleDetected ? $"Detectado ({net.TailscaleIp})" : "Não detectado";
        var stun = string.IsNullOrWhiteSpace(_settings.StunServer) ? "Não configurado" : _settings.StunServer.Trim();
        _diagLabel.Text =
            $"Status TCP: {tcp}\n" +
            $"Status QUIC: {quic}\n" +
            $"Latência/RTT: {rtt}\n" +
            $"Tipo de NAT: {nat}\n" +
            $"Perda de pacotes: {loss}\n" +
            $"Velocidade upload/download: {updown}\n" +
            $"Status Tailscale: {tail}\n" +
            $"Status relay: {relay}\n" +
            $"STUN: {stun}\n" +
            $"IP privado: {(net.HasPrivate ? "detectado" : "não detectado")} | IP público: {(net.HasPublic ? "detectado" : "não detectado")}\n" +
            $"Workers ativos: {workers}\n" +
            $"Resumo: {net.Summary}";
    }

    private void ExportDiagnostics()
    {
        try
        {
            using var sfd = new SaveFileDialog { Filter = "Texto|*.txt", FileName = "fastsend-diagnostico.txt" };
            if (sfd.ShowDialog(this) != DialogResult.OK) return;
            File.WriteAllText(sfd.FileName, DiagnosticsService.Build(_store, _friends, _settings, _lastTransferTransport, _lastTransferRttMs));
            AppDialog.Show("Diagnóstico exportado.", "FastSend", MessageBoxButtons.OK, MessageBoxIcon.Information, this);
        }
        catch (Exception ex) { Fail(ex, "Erro ao exportar diagnóstico"); }
    }

    private void SetupTray()
    {
        _tray = new NotifyIcon
        {
            Text = "FastSend",
            Icon = CreateTrayIcon(),
            Visible = true,
        };
        var menu = new ContextMenuStrip
        {
            BackColor = Design.Panel,
            ForeColor = Design.Text,
            RenderMode = ToolStripRenderMode.System,
        };
        menu.Items.Add("Abrir FastSend", null, (_, _) => RestoreFromTray());
        menu.Items.Add("Sair", null, (_, _) => ExitApplication());
        _tray.ContextMenuStrip = menu;
        _tray.DoubleClick += (_, _) => RestoreFromTray();
    }

    private void RestoreFromTray()
    {
        ShowInTaskbar = true;
        Show();
        WindowState = FormWindowState.Normal;
        BringToFront();
    }

    private void ExitApplication()
    {
        _allowClose = true;
        Close();
    }

    private static Icon CreateTrayIcon()
    {
        using var bitmap = new Bitmap(32, 32);
        using var g = Graphics.FromImage(bitmap);
        g.Clear(Design.Bg);
        using var brush = new SolidBrush(Design.Accent);
        g.FillEllipse(brush, 2, 2, 28, 28);
        TextRenderer.DrawText(g, "F", Design.Ui(18, FontStyle.Bold),
            new Rectangle(2, 2, 28, 28), Design.OnAccent,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        return Icon.FromHandle(bitmap.GetHicon());
    }

    private void SaveProfile_Click(object? sender, EventArgs e)
    {
        try
        {
            _store.UpdateProfile(_nickname.Text, _avatarColor);
            RefreshProfile();
            _profileStatus.Text = "Perfil salvo neste PC: " + _store.Profile.Nickname + " (" + _store.Profile.ShortId + ").";
            _profileStatus.ForeColor = Design.Success;
        }
        catch (Exception ex)
        {
            Fail(ex, "Erro ao salvar perfil");
        }
    }

    private void MakeFriendInvite_Click(object? sender, EventArgs e)
    {
        if (!_friends.Listening)
        {
            _friendStatus.Text = $"Não é possível gerar convite: porta {CtrlProto.ControlPort} ocupada.";
            return;
        }

        try
        {
            SaveRemoteSettings();
            var token = RandomNumberGenerator.GetBytes(16);
            _store.AddInviteToken(token);
            var code = FriendCode.Build(new FriendInvite(
                _store.Profile.Id,
                _store.Profile.Nickname,
                _store.Profile.AvatarColor,
                CtrlProto.ControlPort,
                RemoteAccess.BuildEndpoints(CtrlProto.ControlPort, _settings.PublicHost),
                token));
            using var form = new QrForm(code, "Convite de amizade");
            form.ShowDialog(this);
            TryCopy(code);
            _friendStatus.Text = "Convite de amizade gerado e copiado. Válido por 7 dias.";
            UpdateNetworkStatus();
        }
        catch (Exception ex)
        {
            Fail(ex, "Erro ao gerar convite de amizade");
        }
    }

    private async void AddFriend_Click(object? sender, EventArgs e)
    {
        if (_busy || _updating) return;
        var raw = _friendCode.Text.Trim();
        if (raw.Length == 0)
        {
            AppDialog.Show("Cole o código FSF-... recebido.", "FastSend", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        FriendInvite invite;
        try { invite = FriendCode.Parse(raw); }
        catch (Exception ex) { Fail(ex, "Código inválido"); return; }

        _settings.AddPending(raw, invite.Name, TimeSpan.FromMinutes(2));
        RefreshFriendStatus();
        _busy = true;
        _addFriend.Enabled = false;
        _addFriend.Text = "Enviando...";
        try
        {
            var peer = await Task.Run(() => _friends.SendFriendRequestAsync(invite));
            _settings.RemovePending(raw);
            RefreshContacts();
            _friendStatus.Text = "Você e " + peer.Nickname + " agora são amigos.";
            _friendStatus.ForeColor = Design.Success;
            AppDialog.Show("Pedido aceito! " + peer.Nickname + " foi adicionado.", "FastSend");
            _friendCode.Clear();
        }
        catch (Exception ex)
        {
            Fail(ex, "Erro ao adicionar amigo");
        }
        finally
        {
            _busy = false;
            _addFriend.Enabled = true;
            _addFriend.Text = "Enviar pedido";
            TryAutoInstallPending();
            TryStartQueuedDownload();
        }
    }

    private async void SendToFriend_Click(object? sender, EventArgs e)
    {
        if (_busy || _updating) return;
        if (_contacts.SelectedItem is not Contact contact)
        {
            AppDialog.Show("Selecione um contato.", "FastSend", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        Archive? archive;
        if (_sourcePaths.Length > 1)
        {
            archive = BuildArchive();
            if (archive is null) return;
        }
        else
        {
            var source = ChooseSource();
            if (source is null) return;
            archive = Archive.FromSource(source);
        }
        _lastTransferPath = Path.GetDirectoryName(archive.Files.First().FullPath) ?? archive.Root;
        _partialPath = null;

        _busy = true;
        _friendStatus.Text = "Pedindo autorização para " + contact.DisplayName + "...";
        _friendStatus.ForeColor = Design.Warn;
        _chipStatus.Text = "Conectando";
        _chipStatus.DotColor = Design.Warn;
        try
        {
            await _friends.SendConnectRequestAsync(contact, archive.DisplayName);

            SaveRemoteSettings();
            SetPaused(false);
            _gate.Reset();
            _sender?.Dispose();
            _pause.Enabled = true;
            _cancel.Enabled = true;
            var port = (int)_port.Value;
            var chunk = (int)_chunk.Value;
            var root = RandomNumberGenerator.GetBytes(16);
            var roomCode = RoomCode.New();
            var relayEnabled = _settings.RelayEnabled && !string.IsNullOrWhiteSpace(_settings.RelayUrl);
            var relaySession = relayEnabled ? roomCode + "-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(8)).ToLowerInvariant() : null;
            var inviteCode = InviteCode.Build(root, port, RemoteAccess.BuildEndpoints(port, _settings.PublicHost), chunk,
                relayEnabled ? _settings.RelayUrl : null, relaySession);
            var bytesPerSecond = _settings.SpeedLimitMb * 1024L * 1024L;

            _sender = await Task.Run(() => Sender.StartAsync(archive, port, root, chunk, OnStatus, bytesPerSecond, _gate,
                relayEnabled ? _settings.RelayUrl : null, relaySession));
            _rooms.Add(roomCode, inviteCode);
            _discovery.PublishRoom(roomCode, inviteCode);
            await _friends.SendInviteAsync(contact, roomCode);

            _currentRoomCode = roomCode;
            _currentFullInvite = inviteCode;
            _code.Text = roomCode;
            TryCopy(roomCode);
            _friendStatus.Text = "Sala enviada para " + contact.Name + ". Aguardando download.";
            _friendStatus.ForeColor = Design.Success;
            AppDialog.Show(contact.Name + " autorizou e recebeu o convite. O download vai começar dele.", "FastSend");
        }
        catch (Exception ex)
        {
            Fail(ex, "Erro ao conectar com amigo");
            _friendStatus.Text = "Não foi possível conectar: " + ex.Message;
            _friendStatus.ForeColor = Design.Danger;
        }
        finally
        {
            _busy = false;
            _pause.Enabled = false;
            _cancel.Enabled = false;
            TryAutoInstallPending();
            TryStartQueuedDownload();
        }
    }

    private void RenameFriend_Click(object? sender, EventArgs e)
    {
        if (_contacts.SelectedItem is not Contact contact) return;
        var alias = InputDialog.Show("Apelido local para " + contact.DisplayName + " (não é enviado ao outro PC).",
            "Renomear contato", contact.Alias ?? contact.DisplayName, this);
        if (alias is null) return;
        _store.SetAlias(contact.Id, alias);
        RefreshContacts();
        _friendStatus.Text = "Apelido salvo neste PC: " + (string.IsNullOrWhiteSpace(alias) ? contact.Name : alias);
    }

    private void BlockFriend_Click(object? sender, EventArgs e)
    {
        if (_contacts.SelectedItem is not Contact contact) return;
        var unblock = contact.Blocked;
        if (!unblock && AppDialog.Show("Bloquear " + contact.DisplayName + " neste PC?\n\n" +
                "Pedidos, conexões e convites desse contato serão recusados.",
                "FastSend", MessageBoxButtons.YesNo, MessageBoxIcon.Question, this) != DialogResult.Yes) return;
        _store.SetBlocked(contact.Id, !unblock);
        if (!unblock) _presence.Remove(contact.Id);
        RefreshContacts();
        RefreshFriendStatus();
        _friendStatus.Text = unblock
            ? contact.DisplayName + " desbloqueado neste PC."
            : contact.DisplayName + " bloqueado neste PC.";
    }

    private void RemoveFriend_Click(object? sender, EventArgs e)
    {
        if (_contacts.SelectedItem is not Contact contact) return;
        var confirm = AppDialog.Show("Remover " + contact.Name + " dos contatos?", "FastSend",
            MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (confirm != DialogResult.Yes) return;
        _friends.ForgetContact(contact);
        _store.Remove(contact.Id);
        _presence.Remove(contact.Id);
        RefreshContacts();
        _friendStatus.Text = contact.Name + " removido.";
    }

    private void Nearby_SelectedIndexChanged(object? sender, EventArgs e)
    {
        if (_nearby.SelectedItem is not Contact contact) return;
        _friendStatus.Text = contact.Name + " está por perto. Clique em Adicionar para mandar o pedido.";
        _nickFilter.Text = contact.Name;
    }

    private void RefreshNearby()
    {
        if (IsDisposed || _nearby.IsDisposed) return;
        var filter = _nickFilter?.Text?.Trim() ?? "";
        var peers = _discovery.Peers
            .Where(p => filter.Length == 0 || p.Name.Contains(filter, StringComparison.OrdinalIgnoreCase))
            .Select(p => new Contact(
                p.Id,
                p.Name,
                p.Avatar,
                p.Endpoints,
                p.Token,
                p.LastSeen,
                CtrlProto.KeyId(p.Token)))
            .ToList();

        Ui(() =>
        {
            if (_nearby.IsDisposed) return;
            _nearby.BeginUpdate();
            _nearby.Items.Clear();
            _nearby.Items.AddRange(peers.Cast<object>().ToArray());
            _nearby.EndUpdate();
        });
    }

    private async void AddByNick_Click(object? sender, EventArgs e)
    {
        if (_busy || _updating) return;
        var query = _nickFilter.Text.Trim();
        if (query.Length == 0 && _nearby.SelectedItem is Contact selected) query = selected.Name;
        if (query.Length == 0)
        {
            AppDialog.Show("Digite o nick da pessoa por perto.", "FastSend", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var invite = _discovery.FindPeer(query);
        if (invite is null || invite.Endpoints.Count == 0)
        {
            _friendStatus.Text = "Ninguém com esse nick foi encontrado na rede local.";
            _friendStatus.ForeColor = Design.Warn;
            return;
        }

        _busy = true;
        _nickSearch.Enabled = false;
        _nickSearch.Text = "Enviando...";
        _friendStatus.Text = "Pedido enviado para " + invite.Name + ".";
        _friendStatus.ForeColor = Design.Warn;
        try
        {
            var peer = await Task.Run(() => _friends.SendFriendRequestAsync(invite));
            RefreshContacts();
            _friendStatus.Text = "Você e " + peer.Nickname + " agora são amigos.";
            _friendStatus.ForeColor = Design.Success;
            AppDialog.Show("Pedido aceito! " + peer.Nickname + " foi adicionado.", "FastSend");
        }
        catch (Exception ex)
        {
            Fail(ex, "Erro ao mandar pedido por nick");
            _friendStatus.Text = ex.Message;
            _friendStatus.ForeColor = Design.Danger;
        }
        finally
        {
            _busy = false;
            _nickSearch.Enabled = true;
            _nickSearch.Text = "Adicionar";
        }
    }

    private void ShowRoomQr_Click(object? sender, EventArgs e)
    {
        var code = _currentRoomCode;
        if (string.IsNullOrWhiteSpace(code))
        {
            AppDialog.Show("Crie uma sala primeiro.", "FastSend", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        using var form = new QrForm(code, "Sala FastSend");
        form.ShowDialog(this);
    }

    private async Task<string> ResolveInviteAsync(string input)
    {
        var text = (input ?? "").Trim().ToUpperInvariant();
        if (text.StartsWith("FS-", StringComparison.Ordinal)) return text;
        if (!RoomCode.IsValid(text))
            throw new FormatException("Use a sala de 6 caracteres ou um código FS-... completo.");

        var found = _rooms.Find(text) ?? _discovery.FindRoom(text);
        if (found is not null) return found;

        // Pergunta na rede local e espera o anúncio do host por alguns segundos.
        _discovery.QueryRoom(text);
        for (var i = 0; i < 16; i++)
        {
            await Task.Delay(250);
            found = _discovery.FindRoom(text);
            if (found is not null)
            {
                _rooms.Add(text, found);
                return found;
            }
        }

        // Para amigos salvos (inclusive Tailscale), o convite completo vem pelo canal criptografado.
        foreach (var contact in _store.Contacts)
        {
            found = await _friends.RequestRoomAsync(contact, text);
            if (found is null) continue;
            _rooms.Add(text, found);
            return found;
        }

        throw new IOException("Sala não encontrada. Peça ao host para manter o app aberto.");
    }

    private Task<bool> AskFriendRequestAsync(LocalProfile peer)
    {
        var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        if (IsDisposed) { tcs.TrySetResult(false); return tcs.Task; }
        Ui(() =>
        {
            try
            {
                _settings.PrunePending();
                using var form = new FriendRequestForm(peer, _settings.PendingRequests.Count);
                tcs.TrySetResult(form.ShowDialog(this) == DialogResult.OK);
            }
            catch (Exception ex)
            {
                AppLog.Error(ex, "friend-request-ui");
                tcs.TrySetResult(false);
            }
        });
        return tcs.Task;
    }

    private Task<ConnectDecision> AskConnectAsync(LocalProfile peer, string sourceName)
    {
        var tcs = new TaskCompletionSource<ConnectDecision>(TaskCreationOptions.RunContinuationsAsynchronously);
        if (IsDisposed) { tcs.TrySetResult(new ConnectDecision(false, "", "App fechado.")); return tcs.Task; }
        Ui(() =>
        {
            try
            {
                using var form = new ConnectRequestForm(peer, sourceName);
                form.ShowDialog(this);
                tcs.TrySetResult(form.Decision);
            }
            catch (Exception ex)
            {
                AppLog.Error(ex, "connect-request-ui");
                tcs.TrySetResult(new ConnectDecision(false, "", ex.Message));
            }
        });
        return tcs.Task;
    }

    private void OnFriendInvite(string code, string destination, LocalProfile from)
    {
        Ui(() =>
        {
            ShowSection(1);
            _status.Text = "Convite recebido de " + from.Nickname + ".";
            if (_busy || _updating)
            {
                _queuedDownload = (code, destination, from.Nickname);
                _status.Text += " Aguardando a transferência atual terminar.";
                return;
            }
            _ = RunDownloadAsync(code, destination, from.Nickname);
        });
    }

    private void TryStartQueuedDownload()
    {
        if (_queuedDownload is null || _busy || _updating || IsDisposed) return;
        var queued = _queuedDownload.Value;
        _queuedDownload = null;
        Ui(() => _ = RunDownloadAsync(queued.Code, queued.Destination, queued.From));
    }

    // ---------- Seletores ----------

    private void ApplyDroppedSource(string[] paths)
    {
        var valid = paths.Where(p => Directory.Exists(p) || File.Exists(p)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (valid.Length == 0)
        {
            AppDialog.Show("O item arrastado não é um arquivo nem uma pasta válida.", "FastSend", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        _sourcePaths = valid;
        _source.Text = valid.Length == 1
            ? valid[0]
            : string.Join("  |  ", valid.Select(p => Path.GetFileName(p.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))));
        _status.Text = valid.Length == 1
            ? "Origem definida: " + Path.GetFileName(valid[0].TrimEnd(Path.DirectorySeparatorChar))
            : $"Origem definida: {valid.Length} itens para enviar juntos.";
    }

    private void ApplyDroppedDestination(string[] paths)
    {
        var path = paths.FirstOrDefault(Directory.Exists)
            ?? paths.Select(p => File.Exists(p) ? Path.GetDirectoryName(p) : null).FirstOrDefault(p => !string.IsNullOrWhiteSpace(p));
        if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
        {
            AppDialog.Show("Arraste uma pasta existente para definir onde salvar.", "FastSend", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        _dest.Text = path;
    }

    private void PickFolder_Click(object? sender, EventArgs e)
    {
        try
        {
            using var dialog = new FolderPickerForm("Escolha a pasta para compartilhar", _source.Text);
            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                _source.Text = dialog.SelectedPath;
                _sourcePaths = new[] { dialog.SelectedPath };
            }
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
            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                _source.Text = dialog.FileName;
                _sourcePaths = new[] { dialog.FileName };
            }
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

    private string? ChooseSource()
    {
        var folder = AppDialog.Show("Você quer enviar uma PASTA?\n\nSim = pasta  |  Não = arquivo único",
            "FastSend", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
        if (folder == DialogResult.Cancel) return null;

        try
        {
            if (folder == DialogResult.Yes)
            {
                using var dialog = new FolderPickerForm("Escolha a pasta para enviar", _source.Text);
                var picked = dialog.ShowDialog(this) == DialogResult.OK ? dialog.SelectedPath : null;
                if (picked is not null) _sourcePaths = new[] { picked };
                return picked;
            }
            using var file = new OpenFileDialog { Title = "Escolha o arquivo", CheckFileExists = true };
            var path = file.ShowDialog(this) == DialogResult.OK ? file.FileName : null;
            if (path is not null) _sourcePaths = new[] { path };
            return path;
        }
        catch (Exception ex)
        {
            Fail(ex, "Erro ao abrir seletor");
            return null;
        }
    }

    private Archive? BuildArchive()
    {
        if (_sourcePaths.Length > 1 && _sourcePaths.All(p => Directory.Exists(p) || File.Exists(p)))
        {
            try { return Archive.FromPaths(_sourcePaths); }
            catch (Exception ex) { Fail(ex, "Erro ao preparar os arquivos"); return null; }
        }

        var source = _source.Text.Trim();
        if (_sourcePaths.Length == 1 && string.Equals(source, _sourcePaths[0], StringComparison.OrdinalIgnoreCase))
            source = _sourcePaths[0];
        if (!Directory.Exists(source) && !File.Exists(source))
        {
            AppDialog.Show("Escolha uma pasta ou arquivo válido.", "FastSend", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return null;
        }
        try { return Archive.FromSource(source); }
        catch (Exception ex) { Fail(ex, "Erro ao preparar o arquivo"); return null; }
    }

    private void Paste_Click(object? sender, EventArgs e)
    {
        try
        {
            if (Clipboard.ContainsText()) _recvCode.Text = Clipboard.GetText().Trim();
        }
        catch (Exception ex)
        {
            AppLog.Error(ex, "clipboard");
        }
    }

    // ---------- Envio / recebimento ----------

    private async void Create_Click(object? sender, EventArgs e)
    {
        if (_busy || _updating) return;
        var archive = BuildArchive();
        if (archive is null) return;
        _lastTransferPath = Path.GetDirectoryName(archive.Files.First().FullPath) ?? archive.Root;
        _partialPath = null;

        _busy = true;
        _create.Enabled = false;
        _create.Text = "Preparando...";
        _chipStatus.Text = "Preparando";
        _chipStatus.DotColor = Design.Warn;
        try
        {
            SaveRemoteSettings();
            var port = (int)_port.Value;
            var chunk = (int)_chunk.Value;
            var root = RandomNumberGenerator.GetBytes(16);
            var roomCode = RoomCode.New();
            var relayEnabled = _settings.RelayEnabled && !string.IsNullOrWhiteSpace(_settings.RelayUrl);
            var relaySession = relayEnabled ? roomCode + "-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(8)).ToLowerInvariant() : null;
            var inviteCode = InviteCode.Build(root, port, RemoteAccess.BuildEndpoints(port, _settings.PublicHost), chunk,
                relayEnabled ? _settings.RelayUrl : null, relaySession);
            var bytesPerSecond = _settings.SpeedLimitMb * 1024L * 1024L;

            SetPaused(false);
            _gate.Reset();
            _sender?.Dispose();
            _pause.Enabled = true;
            _cancel.Enabled = true;
            _sender = await Task.Run(() => Sender.StartAsync(archive, port, root, chunk, OnStatus, bytesPerSecond, _gate,
                relayEnabled ? _settings.RelayUrl : null, relaySession));

            _rooms.Add(roomCode, inviteCode);
            _discovery.PublishRoom(roomCode, inviteCode);
            _currentRoomCode = roomCode;
            _currentFullInvite = inviteCode;
            _code.Text = roomCode;
            TryCopy(roomCode);
            AppDialog.Show("Sala criada e copiada!\nMande os 6 caracteres para a outra pessoa.", "FastSend");
        }
        catch (Exception ex)
        {
            RecordFailedHistory("envio", _file.Text, ex.Message);
            Fail(ex, "Erro ao criar convite");
        }
        finally
        {
            _busy = false;
            _pause.Enabled = false;
            _cancel.Enabled = false;
            _create.Enabled = true;
            _create.Text = "Criar convite e hospedar";
            TryAutoInstallPending();
            TryStartQueuedDownload();
        }
    }

    private async void Download_Click(object? sender, EventArgs e) =>
        await RunDownloadAsync(_recvCode.Text.Trim(), _dest.Text.Trim(), null);

    private async Task RunDownloadAsync(string code, string destination, string? requestedBy)
    {
        if (_busy || _updating) return;
        if (string.IsNullOrWhiteSpace(code))
        {
            AppDialog.Show("Cole o código recebido.", "FastSend", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        if (string.IsNullOrWhiteSpace(destination))
        {
            AppDialog.Show("Escolha onde salvar.", "FastSend", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _busy = true;
        SetPaused(false);
        _gate.Reset();
        _lastTransferPath = Path.GetFullPath(destination);
        _partialPath = _lastTransferPath;
        _recvCode.Text = code;
        _dest.Text = destination;
        _pause.Enabled = true;
        _cancel.Enabled = true;
        _download.Enabled = false;
        _download.Text = "Baixando...";
        _chipStatus.Text = "Baixando";
        _chipStatus.DotColor = Design.Accent2;
        try
        {
            var fullCode = await ResolveInviteAsync(code);
            var invite = InviteCode.Parse(fullCode);
            await Task.Run(() => Receiver.RunAsync(invite, destination, (int)_workers.Value, _force.Checked, OnStatus, _gate,
                _settings.RelayEnabled ? _settings.RelayUrl : null,
                _settings.StunServer));
            AppDialog.Show("Download concluído e verificado!" + (requestedBy is null ? "" : " De " + requestedBy + "."), "FastSend");
        }
        catch (OperationCanceledException)
        {
            Ui(() =>
            {
                _status.Text = "download cancelado";
                _chipStatus.Text = "Cancelado";
                _chipStatus.DotColor = Design.Warn;
            });
        }
        catch (Exception ex)
        {
            RecordFailedHistory("download", Path.GetFileName(destination), ex.Message);
            Fail(ex, "Erro no download");
        }
        finally
        {
            _busy = false;
            _pause.Enabled = false;
            _cancel.Enabled = false;
            _download.Enabled = true;
            _download.Text = "Baixar agora";
            TryAutoInstallPending();
            TryStartQueuedDownload();
        }
    }

    private void Pause_Click(object? sender, EventArgs e) => SetPaused(!_gate.Paused);

    private void Cancel_Click(object? sender, EventArgs e)
    {
        if (!_busy || _gate.Canceled) return;
        var answer = AppDialog.Show("Cancelar a transferência?\n\nSim = manter o parcial para retomar depois.\n" +
                "Não = apagar o parcial salvo neste PC.",
            "Cancelar transferência", MessageBoxButtons.YesNo, MessageBoxIcon.Question, this);
        if (answer != DialogResult.Yes && answer != DialogResult.No) return;

        if (_sender is not null) RevokeRoom(silent: true);
        if (answer == DialogResult.No) DeletePartial(_partialPath);
        _gate.Cancel();
        Ui(() =>
        {
            _status.Text = "cancelado";
            _chipStatus.Text = "Cancelado";
            _chipStatus.DotColor = Design.Warn;
            _pause.Enabled = false;
            _cancel.Enabled = false;
        });
    }

    private static void DeletePartial(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        try
        {
            var part = Path.GetFullPath(path) + ".part";
            if (Directory.Exists(part)) Directory.Delete(part, true);
            else if (File.Exists(part)) File.Delete(part);
            var state = part + ".fastsend-state.json";
            if (File.Exists(state)) File.Delete(state);
        }
        catch (Exception ex)
        {
            AppLog.Error(ex, "cancel-cleanup");
        }
    }

    private void SetPaused(bool paused)
    {
        if (paused) _gate.Pause();
        else _gate.Resume();
        _pause.Text = paused ? "Retomar" : "Pausar";
        _pause.ForeColor = paused ? Design.Warn : Design.Text;
        if (paused)
        {
            _status.Text = "pausado";
            _chipStatus.Text = "Pausado";
            _chipStatus.DotColor = Design.Warn;
        }
    }

    private void OnStatus(TransferStatus status)
    {
        _lastStatus = status;
        Ui(() =>
        {
            _file.Text = status.CurrentFileCount > 1 && status.CurrentFileIndex >= 0
                ? $"{status.CurrentFileName}  ·  arquivo {status.CurrentFileIndex + 1}/{status.CurrentFileCount}  " +
                  $"({FormatBytes(status.CurrentFileDone)} / {FormatBytes(status.CurrentFileTotal)})"
                : status.CurrentFileName;
            var ratio = status.Total > 0 ? Math.Clamp((double)status.Done / status.Total, 0, 1) : 0;
            _progressFill.Width = (int)(_progressTrack.Width * ratio);
            _percent.Text = (ratio * 100).ToString("0.0") + "%";
            _done.Text = $"{FormatBytes(status.Done)} / {FormatBytes(status.Total)}";

            var elapsed = Math.Max(0.5, (DateTime.UtcNow - status.StartedAt).TotalSeconds);
            var instant = status.Done > 0 ? status.Done / elapsed : 0;
            if (status.Done <= 0) _emaBytesPerSec = 0;
            else if (_emaBytesPerSec <= 0) _emaBytesPerSec = instant;
            else _emaBytesPerSec = _emaBytesPerSec * 0.8 + instant * 0.2;
            var speed = _emaBytesPerSec;
            var speedMb = speed / 1048576.0;
            _speed.Text = FormatBytes((long)speed) + "/s";
            _eta.Text = speed > 0 ? FormatTime((status.Total - status.Done) / speed) : "—";
            _conns.Text = status.Connections.ToString();
            _speedSamples.Add(speedMb);
            if (_speedSamples.Count > 60) _speedSamples.RemoveAt(0);
            _speedChart.SetSamples(_speedSamples);
            var avg = status.Done > 0 ? (status.Done / Math.Max(1, (DateTime.UtcNow - status.StartedAt).TotalSeconds)) : 0;
            var metrics = _progressCard.Controls.Find("TransferMetrics", false).FirstOrDefault() as Label;
            if (metrics != null)
            {
                var sha = status.Text == "concluído" ? "concluída"
                    : status.Text.Contains("integridade", StringComparison.OrdinalIgnoreCase) ? "em andamento"
                    : "aguardando conclusão real";
                var rttTxt = status.RttMs > 0 ? status.RttMs.ToString("0") + " ms" : "Não medido";
                var transportLabel = string.IsNullOrWhiteSpace(status.Transport) ? "—" : status.Transport;
                metrics.Text = $"Transporte: {transportLabel}\nRTT: {rttTxt}\nVelocidade média: {(avg > 0 ? FormatBytes((long)avg) + "/s" : "—")}\nSHA-256: {sha}\nPerda/NAT/workers: Não disponível";
            }
            _lastTransferTransport = status.Transport;
            _lastTransferRttMs = status.RttMs;
            var stateText = _gate.Paused
                ? "pausado"
                : status.Error is not null ? "erro: " + status.Error : status.Text;
            var transport = string.IsNullOrWhiteSpace(status.Transport) || status.Transport == "—"
                ? "local"
                : status.Transport;
            var latency = status.RttMs > 0 ? $"lat {status.RttMs:0.#}ms" : "";
            var perf = status.Done > 0 && speed > 0
                ? $"{FormatBytes((long)(speed / 1048576.0))} MB/s · {PerformanceIndicator(speed / 1048576.0)}"
                : "—";
            _status.Text = stateText;
            if (status.Error is null && status.Text != "cancelado")
            {
                _status.Text += " · " + transport;
                if (latency.Length > 0) _status.Text += " · " + latency;
                if (perf != "—") _status.Text += " · " + perf;
            }

            if (status.Text == "cancelado")
            {
                _chipStatus.Text = "Cancelado";
                _chipStatus.DotColor = Design.Warn;
                return;
            }

            if (status.Error is null && ratio >= 1 && status.Text == "concluído")
            {
                _chipStatus.Text = "Concluído";
                _chipStatus.DotColor = Design.Success;
                var key = status.Mode + "|" + status.FileName + "|" + status.StartedAt.Ticks;
                if (_historyKey != key)
                {
                    _historyKey = key;
                    var totalElapsed = Math.Max(1, (DateTime.UtcNow - status.StartedAt).TotalSeconds);
                    var avgSpeed = status.Total > 0 ? status.Total / totalElapsed : 0;
                    _settings.AddHistory(new TransferHistoryItem(
                        status.Mode == "send" ? "envio" : "download",
                        status.FileName,
                        status.Total,
                        true,
                        DateTime.UtcNow,
                        null,
                        _lastTransferPath,
                        FormatTime(totalElapsed),
                        avgSpeed > 0 ? FormatBytes((long)avgSpeed) + "/s" : "Não disponível",
                        "Não disponível",
                        $"Transporte: {status.Transport}; RTT: {(status.RttMs > 0 ? status.RttMs.ToString("0") + "ms" : "Não disponível")}"));
                    RefreshHistory();
                    if (_settings.NotifyOnComplete)
                        _tray?.ShowBalloonTip(2500, "FastSend", $"Transferência concluída: {status.FileName}", ToolTipIcon.Info);
                    AppDialog.Show($"Transferência concluída.\nArquivo: {status.FileName}\nTamanho: {FormatBytes(status.Total)}\nDuração: {FormatTime(totalElapsed)}\nVelocidade média: {(avgSpeed > 0 ? FormatBytes((long)avgSpeed) + "/s" : "Não disponível")}\nTransporte: {status.Transport}\nVerificação SHA-256: concluída pelo motor", "FastSend", MessageBoxButtons.OK, MessageBoxIcon.Information, this);
                }
            }
            else if (status.Error is null && !_busy && !_gate.Paused)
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
                    _notes.Text = "Nenhuma atualização pendente. As notas da próxima release aparecem aqui.";
                    RefreshHistory();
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
            AppLog.Error(ex, "update-check");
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
            Ui(ExitApplication);
        }
        catch (Exception ex)
        {
            AppLog.Error(ex, "update-install");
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
            TryStartQueuedDownload();
        }
    }

    private void ChipUpdate_Click(object? sender, EventArgs e) => OpenReleases();

    private void CopyDiagnostics_Click(object? sender, EventArgs e)
    {
        try
        {
            TryCopy(DiagnosticsService.Build(_store, _friends, _settings, _lastTransferTransport, _lastTransferRttMs));
            _updateStatus.Text = "Diagnóstico copiado (sem segredos ou códigos).";
        }
        catch (Exception ex)
        {
            Fail(ex, "Erro ao copiar diagnóstico");
        }
    }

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

    private void RecordFailedHistory(string direction, string name, string? error)
    {
        var key = "fail|" + direction + "|" + name + "|" + DateTime.UtcNow.ToString("yyyyMMddHHmm");
        if (_historyKey == key) return;
        _historyKey = key;
        _lastFailureMode = direction;
        var s = _lastStatus;
        var elapsed = s != null ? Math.Max(1, (DateTime.UtcNow - s.StartedAt).TotalSeconds) : 0;
        var avg = s != null && elapsed > 0 ? s.Done / elapsed : 0;
        _settings.AddHistory(new TransferHistoryItem(
            direction,
            string.IsNullOrWhiteSpace(name) ? "—" : name,
            s?.Done ?? 0,
            false,
            DateTime.UtcNow,
            null,
            _lastTransferPath,
            elapsed > 0 ? FormatTime(elapsed) : "Não disponível",
            avg > 0 ? FormatBytes((long)avg) + "/s" : "Não disponível",
            "Não disponível",
            string.IsNullOrWhiteSpace(error) ? "Falha" : "Falha: " + error));
        RefreshHistory();
    }

    private void Fail(Exception ex, string title)
    {
        AppLog.Error(ex, title);
        void Show()
        {
            _chipStatus.Text = "Erro";
            _chipStatus.DotColor = Design.Danger;
            _status.Text = "erro: " + ex.Message;
            var choice = AppDialog.Show(
                ex.Message + "\n\nSim = tentar novamente\nNão = abrir pasta\nCancelar = ver diagnóstico",
                title, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Error, this);
            if (choice == DialogResult.Yes)
            {
                if (_lastFailureMode == "download") Download_Click(null, EventArgs.Empty);
                else if (_lastFailureMode == "envio") Create_Click(null, EventArgs.Empty);
            }
            else if (choice == DialogResult.No)
            {
                var path = _lastTransferPath;
                if (!string.IsNullOrWhiteSpace(path))
                {
                    try { Process.Start(new ProcessStartInfo("explorer.exe", File.Exists(path) ? $"/select,\"{path}\"" : $"\"{path}\"") { UseShellExecute = true }); } catch { }
                }
            }
            else if (choice == DialogResult.Cancel)
            {
                ShowSection(4);
                RefreshDiagnosticsPanel();
            }
        }
        if (InvokeRequired) BeginInvoke(Show); else Show();
    }

    private static void TryCopy(string text)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(text)) Clipboard.SetText(text);
        }
        catch (Exception ex)
        {
            AppLog.Error(ex, "clipboard");
        }
    }

    private static string Initials(string name)
    {
        var parts = (name ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var text = string.Concat(parts.Take(2).Select(p => char.ToUpperInvariant(p[0])));
        return string.IsNullOrEmpty(text) ? "FS" : text;
    }

    private static string DisplayName(string path)
    {
        var trimmed = path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return Path.GetFileName(trimmed);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!_allowClose && e.CloseReason == CloseReason.UserClosing && _settings.MinimizeToTray)
        {
            e.Cancel = true;
            Hide();
            ShowInTaskbar = false;
            _tray?.ShowBalloonTip(2000, "FastSend", "O app continua aberto na bandeja.", ToolTipIcon.Info);
            return;
        }

        if (!string.IsNullOrWhiteSpace(_currentRoomCode))
        {
            _rooms.Remove(_currentRoomCode);
            _discovery.StopRoom();
        }
        _roomTimer.Stop();
        _presenceTimer.Stop();
        _sender?.Dispose();
        _discovery?.Dispose();
        _friends?.Dispose();
        if (_tray is not null)
        {
            _tray.Visible = false;
            _tray.Dispose();
        }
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

    // Indicador de performance baseado na velocidade média efetiva (MB/s).
    private static string PerformanceIndicator(double mbPerSec)
    {
        if (mbPerSec >= 100) return "excelente";
        if (mbPerSec >= 50) return "bom";
        if (mbPerSec >= 10) return "limitado";
        if (mbPerSec > 0) return "lento";
        return "—";
    }

    // ---------- Construção de controles ----------

    private static Label MakeEyebrow(string text, int x, int y) => new()
    {
        Text = text,
        Font = Design.Ui(9.5f, FontStyle.Bold),
        ForeColor = Design.Accent,
        BackColor = Design.Bg,
        Location = new Point(x, y),
        Size = new Size(700, 20),
    };

    private static Label MakeHeading(string text, int x, int y) => new()
    {
        Text = text,
        Font = Design.Ui(22, FontStyle.Bold),
        ForeColor = Design.TextStrong,
        BackColor = Design.Bg,
        Location = new Point(x, y),
        Size = new Size(900, 44),
    };

    private static Label MakeSection(string text, int y) => new()
    {
        Text = text,
        Font = Design.Ui(9, FontStyle.Bold),
        ForeColor = Design.Faint,
        BackColor = Design.BgSoft,
        Location = new Point(20, y),
        Size = new Size(190, 20),
    };

    private static NavButton MakeNav(string text, string index, NavGlyph glyph, int y, bool active) => new()
    {
        Text = text,
        Index = index,
        Glyph = glyph,
        Location = new Point(14, y),
        Size = new Size(196, 54),
        Active = active,
    };

    private static WindowButton MakeWindowButton(string text, int x) => new()
    {
        Text = text,
        Location = new Point(x, 0),
        Size = new Size(46, 60),
        BackColor = Design.BgSoft,
        ForeColor = Design.Muted,
        Font = Design.Ui(18),
    };

    private static DesignPanel MakeCard(int x, int y, int w, int h) => new()
    {
        Location = new Point(x, y),
        Size = new Size(w, h),
        Radius = Design.Radius,
        AccentBar = true,
        BackColor = Design.Panel,
    };

    private static CardHead MakeCardHead(string index, string title, string subtitle, string meta, int width) => new()
    {
        Location = Point.Empty,
        Size = new Size(width, 58),
        Index = index,
        Title = title,
        Subtitle = subtitle,
        Meta = meta,
        BackColor = Design.Panel,
    };

    private static Label MakeFieldLabel(string text, int x, int y, int w = 220) => new()
    {
        Text = text.ToUpperInvariant(),
        Font = Design.Ui(8.5f, FontStyle.Bold),
        ForeColor = Design.Muted,
        BackColor = Design.Panel,
        Location = new Point(x, y),
        Size = new Size(w, 18),
        TextAlign = ContentAlignment.MiddleLeft,
    };

    private static Label MakeHint(string text, int x, int y, int w, Control? parent = null)
    {
        var l = new Label
        {
            Text = text,
            Font = Design.Ui(9f),
            ForeColor = Design.Faint,
            BackColor = Design.Panel,
            Location = new Point(x, y),
            Size = new Size(w, 18),
        };
        parent?.Controls.Add(l);
        return l;
    }

    private static TextBox MakeInput(int x, int y, int w, int h = Design.FieldHeight) => new DarkInput
    {
        Location = new Point(x, y),
        Size = new Size(w, h),
        BackColor = Design.Bg,
        ForeColor = Design.Text,
        Font = Design.Ui(Design.FieldFontSize),
    };

    private static DropInput MakeDropInput(int x, int y, int w, int h, string cue) => new()
    {
        Location = new Point(x, y),
        Size = new Size(w, h),
        BackColor = Design.Bg,
        ForeColor = Design.Text,
        Font = Design.Ui(Design.FieldFontSize),
        Cue = cue,
    };

    private static DarkNumberBox MakeNumber(int x, int y, int w, int h, int value, int min, int max) => new()
    {
        Location = new Point(x, y),
        Size = new Size(w, h),
        BackColor = Design.Bg,
        ForeColor = Design.Text,
        Minimum = min,
        Maximum = max,
        Value = value,
        Font = Design.Ui(Design.FieldFontSize),
    };

    private static DarkCombo MakeCombo(int x, int y, int w, int h) => new()
    {
        Location = new Point(x, y),
        Size = new Size(w, h),
        BackColor = Design.Bg,
        ForeColor = Design.Text,
        Font = Design.Ui(Design.FieldFontSize),
    };

    private static RoundedButton MakeButton(string text, int x, int y, int w, int h, bool primary = false) => new()
    {
        Text = text,
        Location = new Point(x, y),
        Size = new Size(w, h),
        Primary = primary,
        Radius = Design.RadiusSm,
        Font = Design.Ui(10f, FontStyle.Bold),
    };

    private static Label MakeStat(Control parent, int x, int y, string value, string caption, int width = 180)
    {
        var v = new Label
        {
            Text = value,
            ForeColor = Design.TextStrong,
            Font = Design.Ui(15, FontStyle.Bold),
            BackColor = Design.Panel,
            Location = new Point(x, y),
            Size = new Size(width, 26),
        };
        var c = new Label
        {
            Text = caption,
            ForeColor = Design.Faint,
            Font = Design.Ui(9, FontStyle.Bold),
            BackColor = Design.Panel,
            Location = new Point(x, y + 28),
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
