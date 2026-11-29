using System.Security.Cryptography;
using System.Text.Json;

namespace FastSend.App;

internal sealed record LocalProfile(string Id, string Nickname, string AvatarColor, DateTime CreatedAt)
{
    public string ShortId => ProfileStore.ShortId(Id);
}

internal sealed record Contact(
    string Id,
    string Name,
    string AvatarColor,
    List<(string Host, int Port)> Endpoints,
    byte[] Secret,
    DateTime AddedAt,
    string? InviteKeyId = null,
    string? Alias = null,
    bool Blocked = false,
    bool? Online = null)
{
    public string DisplayName => string.IsNullOrWhiteSpace(Alias) ? Name : Alias.Trim();
    public LocalProfile ToProfile() => new(Id, DisplayName, AvatarColor, AddedAt);
}

/// <summary>
/// "Login" 100% local: perfil, contatos e convites ativos salvos em JSON.
/// Nenhuma conta, senha ou servidor é usado.
/// </summary>
internal sealed class ProfileStore
{
    private static readonly string[] Palette =
    {
        "#6366F1", "#22D3EE", "#34D399", "#FBBF24", "#FB7185", "#A78BFA", "#60A5FA",
    };

    private readonly string _dir;
    private readonly string _profilePath;
    private readonly string _contactsPath;
    private readonly string _invitesPath;
    private readonly Dictionary<string, DateTime> _inviteDates = new(StringComparer.OrdinalIgnoreCase);
    private List<Contact> _contacts;

    public LocalProfile Profile { get; private set; }

