using System.Text.Json;

namespace FastSend.App;

internal sealed record RoomRecord(string Code, string Invite, DateTime CreatedAt);

/// <summary>
/// Guarda localmente a relação código curto (6 caracteres) -> convite FS-... completo.
/// Assim o código enviado para a outra pessoa pode ser curto sem enfraquecer a criptografia.
/// </summary>
internal sealed class RoomStore
{
    private const int MaxRooms = 24;
    private readonly string _path;

    public IReadOnlyList<RoomRecord> Rooms { get; private set; }

    public RoomStore(string? directory = null)
    {
        var dir = directory ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FastSend");
        Directory.CreateDirectory(dir);
        _path = Path.Combine(dir, "rooms.json");
        Rooms = Load();
    }

    public void Add(string code, string invite)
    {
        var normalized = RoomCode.Normalize(code);
        if (!RoomCode.IsValid(normalized)) throw new FormatException("Código de sala inválido.");
        var list = Rooms.Where(r => r.Code != normalized).ToList();
        list.Insert(0, new RoomRecord(normalized, invite, DateTime.UtcNow));
        Rooms = list.Take(MaxRooms).ToList();
        Save();
    }

    public string? Find(string? code)
    {
        var normalized = RoomCode.Normalize(code);
        return Rooms.FirstOrDefault(r => r.Code == normalized)?.Invite;
    }

    private List<RoomRecord> Load()
    {
        try
        {
            if (!File.Exists(_path)) return new List<RoomRecord>();
            var dto = JsonSerializer.Deserialize<RoomStoreDto>(File.ReadAllText(_path));
            return (dto?.Rooms ?? new List<RoomRecordDto>())
                .Where(r => RoomCode.IsValid(r.Code) && !string.IsNullOrWhiteSpace(r.Invite))
                .Select(r => new RoomRecord(RoomCode.Normalize(r.Code), r.Invite!, r.CreatedAt == default ? DateTime.UtcNow : r.CreatedAt))
                .OrderByDescending(r => r.CreatedAt)
                .Take(MaxRooms)
                .ToList();
        }
        catch (Exception ex)
        {
            AppLog.Error(ex, "rooms-load");
            return new List<RoomRecord>();
        }
    }

    private void Save()
    {
        try
        {
            var tmp = _path + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(new RoomStoreDto
            {
                Rooms = Rooms.Select(r => new RoomRecordDto { Code = r.Code, Invite = r.Invite, CreatedAt = r.CreatedAt }).ToList(),
            }));
            File.Move(tmp, _path, true);
        }
        catch (Exception ex)
        {
            AppLog.Error(ex, "rooms-save");
        }
    }

    private sealed class RoomStoreDto
    {
        public List<RoomRecordDto> Rooms { get; set; } = new();
    }

    private sealed class RoomRecordDto
    {
        public string? Code { get; set; }
        public string? Invite { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}
