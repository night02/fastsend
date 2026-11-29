using System.Text.Json;

namespace FastSend.App;

internal sealed record PendingFriendRequest(string Code, string Name, DateTime ExpiresAt);

internal sealed record TransferHistoryItem(
    string Direction,
    string Name,
    long Bytes,
    bool Success,
    DateTime At,
    string? Peer,
    string? Path = null,
    string? Duration = null,
    string? AvgSpeed = null,
    string? Sha256 = null,
    string? StatusDetail = null);

/// <summary>
/// Preferências e pequenos estados locais que não são segredos: endpoint
/// público/DDNS, limite de velocidade, pedidos pendentes e histórico.
/// </summary>
internal sealed class LocalSettings
{
    private readonly string _path;

    public string PublicHost { get; set; } = "";
    public int SpeedLimitMb { get; set; }
    public string? LastSeenVersion { get; set; }
    public string? DownloadDir { get; set; }
    public bool AutoCheckUpdates { get; set; } = true;
    public bool MinimizeToTray { get; set; } = true;
    public bool NotifyOnComplete { get; set; } = true;
    public bool OverwriteDefault { get; set; }
    public bool StartWithWindows { get; set; }
    public bool StartMinimized { get; set; } = true;
    public bool RelayEnabled { get; set; }
    public string RelayUrl { get; set; } = "";
    public string StunServer { get; set; } = "stun.l.google.com:19302";
    public List<PendingFriendRequest> PendingRequests { get; set; } = new();
    public List<TransferHistoryItem> History { get; set; } = new();

    private LocalSettings(string path) => _path = path;

    public static LocalSettings Load()
    {
        var dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FastSend");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "settings.json");
        var settings = new LocalSettings(path);
        try
        {
            if (!File.Exists(path)) return settings;
            var dto = JsonSerializer.Deserialize<SettingsDto>(File.ReadAllText(path));
            if (dto is null) return settings;

            settings.PublicHost = dto.PublicHost ?? "";
            settings.SpeedLimitMb = Math.Clamp(dto.SpeedLimitMb, 0, 1024);
            settings.LastSeenVersion = string.IsNullOrWhiteSpace(dto.LastSeenVersion) ? null : dto.LastSeenVersion.Trim();
            settings.DownloadDir = string.IsNullOrWhiteSpace(dto.DownloadDir) ? null : dto.DownloadDir.Trim();
            settings.AutoCheckUpdates = dto.AutoCheckUpdates ?? true;
            settings.MinimizeToTray = dto.MinimizeToTray ?? true;
            settings.NotifyOnComplete = dto.NotifyOnComplete ?? true;
            settings.OverwriteDefault = dto.OverwriteDefault;
            settings.StartWithWindows = dto.StartWithWindows;
            settings.StartMinimized = dto.StartMinimized ?? true;
            settings.RelayEnabled = dto.RelayEnabled;
            settings.RelayUrl = dto.RelayUrl ?? "";
            settings.StunServer = string.IsNullOrWhiteSpace(dto.StunServer) ? "stun.l.google.com:19302" : dto.StunServer.Trim();
            settings.PendingRequests = (dto.Pending ?? new List<PendingDto>())
                .Where(p => !string.IsNullOrWhiteSpace(p.Code) && p.ExpiresAt > DateTime.UtcNow)
                .Select(p => new PendingFriendRequest(p.Code!, p.Name ?? "Amigo", p.ExpiresAt))
                .ToList();
            settings.History = (dto.History ?? new List<HistoryDto>())
                .OrderByDescending(h => h.At)
                .Take(30)
                .Select(h => new TransferHistoryItem(
                    h.Direction ?? "send", h.Name ?? "—", h.Bytes, h.Success, h.At, h.Peer, h.Path,
                    h.Duration, h.AvgSpeed, h.Sha256, h.StatusDetail))
                .ToList();
        }
        catch (Exception ex)
        {
            AppLog.Error(ex, "settings-load");
        }
        return settings;
    }