    public IReadOnlyList<Contact> Contacts => _contacts.OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase).ToList();

    public IReadOnlyList<byte[]> InviteTokens { get; private set; }

    public ProfileStore(string? directory = null)
    {
        _dir = directory ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FastSend");
        Directory.CreateDirectory(_dir);
        _profilePath = Path.Combine(_dir, "profile.json");
        _contactsPath = Path.Combine(_dir, "contacts.json");
        _invitesPath = Path.Combine(_dir, "invites.json");

        Profile = LoadOrCreateProfile();
        _contacts = LoadContacts();
        InviteTokens = PruneInvites();
        SaveContacts();
        // Migra convites antigos em texto puro para DPAPI sem perder a validade.
        if (InviteTokens.Count > 0) SaveInvites();
    }

    public static string ShortId(string id)
    {
        var clean = id.Replace("-", "").ToUpperInvariant();
        return "FSU-" + (clean.Length >= 8 ? clean[..8] : clean.PadRight(8, '0'));
    }

    public void SaveProfile() => Write(_profilePath, new ProfileDto
    {
        Id = Profile.Id,
        Nickname = Profile.Nickname,
        AvatarColor = Profile.AvatarColor,
        CreatedAt = Profile.CreatedAt,
    });

    public void UpdateProfile(string nickname, string avatarColor)
    {
        var name = string.IsNullOrWhiteSpace(nickname) ? "Usuario" : nickname.Trim();
        if (name.Length > 24) name = name[..24];
        Profile = Profile with { Nickname = name, AvatarColor = avatarColor };
        SaveProfile();
    }

    public void AddOrUpdate(Contact contact)
    {
        var index = _contacts.FindIndex(c => c.Id == contact.Id);
        if (index >= 0) _contacts[index] = contact;
        else _contacts.Add(contact);
        SaveContacts();
    }

    public void Remove(string id)
    {
        var contact = _contacts.FirstOrDefault(c => c.Id == id);
        _contacts.RemoveAll(c => c.Id == id);
        SaveContacts();

        // Revoga o convite que criou este contato e qualquer token ligado a ele.
        if (contact is not null && !string.IsNullOrWhiteSpace(contact.InviteKeyId))
        {
            var keyId = contact.InviteKeyId!;
            InviteTokens = InviteTokens.Where(t => !string.Equals(CtrlProto.KeyId(t), keyId, StringComparison.OrdinalIgnoreCase)).ToList();
            _inviteDates.Remove(keyId);
            SaveInvites();
        }
    }

    public void SetAlias(string id, string? alias)
    {
        var contact = _contacts.FirstOrDefault(c => c.Id == id);
        if (contact is null) return;
        var clean = string.IsNullOrWhiteSpace(alias) ? null : alias.Trim();
        if (clean is not null && clean.Length > 24) clean = clean[..24];
        _contacts[_contacts.IndexOf(contact)] = contact with { Alias = clean };
        SaveContacts();
    }

    public void SetBlocked(string id, bool blocked)
    {
        var contact = _contacts.FirstOrDefault(c => c.Id == id);
        if (contact is null) return;
        _contacts[_contacts.IndexOf(contact)] = contact with { Blocked = blocked };
        SaveContacts();
    }

    public bool IsBlocked(string id) => _contacts.Any(c => c.Blocked &&
        string.Equals(c.Id, id, StringComparison.OrdinalIgnoreCase));

    public bool IsBlockedName(string name) => _contacts.Any(c => c.Blocked &&
        (string.Equals(c.DisplayName, name, StringComparison.OrdinalIgnoreCase) ||
         string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase)));

    public void AddInviteToken(byte[] token)
    {
        var list = InviteTokens.ToList();
        list.Add(token);
        _inviteDates[CtrlProto.KeyId(token)] = DateTime.UtcNow;
        WriteInvites(list);
        InviteTokens = PruneInvites();
    }

    private void SaveInvites() => WriteInvites(InviteTokens);

    private void WriteInvites(IEnumerable<byte[]> tokens)
    {
        Write(_invitesPath, new InvitesDto
        {
            Tokens = tokens.Select(t => new InviteTokenDto
            {
                Token = SecretVault.Protect(t),
                CreatedAt = _inviteDates.TryGetValue(CtrlProto.KeyId(t), out var created)
                    ? created
                    : DateTime.UtcNow,
            }).ToList(),
        });
    }

    private LocalProfile LoadOrCreateProfile()
    {
        try
        {
            if (File.Exists(_profilePath))
            {
                var dto = JsonSerializer.Deserialize<ProfileDto>(File.ReadAllText(_profilePath));
                if (dto is not null && !string.IsNullOrWhiteSpace(dto.Id))
                {
                    return new LocalProfile(
                        dto.Id,
                        string.IsNullOrWhiteSpace(dto.Nickname) ? "Usuario" : dto.Nickname,
                        string.IsNullOrWhiteSpace(dto.AvatarColor) ? Palette[0] : dto.AvatarColor,
                        dto.CreatedAt == default ? DateTime.UtcNow : dto.CreatedAt);
                }
            }
        }
        catch (Exception ex)
        {
            AppLog.Error(ex, "profile-load");
        }

        var id = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        var suffix = id[..4].ToUpperInvariant();
        var created = new LocalProfile(id, "Usuario" + suffix, Palette[Random.Shared.Next(Palette.Length)], DateTime.UtcNow);
        try { Write(_profilePath, new ProfileDto { Id = created.Id, Nickname = created.Nickname, AvatarColor = created.AvatarColor, CreatedAt = created.CreatedAt }); }
        catch (Exception ex) { AppLog.Error(ex, "profile-create"); }
        return created;
    }

    private List<Contact> LoadContacts()
    {
        try
        {
            if (!File.Exists(_contactsPath)) return new List<Contact>();
            var dto = JsonSerializer.Deserialize<ContactsDto>(File.ReadAllText(_contactsPath));
            var result = new List<Contact>();
            foreach (var item in dto?.Contacts ?? new List<ContactDto>())
            {
                if (string.IsNullOrWhiteSpace(item.Id) || string.IsNullOrWhiteSpace(item.Secret)) continue;
                var secret = SecretVault.Unprotect(item.Secret);
                if (secret.Length == 0) continue;
                result.Add(new Contact(
                    item.Id,
                    string.IsNullOrWhiteSpace(item.Name) ? "Amigo" : item.Name,
                    string.IsNullOrWhiteSpace(item.Avatar) ? Palette[0] : item.Avatar,
                    (item.Endpoints ?? new List<string>())
                        .Select(CtrlProto.ParseEndpoint)
                        .Where(e => e.Host.Length > 0)
                        .Take(8)
                        .ToList(),
                    secret,
                    item.AddedAt == default ? DateTime.UtcNow : item.AddedAt,
                    string.IsNullOrWhiteSpace(item.InviteKeyId) ? null : item.InviteKeyId,
                    string.IsNullOrWhiteSpace(item.Alias) ? null : item.Alias.Trim(),
                    item.Blocked));
            }
            return result;
        }
        catch (Exception ex)
        {
            AppLog.Error(ex, "contacts-load");
            return new List<Contact>();
        }
    }

    private IReadOnlyList<byte[]> PruneInvites()
    {
        try
        {
            if (!File.Exists(_invitesPath)) return Array.Empty<byte[]>();
            var dto = JsonSerializer.Deserialize<InvitesDto>(File.ReadAllText(_invitesPath));
            var cutoff = DateTime.UtcNow.AddDays(-7);
            var tokens = new List<byte[]>();
            foreach (var item in dto?.Tokens ?? new List<InviteTokenDto>())
            {
                if (item.CreatedAt < cutoff || string.IsNullOrWhiteSpace(item.Token)) continue;
                var token = SecretVault.Unprotect(item.Token);
                if (token.Length == 0) continue;
                tokens.Add(token);
                _inviteDates[CtrlProto.KeyId(token)] = item.CreatedAt;
            }
            return tokens;
        }
        catch (Exception ex)
        {
            AppLog.Error(ex, "invites-load");
            return Array.Empty<byte[]>();
        }
    }

    private void SaveContacts()
    {
        Write(_contactsPath, new ContactsDto
        {
            Contacts = _contacts.Select(c => new ContactDto
            {
                Id = c.Id,
                Name = c.Name,
                Avatar = c.AvatarColor,
                Endpoints = c.Endpoints.Select(e => $"{e.Host}:{e.Port}").ToList(),
                Secret = SecretVault.Protect(c.Secret),
                InviteKeyId = c.InviteKeyId,
                Alias = c.Alias,
                Blocked = c.Blocked,
                AddedAt = c.AddedAt,
            }).ToList(),
        });
    }

    private static void Write(string path, object value)
    {
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(value));
        File.Move(tmp, path, true);
    }

    private sealed class ProfileDto
    {
        public string? Id { get; set; }
        public string? Nickname { get; set; }
        public string? AvatarColor { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    private sealed class ContactsDto
    {
        public List<ContactDto> Contacts { get; set; } = new();
    }

    private sealed class ContactDto
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
        public string? Avatar { get; set; }
        public List<string> Endpoints { get; set; } = new();
        public string? Secret { get; set; }
        public string? InviteKeyId { get; set; }
        public string? Alias { get; set; }
        public bool Blocked { get; set; }
        public DateTime AddedAt { get; set; }
    }

    private sealed class InvitesDto
    {
        public List<InviteTokenDto> Tokens { get; set; } = new();
    }

    private sealed class InviteTokenDto
    {
        public string? Token { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}
