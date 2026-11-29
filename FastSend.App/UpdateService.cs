using System.Diagnostics;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Reflection;
using System.Text.Json;

namespace FastSend.App;

internal sealed record UpdateInfo(
    string Version,
    string AssetName,
    string DownloadUrl,
    string ReleaseUrl,
    string? Notes,
    string ChecksumUrl,
    string Sha256);

internal static class UpdateService
{
    public const string Repo = "night02/fastsend";
    private const string ApiUrl = $"https://api.github.com/repos/{Repo}/releases/latest";
    private const string AssetName = "FastSend.exe";
    private const long MaxDownloadBytes = 200L * 1024 * 1024;

    public static string CurrentVersion =>
        typeof(UpdateService).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";

    public static string UpdateResultPath =>
        Path.Combine(Path.GetTempPath(), "fastsend-update-result.json");

    private static readonly HttpClient Client = CreateClient();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromMinutes(12) };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("FastSend", CurrentVersion));
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        return client;
    }

    public static async Task<UpdateInfo?> CheckAsync(CancellationToken ct = default)
    {
        using var response = await Client.GetAsync(ApiUrl, HttpCompletionOption.ResponseHeadersRead, ct);
        if (!response.IsSuccessStatusCode) return null;

        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
        var root = doc.RootElement;

        var tag = root.TryGetProperty("tag_name", out var tagProp) ? tagProp.GetString() : null;
        if (string.IsNullOrWhiteSpace(tag)) return null;

        var version = tag.TrimStart('v', 'V');
        if (!IsNewer(CurrentVersion, version)) return null;

        string? downloadUrl = null;
        string? checksumUrl = null;
        if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
        {
            foreach (var asset in assets.EnumerateArray())
            {
                var name = asset.TryGetProperty("name", out var n) ? n.GetString() : null;
                var url = asset.TryGetProperty("browser_download_url", out var u) ? u.GetString() : null;
                if (url is null) continue;
                if (string.Equals(name, AssetName, StringComparison.OrdinalIgnoreCase)) downloadUrl = url;
                if (string.Equals(name, AssetName + ".sha256", StringComparison.OrdinalIgnoreCase)) checksumUrl = url;
            }
        }

        // Sem checksum publicado, o auto-install não é aceito.
        if (downloadUrl is null || checksumUrl is null) return null;

        using var checksumResponse = await Client.GetAsync(checksumUrl, HttpCompletionOption.ResponseHeadersRead, ct);
        if (!checksumResponse.IsSuccessStatusCode) return null;
        var checksumText = await checksumResponse.Content.ReadAsStringAsync(ct);
        var sha256 = checksumText.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault(p => p.Length == 64 && p.All(Uri.IsHexDigit));
        if (sha256 is null) return null;

        var releaseUrl = root.TryGetProperty("html_url", out var h) ? h.GetString() : $"https://github.com/{Repo}/releases";
        var notes = root.TryGetProperty("body", out var b) ? b.GetString() : null;
        return new UpdateInfo(
            version,
            AssetName,
            downloadUrl,
            releaseUrl ?? $"https://github.com/{Repo}/releases",
            notes,
            checksumUrl,
            sha256.ToUpperInvariant());
    }

    public static async Task<string> DownloadAsync(UpdateInfo info, IProgress<double>? progress, CancellationToken ct = default)
    {
        using var response = await Client.GetAsync(info.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();

        var total = response.Content.Headers.ContentLength ?? 0;
        if (total > MaxDownloadBytes) throw new IOException("Atualizador maior que o permitido.");

        // Nome único evita colisão com downloads anteriores ou com o antivírus.
        var temp = Path.Combine(
            Path.GetTempPath(),
            $"FastSend-{Sanitize(info.Version)}-{Guid.NewGuid():N}-update.exe");

        try
        {
            await using (var source = await response.Content.ReadAsStreamAsync(ct))
            await using (var target = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None, 128 * 1024, true))
            {
                var buffer = new byte[128 * 1024];
                long readTotal = 0;
                while (true)
                {
                    var n = await source.ReadAsync(buffer.AsMemory(0, buffer.Length), ct);
                    if (n == 0) break;
                    await target.WriteAsync(buffer.AsMemory(0, n), ct);
                    readTotal += n;
                    if (total > 0) progress?.Report(Math.Clamp((double)readTotal / total, 0, 1));
                }

                if (readTotal < 1024 * 1024)
                    throw new IOException("Download da atualização falhou ou está corrompido.");
            }

            // O arquivo de escrita precisa ser fechado antes da verificação.
            string actual;
            await using (var verify = new FileStream(temp, FileMode.Open, FileAccess.Read, FileShare.Read, 128 * 1024, true))
            {
                actual = Convert.ToHexString(await SHA256.HashDataAsync(verify, ct));
            }

            if (!string.Equals(actual, info.Sha256, StringComparison.OrdinalIgnoreCase))
                throw new IOException("Hash da atualização não confere com a release. Instalação cancelada.");

            return temp;
        }
        catch
        {
            try { File.Delete(temp); } catch { }
            throw;
        }
    }

    /// <summary>
    /// Grava um atualizador destacado que espera o app fechar, substitui o exe
    /// e relança. Não pede confirmação e não depende de .NET instalado.
    /// </summary>
    public static void ApplyAndRestart(string downloadedExe, string version)
    {
        var exePath = Environment.ProcessPath
            ?? Path.Combine(AppContext.BaseDirectory, "FastSend.exe");
        var script = Path.Combine(Path.GetTempPath(), "FastSend-Updater.ps1");

        var ps = $@"
$exePath = {PsQuote(exePath)}
$newExe  = {PsQuote(downloadedExe)}
$version = {PsQuote(version)}
$result  = {PsQuote(UpdateResultPath)}

function Write-Result([bool]$Ok, [string]$Message) {{
    $payload = [ordered]@{{ ok = $Ok; version = $version; at = (Get-Date -Format o) }}
    if (-not $Ok -and $Message) {{ $payload['error'] = $Message }}
    $json = $payload | ConvertTo-Json -Compress
    [System.IO.File]::WriteAllText($result, $json, [System.Text.UTF8Encoding]::new($false))
}}

try {{
    $deadline = (Get-Date).AddSeconds(60)
    do {{
        $running = @(Get-Process -Name 'FastSend' -ErrorAction SilentlyContinue | Where-Object {{
            try {{ [System.IO.Path]::GetFullPath($_.Path) -eq [System.IO.Path]::GetFullPath($exePath) }}
            catch {{ $false }}
        }})
        if ($running.Count -eq 0) {{ break }}
        Start-Sleep -Milliseconds 250
    }} while ((Get-Date) -lt $deadline)

    if ($running.Count -gt 0) {{ $running | Stop-Process -Force -ErrorAction SilentlyContinue }}
    Start-Sleep -Milliseconds 600

    Copy-Item -LiteralPath $newExe -Destination $exePath -Force
    Remove-Item -LiteralPath $newExe -Force -ErrorAction SilentlyContinue
    Start-Process -FilePath $exePath -WorkingDirectory (Split-Path -Parent $exePath)
    Write-Result $true ''
}} catch {{
    Write-Result $false $_.Exception.Message
}}
";
        File.WriteAllText(script, ps);

        var psi = new ProcessStartInfo("powershell.exe")
        {
            Arguments = $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"{script}\"",
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden,
        };
        Process.Start(psi);
    }

    private static string PsQuote(string value) => "'" + value.Replace("'", "''") + "'";

    private static string Sanitize(string value) =>
        new(value.Where(c => char.IsLetterOrDigit(c) || c is '.' or '-').ToArray());

    private static bool IsNewer(string current, string latest)
    {
        static int[] Parse(string raw)
        {
            var text = raw.Trim().TrimStart('v', 'V').Split('+')[0].Split('-')[0];
            return text.Split('.').Select(p => int.TryParse(p, out var n) ? n : 0).ToArray();
        }

        var a = Parse(current);
        var b = Parse(latest);
        for (var i = 0; i < Math.Max(a.Length, b.Length); i++)
        {
            var av = i < a.Length ? a[i] : 0;
            var bv = i < b.Length ? b[i] : 0;
            if (bv > av) return true;
            if (bv < av) return false;
        }
        return false;
    }
}
