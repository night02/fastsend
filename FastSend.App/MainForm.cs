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
    private readonly ProfileStore _store;
    private readonly LocalSettings _settings;
    private readonly RoomStore _rooms;
    private readonly DiscoveryService _discovery;
    private readonly FriendService _friends;
    private NotifyIcon _tray = null!;
    private bool _allowClose;
    private string? _historyKey;
    private bool _busy;
    private UpdateInfo? _pendingUpdate;
    private bool _updating;
    private string _avatarColor = Design.Accent.Name;
    private (string Code, string Destination, string From)? _queuedDownload;
    private string? _currentFullInvite;
    private string? _currentRoomCode;
    private string[] _sourcePaths = Array.Empty<string>();
    private string? _lastTransferPath;
    private string? _partialPath;
    private double _emaBytesPerSec; // média móvel (EMA) da velocidade em bytes/s
    private string? _lastTransferTransport;
    private double _lastTransferRttMs;
    private readonly Dictionary<string, bool> _presence = new(StringComparer.OrdinalIgnoreCase);
    private readonly System.Windows.Forms.Timer _roomTimer = new() { Interval = 15_000 };
    private readonly System.Windows.Forms.Timer _presenceTimer = new() { Interval = 30_000 };

    private readonly StatusChip _chipStatus;
    private readonly StatusChip _chipUpdate;
    private readonly StatusChip _chipProfile;
    private readonly StatusChip _chipNetwork;

    private readonly NavButton _navSend;
    private readonly NavButton _navRecv;
    private readonly NavButton _navFriends;
    private readonly NavButton _navProfile;
    private readonly NavButton _navUpdate;

    private readonly Label _eyebrow;
    private readonly Label _heading;
    private readonly Label _subtitle;

    private readonly DesignPanel _sendCard;
    private readonly DesignPanel _codeCard;
    private readonly DesignPanel _recvCard;
    private readonly DesignPanel _friendsCard;
    private readonly DesignPanel _addFriendCard;
    private readonly DesignPanel _profileCard;
    private readonly DesignPanel _updateCard;
    private readonly DesignPanel _historyCard;
    private readonly DesignPanel _progressCard;

    private readonly DropInput _source;
    private readonly DarkNumberBox _port;
    private readonly DarkNumberBox _chunk;
    private readonly DarkCombo _profile;
    private readonly Label _hint;
    private readonly TextBox _publicHost;
    private readonly DarkNumberBox _speedLimit;
    private readonly Button _testConnection;
    private readonly Label _networkStatus;
    private readonly Button _create;
    private readonly TextBox _code;
    private readonly Button _copyCode;
    private readonly Button _copyFullCode;
    private readonly Label _roomHint;

    private readonly TextBox _recvCode;
    private readonly DropInput _dest;
    private readonly DarkNumberBox _workers;
    private readonly DarkCombo _recvProfile;
    private readonly DarkCheckBox _force;
    private readonly Button _download;

    private readonly ContactList _contacts;
    private readonly ContactList _nearby;
    private readonly TextBox _nickFilter;
    private readonly Button _nickSearch;
    private readonly TextBox _friendCode;
    private readonly Label _friendStatus;
    private readonly Button _addFriend;
    private readonly Button _makeFriendInvite;
    private readonly Button _resendFriend;
    private readonly Button _checkFriend;

    private readonly AvatarCircle _avatar;
    private readonly TextBox _nickname;
    private readonly Label _profileId;
    private readonly Label _profileStatus;
    private readonly Button _saveProfile;
    private readonly Button _profileInvite;

    private readonly Label _updateVersion;
    private readonly Label _updateStatus;
    private readonly TextBox _notes;
    private readonly TextBox _historyList;
    private readonly Button _checkUpdate;
    private readonly Button _installUpdate;
    private readonly Button _copyDiagnostics;

    private readonly MeterHost _progressTrack;
    private readonly GradientPanel _progressFill;
    private readonly Label _file;
    private readonly Label _percent;
    private readonly Label _done;
    private readonly Label _speed;
    private readonly Label _eta;
    private readonly Label _conns;
    private readonly Label _status;
    private readonly RoundedButton _pause;
    private readonly RoundedButton _cancel;
    private readonly RoundedButton _revokeRoom;
    private readonly RoundedButton _historyAll;
    private readonly RoundedButton _renameFriend;
    private readonly RoundedButton _blockFriend;

    public MainForm()
    {
        _store = new ProfileStore();
        _settings = LocalSettings.Load();
        _rooms = new RoomStore();
        _avatarColor = _store.Profile.AvatarColor;

        Text = "FastSend";
        Size = new Size(1280, 820);
        MinimumSize = new Size(1024, 680);
        MaximumSize = Size.Empty;
        AutoScaleMode = AutoScaleMode.Dpi;
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.None;
        BackColor = Design.Bg;
        ForeColor = Design.Text;
        DoubleBuffered = true;

        // ---------- Barra superior ----------
        var top = new TopBar { Dock = DockStyle.Top, Height = 60 };
        top.Controls.Add(new BrandMark { Location = new Point(18, 13), Size = new Size(34, 34) });
        top.Controls.Add(new Label
        {
            Text = "FAST",
            Font = Design.Ui(13, FontStyle.Bold),
            ForeColor = Design.TextStrong,
            BackColor = Design.BgSoft,
            Location = new Point(64, 16),
            Size = new Size(64, 26),
        });
        top.Controls.Add(new Label
        {
            Text = "SEND",
            Font = Design.Ui(13, FontStyle.Bold),
            ForeColor = Design.Accent,
            BackColor = Design.BgSoft,
            Location = new Point(112, 16),
            Size = new Size(64, 26),
        });
        top.Controls.Add(new StatusChip
        {
            Text = "v" + UpdateService.CurrentVersion,
            Location = new Point(184, 16),
            Size = new Size(104, 28),
            DotColor = Design.Accent,
            CanvasColor = Design.BgSoft,
        });
        _chipProfile = new StatusChip
        {
            Text = "Perfil: " + _store.Profile.Nickname,
            Location = new Point(296, 16),
            Size = new Size(190, 28),
            DotColor = Design.ColorFromHex(_store.Profile.AvatarColor),
            CanvasColor = Design.BgSoft,
        };
        _chipProfile.Click += (_, _) => ShowSection(3);
        top.Controls.Add(_chipProfile);
        _chipNetwork = new StatusChip
        {
            Text = "Rede: detectando",
            Location = new Point(496, 16),
            Size = new Size(160, 28),
            DotColor = Design.Accent2,
            CanvasColor = Design.BgSoft,
        };
        _chipNetwork.Click += (_, _) => UpdateNetworkStatus();
        top.Controls.Add(_chipNetwork);
        var tagline = new Label
        {
            Text = "PONTO A PONTO  /  SEM CONTA  /  SEM NUVEM",
            Font = Design.Ui(9, FontStyle.Bold),
            ForeColor = Design.Faint,
            BackColor = Design.BgSoft,
            Location = new Point(668, 20),
            Size = new Size(360, 20),
        };
        top.Controls.Add(tagline);
        Resize += (_, _) => tagline.Visible = ClientSize.Width >= 1180;
        tagline.Visible = ClientSize.Width >= 1180;

        var minimize = MakeWindowButton("—", 1182);
        minimize.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        minimize.Click += (_, _) => WindowState = FormWindowState.Minimized;
        var close = MakeWindowButton("×", 1232);
        close.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        close.ForeColor = Design.Danger;
        close.Click += (_, _) => ExitApplication();
        top.Controls.Add(minimize);
        top.Controls.Add(close);
        top.MouseDown += Top_MouseDown;

        // ---------- Navegação lateral ----------
        var sidebar = new SidebarHost { Dock = DockStyle.Left, Width = 224 };
        sidebar.Controls.Add(MakeSection("NAVEGAÇÃO", 22));
        _navSend = MakeNav("Enviar", "01", NavGlyph.Send, 54, true);
        _navRecv = MakeNav("Receber", "02", NavGlyph.Receive, 116, false);
        _navFriends = MakeNav("Amigos", "03", NavGlyph.Friends, 178, false);
        _navSend.Click += (_, _) => ShowSection(0);
        _navRecv.Click += (_, _) => ShowSection(1);
        _navFriends.Click += (_, _) => ShowSection(2);
        sidebar.Controls.Add(_navSend);
        sidebar.Controls.Add(_navRecv);
        sidebar.Controls.Add(_navFriends);

        sidebar.Controls.Add(MakeSection("CONFIGURAÇÃO", 258));
        _navProfile = MakeNav("Perfil local", "04", NavGlyph.Profile, 290, false);
        _navUpdate = MakeNav("Atualizações", "05", NavGlyph.Update, 352, false);
        _navProfile.Click += (_, _) => ShowSection(3);
        _navUpdate.Click += (_, _) => ShowSection(4);
        sidebar.Controls.Add(_navProfile);
        sidebar.Controls.Add(_navUpdate);

        var localCard = new DesignPanel
        {
            Location = new Point(14, 568),
            Size = new Size(196, 148),
            Radius = 10,
            AccentBar = true,
            BackColor = Design.Panel,
        };
        localCard.Controls.Add(new Label
        {
            Text = "LOCAL FIRST",
            Font = Design.Ui(9.5f, FontStyle.Bold),
            ForeColor = Design.Accent,
            BackColor = Design.Panel,
            Location = new Point(14, 18),
            Size = new Size(168, 20),
        });
        localCard.Controls.Add(new Label
        {
            Text = "Sem conta.\nSem servidor.\nSem nuvem.",
            Font = Design.Ui(10),
            ForeColor = Design.Text,
            BackColor = Design.Panel,
            Location = new Point(14, 44),
            Size = new Size(168, 58),
        });
        localCard.Controls.Add(new Label
        {
            Text = "Nick na LAN ou FSF-... por QR.\nEnvie só arquivos seus.",
            Font = Design.Ui(8.5f),
            ForeColor = Design.Faint,
            BackColor = Design.Panel,
            Location = new Point(14, 105),
            Size = new Size(168, 32),
        });
        localCard.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        sidebar.Controls.Add(localCard);
        var footer = new Label
        {
            Text = "FASTSEND  ·  v" + UpdateService.CurrentVersion,
            Font = Design.Mono(8),
            ForeColor = Design.Faint,
            BackColor = Design.BgSoft,
            Location = new Point(18, 730),
            Size = new Size(190, 18),
        };
        footer.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
        sidebar.Controls.Add(footer);

        // ---------- Conteúdo ----------
        var content = new ContentHost { Dock = DockStyle.Fill, AutoScroll = true };
        content.AutoScrollMinSize = new Size(1056, 900);
        Controls.Add(content);

        // Ordem de encaixe (da maior para a menor prioridade): topo, lateral,
        // conteúdo. Assim o conteúdo começa depois da navegação, sem sobreposição.
        Controls.Add(sidebar);
        Controls.Add(top);

        _eyebrow = MakeEyebrow("01 / TRANSFERÊNCIA DE ARQUIVOS", 28, 22);
        _heading = MakeHeading("Compartilhe sua pasta", 28, 46);
        _subtitle = new Label
        {
            Text = "Gere um convite e deixe a outra pessoa baixar usando o seu upload.",
            Font = Design.Ui(11),
            ForeColor = Design.Muted,
            BackColor = Design.Bg,
            Location = new Point(28, 92),
            Size = new Size(720, 24),
        };
        content.Controls.Add(_eyebrow);
        content.Controls.Add(_heading);
        content.Controls.Add(_subtitle);

        _chipStatus = new StatusChip
        {
            Text = "Pronto",
            Location = new Point(792, 24),
            Size = new Size(112, 28),
            DotColor = Design.Success,
            CanvasColor = Design.BgSoft,
        };
        _chipUpdate = new StatusChip
        {
            Text = "Atualizado",
            Location = new Point(912, 24),
            Size = new Size(116, 28),
            DotColor = Design.Accent2,
            CanvasColor = Design.BgSoft,
        };
        _chipUpdate.Click += ChipUpdate_Click;
        content.Controls.Add(_chipStatus);
        content.Controls.Add(_chipUpdate);

        // Envio
        _sendCard = MakeCard(28, 140, 1000, 336);
        _sendCard.Controls.Add(MakeCardHead("01", "Origem da transferência", "Arraste o item aqui ou escolha pelos botões.", "PASTA / ARQUIVO", 1000));
        _source = MakeDropInput(24, 72, 660, Design.FieldHeight, "Arraste a pasta ou o arquivo aqui");
        _source.ReadOnly = true;
        _source.PathsDropped += (_, paths) => ApplyDroppedSource(paths);
        _sendCard.Controls.Add(_source);
        var pickFolder = MakeButton("Escolher pasta", 696, 72, 140, 44);
        pickFolder.Click += PickFolder_Click;
        _sendCard.Controls.Add(pickFolder);
        var pickFile = MakeButton("Escolher arquivo", 848, 72, 128, 44);
        pickFile.Click += PickFile_Click;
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
        _sendCard.Controls.Add(_create);
        content.Controls.Add(_sendCard);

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
        _copyCode.Click += (_, _) => TryCopy(_code.Text);
        _codeCard.Controls.Add(_copyCode);
        _copyFullCode = MakeButton("Copiar FS-...", 684, 44, 128, Design.FieldHeight);
        _copyFullCode.Click += (_, _) => TryCopy(_currentFullInvite ?? _code.Text);
        _codeCard.Controls.Add(_copyFullCode);
        var showRoomQr = MakeButton("QR", 822, 44, 60, Design.FieldHeight);
        showRoomQr.Click += ShowRoomQr_Click;
        _codeCard.Controls.Add(showRoomQr);
        _revokeRoom = MakeButton("Revogar", 892, 44, 84, Design.FieldHeight);
        _revokeRoom.Font = Design.Ui(9.5f, FontStyle.Bold);
        _revokeRoom.Click += RevokeRoom_Click;
        _codeCard.Controls.Add(_revokeRoom);
        content.Controls.Add(_codeCard);

        // Recebimento
        _recvCard = MakeCard(28, 140, 1000, 388);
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
        content.Controls.Add(_recvCard);

        // Amigos
        _friendsCard = MakeCard(28, 140, 1000, 520);
        _friendsCard.Controls.Add(MakeCardHead("03", "Sua rede local", "Por nick na LAN ou por código/QR. Sem servidor.", "P2P", 1000));
        _friendsCard.Controls.Add(MakeFieldLabel("CONTATOS", 24, 68, 600));
        _contacts = new ContactList { Location = new Point(24, 92), Size = new Size(600, 210) };
        _contacts.SelectedIndexChanged += Contact_SelectedIndexChanged;
        _friendsCard.Controls.Add(_contacts);
        _friendsCard.Controls.Add(MakeFieldLabel("PESSOAS POR PERTO · MESMA REDE", 24, 310, 600));
        _nearby = new ContactList { Location = new Point(24, 334), Size = new Size(600, 166) };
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
        content.Controls.Add(_friendsCard);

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
        content.Controls.Add(_addFriendCard);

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
        content.Controls.Add(_profileCard);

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
        content.Controls.Add(_updateCard);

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
        _historyAll = MakeButton("Ver histórico", 756, 14, 220, 32);
        _historyAll.Font = Design.Ui(9.5f, FontStyle.Bold);
        _historyAll.Click += (_, _) =>
        {
            using var form = new HistoryForm(_settings);
            form.ShowDialog(this);
            RefreshHistory();
        };
        _historyCard.Controls.Add(_historyAll);
        _historyList = new DarkInput
        {
            Location = new Point(24, 52),
            Size = new Size(952, 142),
            BackColor = Design.Bg,
            ForeColor = Design.Muted,
            Font = Design.Ui(10.5f),
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
        };
        _historyCard.Controls.Add(_historyList);
        content.Controls.Add(_historyCard);

        // Progresso
        _progressCard = MakeCard(28, 604, 1000, 156);
        _file = new Label
        {
            Text = "—",
            Font = Design.Ui(14, FontStyle.Bold),
            ForeColor = Design.TextStrong,
            BackColor = Design.Panel,
            Location = new Point(24, 8),
            Size = new Size(952, 26),
        };
        _progressCard.Controls.Add(_file);
        _progressTrack = new MeterHost { Location = new Point(24, 40), Size = new Size(952, 12) };
        _progressFill = new GradientPanel
        {
            Location = Point.Empty,
            Size = new Size(0, 12),
            Color1 = Design.Accent,
            Color2 = Design.Accent2,
        };
        _progressTrack.Controls.Add(_progressFill);
        _progressCard.Controls.Add(_progressTrack);

        _percent = MakeStat(_progressCard, 24, 62, "0%", "Progresso", 170);
        _done = MakeStat(_progressCard, 214, 62, "—", "Transferido", 220);
        _speed = MakeStat(_progressCard, 454, 62, "—", "Velocidade", 180);
        _eta = MakeStat(_progressCard, 654, 62, "—", "ETA", 150);
        _conns = MakeStat(_progressCard, 824, 62, "0", "Conexões", 140);

        _status = new Label
        {
            Text = "Pronto.",
            Font = Design.Ui(10.5f),
            ForeColor = Design.Muted,
            BackColor = Design.Panel,
            Location = new Point(24, 108),
            Size = new Size(620, 22),
        };
        _progressCard.Controls.Add(_status);
        _pause = MakeButton("Pausar", 652, 102, 150, 32);
        _pause.Click += Pause_Click;
        _progressCard.Controls.Add(_pause);
        _cancel = MakeButton("Cancelar", 812, 102, 150, 32);
        _cancel.Click += Cancel_Click;
        _progressCard.Controls.Add(_cancel);
        _progressCard.Controls.Add(new Label
        {
            Text = "Dica: mantenha o app aberto enquanto a transferência estiver ativa.",
            Font = Design.Ui(9),
            ForeColor = Design.Faint,
            BackColor = Design.Panel,
            Location = new Point(24, 134),
            Size = new Size(952, 18),
        });
        content.Controls.Add(_progressCard);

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
        Load += async (_, _) =>
        {
            _friendStatus.Text = _friends.Listening
                ? $"Serviço de amizade ativo na porta {CtrlProto.ControlPort}."
                : $"Serviço de amizade indisponível (porta {CtrlProto.ControlPort} ocupada).";
            RefreshFriendStatus();
            await CheckUpdatesAsync(true);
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
        };
    }

    // ---------- Navegação ----------

    private void ShowSection(int index)
    {
        _navSend.Active = index == 0;
        _navRecv.Active = index == 1;
        _navFriends.Active = index == 2;
        _navProfile.Active = index == 3;
        _navUpdate.Active = index == 4;
        foreach (var nav in new[] { _navSend, _navRecv, _navFriends, _navProfile, _navUpdate }) nav.Invalidate();

        (_eyebrow.Text, _heading.Text, _subtitle.Text) = index switch
        {
            0 => ("01 / TRANSFERÊNCIA DE ARQUIVOS", "Compartilhe sua pasta", "Gere um convite e deixe a outra pessoa baixar usando o seu upload."),
            1 => ("02 / TRANSFERÊNCIA DE ARQUIVOS", "Entre na sala", "Cole os 6 caracteres recebidos e escolha onde salvar."),
            2 => ("03 / REDE PONTO A PONTO", "Seus amigos", "Adicione por nick na mesma rede ou por código/QR depois autorize o envio."),
            3 => ("04 / PERFIL LOCAL", "Crie seu perfil", "Nickname, avatar e ID ficam salvos somente neste PC."),
            _ => ("05 / SISTEMA", "Atualizações", "Build e release automáticos hospedados no GitHub."),
        };

        _sendCard.Visible = index == 0;
        _codeCard.Visible = index == 0;
        _recvCard.Visible = index == 1;
        _friendsCard.Visible = index == 2;
        _addFriendCard.Visible = index == 2;
        _profileCard.Visible = index == 3;
        _updateCard.Visible = index == 4;
        _historyCard.Visible = index == 4;
        _progressCard.Visible = index is 0 or 1;
        _progressCard.Location = new Point(28, index == 0 ? 604 : 544);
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
        var items = _settings.History.Take(6).ToArray();
        _historyList.Text = items.Length == 0
            ? "Nenhuma transferência registrada."
            : string.Join(Environment.NewLine, items.Select(h =>
                $"{h.At:dd/MM HH:mm}  ·  {(h.Direction == "envio" ? "↑" : "↓")} {h.Name}  ·  {FormatBytes(h.Bytes)}"));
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
            var inviteCode = InviteCode.Build(root, port, RemoteAccess.BuildEndpoints(port, _settings.PublicHost), chunk);
            var roomCode = RoomCode.New();
            var bytesPerSecond = _settings.SpeedLimitMb * 1024L * 1024L;

            _sender = await Task.Run(() => Sender.StartAsync(archive, port, root, chunk, OnStatus, bytesPerSecond, _gate));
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
            var inviteCode = InviteCode.Build(root, port, RemoteAccess.BuildEndpoints(port, _settings.PublicHost), chunk);
            var roomCode = RoomCode.New();
            var bytesPerSecond = _settings.SpeedLimitMb * 1024L * 1024L;

            SetPaused(false);
            _gate.Reset();
            _sender?.Dispose();
            _pause.Enabled = true;
            _cancel.Enabled = true;
            _sender = await Task.Run(() => Sender.StartAsync(archive, port, root, chunk, OnStatus, bytesPerSecond, _gate));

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
            await Task.Run(() => Receiver.RunAsync(invite, destination, (int)_workers.Value, _force.Checked, OnStatus, _gate));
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
            _speed.Text = FormatBytes((long)speed) + "/s";
            _eta.Text = speed > 0 ? FormatTime((status.Total - status.Done) / speed) : "—";
            _conns.Text = status.Connections.ToString();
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
                    _settings.AddHistory(new TransferHistoryItem(
                        status.Mode == "send" ? "envio" : "download",
                        status.FileName,
                        status.Total,
                        true,
                        DateTime.UtcNow,
                        null,
                        _lastTransferPath));
                    RefreshHistory();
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

    private void Fail(Exception ex, string title)
    {
        AppLog.Error(ex, title);
        AppDialog.Show(ex.Message, title, MessageBoxButtons.OK, MessageBoxIcon.Error);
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
        if (!_allowClose && e.CloseReason == CloseReason.UserClosing)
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
        Text = text,
        Font = Design.Ui(10, FontStyle.Bold),
        ForeColor = Design.Faint,
        BackColor = Design.Panel,
        Location = new Point(x, y),
        Size = new Size(w, 20),
        TextAlign = ContentAlignment.MiddleCenter,
    };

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
