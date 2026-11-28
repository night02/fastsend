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
    private readonly ProfileStore _store;
    private readonly FriendService _friends;
    private bool _busy;
    private UpdateInfo? _pendingUpdate;
    private bool _updating;
    private string _avatarColor = Design.Accent.Name;
    private (string Code, string Destination, string From)? _queuedDownload;

    private readonly StatusChip _chipStatus;
    private readonly StatusChip _chipUpdate;
    private readonly StatusChip _chipProfile;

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

    private readonly ContactList _contacts;
    private readonly TextBox _friendCode;
    private readonly Label _friendStatus;
    private readonly Button _addFriend;
    private readonly Button _makeFriendInvite;

    private readonly AvatarCircle _avatar;
    private readonly TextBox _nickname;
    private readonly Label _profileId;
    private readonly Label _profileStatus;
    private readonly Button _saveProfile;
    private readonly Button _profileInvite;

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
        _store = new ProfileStore();
        _avatarColor = _store.Profile.AvatarColor;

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
        _chipProfile = new StatusChip
        {
            Text = "Perfil: " + _store.Profile.Nickname,
            Location = new Point(266, 13),
            Size = new Size(150, 26),
            DotColor = Design.ColorFromHex(_store.Profile.AvatarColor),
        };
        _chipProfile.Click += (_, _) => ShowSection(3);
        top.Controls.Add(_chipProfile);
        top.Controls.Add(new Label
        {
            Text = "convite 1:1 · amigos locais · criptografado · usa o seu upload",
            Font = Design.Ui(9.5f),
            ForeColor = Design.Muted,
            Location = new Point(430, 17),
            Size = new Size(540, 20),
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
        _navFriends = MakeNav("Amigos", 148, false);
        _navSend.Click += (_, _) => ShowSection(0);
        _navRecv.Click += (_, _) => ShowSection(1);
        _navFriends.Click += (_, _) => ShowSection(2);
        sidebar.Controls.Add(_navSend);
        sidebar.Controls.Add(_navRecv);
        sidebar.Controls.Add(_navFriends);

        sidebar.Controls.Add(MakeSection("SISTEMA", 210));
        _navProfile = MakeNav("Perfil local", 234, false);
        _navUpdate = MakeNav("Atualizações", 282, false);
        _navProfile.Click += (_, _) => ShowSection(3);
        _navUpdate.Click += (_, _) => ShowSection(4);
        sidebar.Controls.Add(_navProfile);
        sidebar.Controls.Add(_navUpdate);

        var badge = new DesignPanel
        {
            Location = new Point(18, 558),
            Size = new Size(204, 128),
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
            Text = "Sem conta, sem servidor,\nsem nuvem. Conexão direta.",
            Font = Design.Ui(9.5f),
            ForeColor = Design.Muted,
            Location = new Point(14, 40),
            Size = new Size(180, 40),
        });
        badge.Controls.Add(new Label
        {
            Text = "Convites FSF-... viram amigos.\nEnvie só arquivos seus.",
            Font = Design.Ui(9),
            ForeColor = Design.Faint,
            Location = new Point(14, 86),
            Size = new Size(180, 38),
        });
        sidebar.Controls.Add(badge);
        Controls.Add(sidebar);

        // ---------- Conteúdo ----------
        var content = new ContentHost { Location = new Point(240, 52), Size = new Size(880, 708) };
        Controls.Add(content);

        _eyebrow = MakeEyebrow("TRANSFERÊNCIA DE ARQUIVOS", 28, 24);
        _heading = MakeHeading("Compartilhe sua pasta", 28, 44);
        _subtitle = new Label
        {
            Text = "Gere um convite e deixe a outra pessoa baixar usando o seu upload.",
            Font = Design.Ui(11),
            ForeColor = Design.Muted,
            Location = new Point(28, 78),
            Size = new Size(560, 22),
        };
        content.Controls.Add(_eyebrow);
        content.Controls.Add(_heading);
        content.Controls.Add(_subtitle);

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

        // Amigos
        _friendsCard = MakeCard(28, 118, 824, 462);
        _friendsCard.Controls.Add(MakeCardHead("Seus contatos", "Pedidos e conexões diretas, sem servidor."));
        _contacts = new ContactList { Location = new Point(20, 66), Size = new Size(500, 376) };
        _friendsCard.Controls.Add(_contacts);

        _makeFriendInvite = MakeButton("Gerar meu convite + QR", 540, 70, 264, 38, true);
        _makeFriendInvite.Click += MakeFriendInvite_Click;
        _friendsCard.Controls.Add(_makeFriendInvite);
        var sendToFriend = MakeButton("Enviar arquivos", 540, 118, 264, 38);
        sendToFriend.Click += SendToFriend_Click;
        _friendsCard.Controls.Add(sendToFriend);
        var removeFriend = MakeButton("Remover contato", 540, 166, 264, 38);
        removeFriend.Click += RemoveFriend_Click;
        _friendsCard.Controls.Add(removeFriend);

        _friendStatus = new Label
        {
            Text = "Selecione um contato para enviar arquivos.",
            Font = Design.Ui(9.5f),
            ForeColor = Design.Muted,
            Location = new Point(540, 224),
            Size = new Size(264, 190),
        };
        _friendsCard.Controls.Add(_friendStatus);
        content.Controls.Add(_friendsCard);

        _addFriendCard = MakeCard(28, 594, 824, 96);
        _addFriendCard.Controls.Add(new Label
        {
            Text = "ADICIONAR AMIGO",
            Font = Design.Ui(9, FontStyle.Bold),
            ForeColor = Design.Accent2,
            Location = new Point(20, 12),
            Size = new Size(300, 18),
        });
        _friendCode = MakeInput(20, 38, 560, 38);
        _friendCode.Font = Design.Mono(9.5f);
        _addFriendCard.Controls.Add(_friendCode);
        _addFriend = MakeButton("Enviar pedido", 590, 38, 214, 38, true);
        _addFriend.Click += AddFriend_Click;
        _addFriendCard.Controls.Add(_addFriend);
        content.Controls.Add(_addFriendCard);

        // Perfil local
        _profileCard = MakeCard(28, 118, 824, 440);
        _profileCard.Controls.Add(MakeCardHead("Seu perfil local", "Salvo apenas neste PC. Serve para amizade e pedidos de conexão."));
        _avatar = new AvatarCircle
        {
            Location = new Point(28, 78),
            Size = new Size(80, 80),
            BackColor = Design.ColorFromHex(_avatarColor),
            Text = Initials(_store.Profile.Nickname),
        };
        _profileCard.Controls.Add(_avatar);

        _profileCard.Controls.Add(MakeFieldLabel("Nickname", 132, 78));
        _nickname = MakeInput(132, 100, 360, 36);
        _nickname.Text = _store.Profile.Nickname;
        _profileCard.Controls.Add(_nickname);

        _profileId = new Label
        {
            Text = "ID: " + _store.Profile.ShortId,
            Font = Design.Mono(10),
            ForeColor = Design.Accent2,
            Location = new Point(132, 144),
            Size = new Size(360, 24),
        };
        _profileCard.Controls.Add(_profileId);

        _profileCard.Controls.Add(MakeFieldLabel("Cor do avatar", 132, 182));
        for (var i = 0; i < AvatarPalette.Length; i++)
        {
            var color = AvatarPalette[i];
            var swatch = new RoundedButton
            {
                Text = "",
                Location = new Point(132 + i * 44, 206),
                Size = new Size(36, 36),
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

        _saveProfile = MakeButton("Salvar perfil", 132, 262, 180, 38, true);
        _saveProfile.Click += SaveProfile_Click;
        _profileCard.Controls.Add(_saveProfile);
        _profileInvite = MakeButton("Gerar convite de amizade", 326, 262, 240, 38);
        _profileInvite.Click += MakeFriendInvite_Click;
        _profileCard.Controls.Add(_profileInvite);

        _profileStatus = new Label
        {
            Text = "Perfil criado localmente. Nenhuma senha ou conta é necessária.",
            Font = Design.Ui(9.5f),
            ForeColor = Design.Muted,
            Location = new Point(28, 324),
            Size = new Size(760, 44),
        };
        _profileCard.Controls.Add(_profileStatus);
        content.Controls.Add(_profileCard);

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

        _friends = FriendService.Start(_store, CtrlProto.ControlPort, AskFriendRequestAsync, AskConnectAsync, OnFriendInvite);
        RefreshContacts();
        RefreshProfile();

        ShowSection(0);
        Load += async (_, _) =>
        {
            _friendStatus.Text = _friends.Listening
                ? $"Serviço de amizade ativo na porta {CtrlProto.ControlPort}."
                : $"Serviço de amizade indisponível (porta {CtrlProto.ControlPort} ocupada).";
            await CheckUpdatesAsync(true);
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
            0 => ("TRANSFERÊNCIA DE ARQUIVOS", "Compartilhe sua pasta", "Gere um convite e deixe a outra pessoa baixar usando o seu upload."),
            1 => ("TRANSFERÊNCIA DE ARQUIVOS", "Baixe com segurança", "Cole o FS-... recebido e escolha onde salvar."),
            2 => ("REDE PONTO A PONTO", "Seus amigos", "Adicione contatos por código/QR e peça autorização para enviar arquivos."),
            3 => ("PERFIL LOCAL", "Seu perfil", "Nickname, avatar e ID ficam salvos somente neste PC."),
            _ => ("SISTEMA", "Atualizações", "Build e release automáticos hospedados no GitHub."),
        };

        _sendCard.Visible = index == 0;
        _codeCard.Visible = index == 0;
        _recvCard.Visible = index == 1;
        _friendsCard.Visible = index == 2;
        _addFriendCard.Visible = index == 2;
        _profileCard.Visible = index == 3;
        _updateCard.Visible = index == 4;
        _progressCard.Visible = index is 0 or 1;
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

    private void RefreshContacts()
    {
        _contacts.Items.Clear();
        foreach (var contact in _store.Contacts) _contacts.Items.Add(contact);
        if (_contacts.Items.Count > 0) _contacts.SelectedIndex = 0;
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
            var token = RandomNumberGenerator.GetBytes(16);
            _store.AddInviteToken(token);
            var code = FriendCode.Build(new FriendInvite(
                _store.Profile.Id,
                _store.Profile.Nickname,
                _store.Profile.AvatarColor,
                CtrlProto.ControlPort,
                NetHelpers.LocalEndpoints(CtrlProto.ControlPort),
                token));
            using var form = new QrForm(code, "Convite de amizade");
            form.ShowDialog(this);
            TryCopy(code);
            _friendStatus.Text = "Convite de amizade gerado e copiado. Válido por 7 dias.";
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
            MessageBox.Show("Cole o código FSF-... recebido.", "FastSend", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        FriendInvite invite;
        try { invite = FriendCode.Parse(raw); }
        catch (Exception ex) { Fail(ex, "Código inválido"); return; }

        _busy = true;
        _addFriend.Enabled = false;
        _addFriend.Text = "Enviando...";
        try
        {
            var peer = await Task.Run(() => _friends.SendFriendRequestAsync(invite));
            RefreshContacts();
            _friendStatus.Text = "Você e " + peer.Nickname + " agora são amigos.";
            _friendStatus.ForeColor = Design.Success;
            MessageBox.Show("Pedido aceito! " + peer.Nickname + " foi adicionado.", "FastSend");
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
            MessageBox.Show("Selecione um contato.", "FastSend", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var source = ChooseSource();
        if (source is null) return;

        _busy = true;
        _friendStatus.Text = "Pedindo autorização para " + contact.Name + "...";
        _friendStatus.ForeColor = Design.Warn;
        _chipStatus.Text = "Conectando";
        _chipStatus.DotColor = Design.Warn;
        try
        {
            await _friends.SendConnectRequestAsync(contact, DisplayName(source));

            _sender?.Dispose();
            var port = (int)_port.Value;
            var chunk = (int)_chunk.Value;
            var root = RandomNumberGenerator.GetBytes(16);
            var inviteCode = InviteCode.Build(root, port, NetHelpers.LocalEndpoints(port), chunk);

            _sender = await Task.Run(() => Sender.StartAsync(source, port, root, chunk, OnStatus));
            await _friends.SendInviteAsync(contact, inviteCode);

            _code.Text = inviteCode;
            TryCopy(inviteCode);
            _friendStatus.Text = "Convite enviado para " + contact.Name + ". Aguardando download.";
            _friendStatus.ForeColor = Design.Success;
            MessageBox.Show(contact.Name + " autorizou e recebeu o convite. O download vai começar dele.", "FastSend");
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
            TryAutoInstallPending();
            TryStartQueuedDownload();
        }
    }

    private void RemoveFriend_Click(object? sender, EventArgs e)
    {
        if (_contacts.SelectedItem is not Contact contact) return;
        var confirm = MessageBox.Show("Remover " + contact.Name + " dos contatos?", "FastSend",
            MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (confirm != DialogResult.Yes) return;
        _store.Remove(contact.Id);
        RefreshContacts();
        _friendStatus.Text = contact.Name + " removido.";
    }

    private Task<bool> AskFriendRequestAsync(LocalProfile peer)
    {
        var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        if (IsDisposed) { tcs.TrySetResult(false); return tcs.Task; }
        Ui(() =>
        {
            try
            {
                using var form = new FriendRequestForm(peer);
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

    private string? ChooseSource()
    {
        var folder = MessageBox.Show("Você quer enviar uma PASTA?\n\nSim = pasta  |  Não = arquivo único",
            "FastSend", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
        if (folder == DialogResult.Cancel) return null;

        try
        {
            if (folder == DialogResult.Yes)
            {
                using var dialog = new FolderPickerForm("Escolha a pasta para enviar", _source.Text);
                return dialog.ShowDialog(this) == DialogResult.OK ? dialog.SelectedPath : null;
            }
            using var file = new OpenFileDialog { Title = "Escolha o arquivo", CheckFileExists = true };
            return file.ShowDialog(this) == DialogResult.OK ? file.FileName : null;
        }
        catch (Exception ex)
        {
            Fail(ex, "Erro ao abrir seletor");
            return null;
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
            AppLog.Error(ex, "clipboard");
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

            _sender?.Dispose();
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
            MessageBox.Show("Cole o código recebido.", "FastSend", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        if (string.IsNullOrWhiteSpace(destination))
        {
            MessageBox.Show("Escolha onde salvar.", "FastSend", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _busy = true;
        _recvCode.Text = code;
        _dest.Text = destination;
        _download.Enabled = false;
        _download.Text = "Baixando...";
        _chipStatus.Text = "Baixando";
        _chipStatus.DotColor = Design.Accent2;
        try
        {
            var invite = InviteCode.Parse(code);
            await Task.Run(() => Receiver.RunAsync(invite, destination, (int)_workers.Value, _force.Checked, OnStatus));
            MessageBox.Show("Download concluído e verificado!" + (requestedBy is null ? "" : " De " + requestedBy + "."), "FastSend");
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
            TryStartQueuedDownload();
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
            Ui(Close);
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
        _sender?.Dispose();
        _friends?.Dispose();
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
        Size = new Size(560, 18),
    };

    private static Label MakeHeading(string text, int x, int y) => new()
    {
        Text = text,
        Font = Design.Ui(21, FontStyle.Bold),
        ForeColor = Design.TextStrong,
        Location = new Point(x, y),
        Size = new Size(580, 32),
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