    public void Save()
    {
        try
        {
            var dto = new SettingsDto
            {
                PublicHost = PublicHost,
                SpeedLimitMb = SpeedLimitMb,
                LastSeenVersion = LastSeenVersion,
                DownloadDir = DownloadDir,
                AutoCheckUpdates = AutoCheckUpdates,
                MinimizeToTray = MinimizeToTray,
                NotifyOnComplete = NotifyOnComplete,
                OverwriteDefault = OverwriteDefault,
                StartWithWindows = StartWithWindows,
                StartMinimized = StartMinimized,
                RelayEnabled = RelayEnabled,
                RelayUrl = RelayUrl,
                StunServer = StunServer,
                Pending = PendingRequests
                    .Where(p => p.ExpiresAt > DateTime.UtcNow)
                    .Select(p => new PendingDto { Code = p.Code, Name = p.Name, ExpiresAt = p.ExpiresAt })
                    .ToList(),
                History = History
                    .OrderByDescending(h => h.At)
                    .Take(30)
                    .Select(h => new HistoryDto
                    {
                        Direction = h.Direction,
                        Name = h.Name,
                        Bytes = h.Bytes,
                        Success = h.Success,
                        At = h.At,
                        Peer = h.Peer,
                        Path = h.Path,
                        Duration = h.Duration,
                        AvgSpeed = h.AvgSpeed,
                        Sha256 = h.Sha256,
                        StatusDetail = h.StatusDetail,
                    })
                    .ToList(),
            };
            var tmp = _path + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(dto));
            File.Move(tmp, _path, true);
        }
        catch (Exception ex)
        {
            AppLog.Error(ex, "settings-save");
        }
    }

    public void AddPending(string code, string name, TimeSpan lifetime)
    {
        PendingRequests.RemoveAll(p => p.Code == code || p.Name == name);
        PendingRequests.Add(new PendingFriendRequest(code, name, DateTime.UtcNow.Add(lifetime)));
        Save();
    }

    public void RemovePending(string code)
    {
        PendingRequests.RemoveAll(p => p.Code == code);
        Save();
    }

    public void PrunePending() => PendingRequests.RemoveAll(p => p.ExpiresAt <= DateTime.UtcNow);

    public void AddHistory(TransferHistoryItem item)
    {
        History.Insert(0, item);
        if (History.Count > 30) History.RemoveRange(30, History.Count - 30);
        Save();
    }

    public void ClearHistory()
    {
        History.Clear();
        Save();
    }

    public bool MarkVersionSeen(string version)
    {
        if (string.Equals(LastSeenVersion, version, StringComparison.OrdinalIgnoreCase)) return false;
        LastSeenVersion = version;
        Save();
        return true;
    }

    private sealed class SettingsDto
    {
        public string? PublicHost { get; set; }
        public int SpeedLimitMb { get; set; }
        public string? LastSeenVersion { get; set; }
        public string? DownloadDir { get; set; }
        public bool? AutoCheckUpdates { get; set; }
        public bool? MinimizeToTray { get; set; }
        public bool? NotifyOnComplete { get; set; }
        public bool OverwriteDefault { get; set; }
        public bool StartWithWindows { get; set; }
        public bool? StartMinimized { get; set; }
        public bool RelayEnabled { get; set; }
        public string? RelayUrl { get; set; }
        public string? StunServer { get; set; }
        public List<PendingDto>? Pending { get; set; }
        public List<HistoryDto>? History { get; set; }
    }

    private sealed class PendingDto
    {
        public string? Code { get; set; }
        public string? Name { get; set; }
        public DateTime ExpiresAt { get; set; }
    }

    private sealed class HistoryDto
    {
        public string? Direction { get; set; }
        public string? Name { get; set; }
        public long Bytes { get; set; }
        public bool Success { get; set; }
        public DateTime At { get; set; }
        public string? Peer { get; set; }
        public string? Path { get; set; }
        public string? Duration { get; set; }
        public string? AvgSpeed { get; set; }
        public string? Sha256 { get; set; }
        public string? StatusDetail { get; set; }
    }
}
