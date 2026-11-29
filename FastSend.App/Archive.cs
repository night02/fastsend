using System.Security.Cryptography;

namespace FastSend.App;

internal sealed class FileEntry
{
    public required string RelativePath { get; init; }
    public required string FullPath { get; init; }
    public required long Size { get; init; }
    public required long Offset { get; init; }
}

/// <summary>
/// Representa o conteúdo de uma pasta (ou de um arquivo único) como um fluxo
/// linear de bytes, sem precisar gerar um .tar no disco.
/// </summary>
internal sealed class Archive
{
    public string Root { get; }
    public string DisplayName { get; }
    public List<FileEntry> Files { get; }
    public long TotalSize { get; }

    private Archive(string root, string displayName, List<FileEntry> files, long totalSize)
    {
        Root = root;
        DisplayName = displayName;
        Files = files;
        TotalSize = totalSize;
    }

    public static Archive FromSource(string path)
    {
        path = Path.GetFullPath(path);
        var items = new List<(string Rel, string Full, long Size)>();

        if (Directory.Exists(path))
        {
            var root = path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            foreach (var file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
            {
                var rel = Path.GetRelativePath(root, file).Replace('\\', '/');
                items.Add((rel, file, new FileInfo(file).Length));
            }
            items.Sort((a, b) => StringComparer.Ordinal.Compare(a.Rel, b.Rel));
            var files = new List<FileEntry>();
            long off = 0;
            foreach (var item in items)
            {
                files.Add(new FileEntry { RelativePath = item.Rel, FullPath = item.Full, Size = item.Size, Offset = off });
                off += item.Size;
            }
            return new Archive(root, Path.GetFileName(root), files, off);
        }

        if (File.Exists(path))
        {
            var size = new FileInfo(path).Length;
            var files = new List<FileEntry>
            {
                new() { RelativePath = Path.GetFileName(path), FullPath = path, Size = size, Offset = 0 },
            };
            return new Archive(Path.GetDirectoryName(path) ?? path, Path.GetFileName(path), files, size);
        }

        throw new FileNotFoundException("Caminho de origem não encontrado.", path);
    }

    /// <summary>Monta um convite com vários arquivos/pastas soltos.</summary>
    public static Archive FromPaths(IEnumerable<string> paths)
    {
        var items = new List<(string Rel, string Full, long Size)>();
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void Add(string relative, string full)
        {
            var rel = relative.Replace('\\', '/');
            if (!used.Add(rel)) rel = $"{items.Count + 1:00}-{rel}";
            items.Add((rel, full, new FileInfo(full).Length));
        }

        foreach (var raw in paths)
        {
            var path = Path.GetFullPath(raw);
            if (Directory.Exists(path))
            {
                var root = Path.GetFileName(path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                if (string.IsNullOrWhiteSpace(root)) root = "pasta";
                foreach (var file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
                    Add(root + "/" + Path.GetRelativePath(path, file), file);
            }
            else if (File.Exists(path))
            {
                Add(Path.GetFileName(path), path);
            }
            else
            {
                throw new FileNotFoundException("Um dos itens não existe mais.", path);
            }
        }

        if (items.Count == 0) throw new IOException("Nenhum arquivo para enviar.");

        var files = new List<FileEntry>();
        long off = 0;
        foreach (var item in items)
        {
            files.Add(new FileEntry { RelativePath = item.Rel, FullPath = item.Full, Size = item.Size, Offset = off });
            off += item.Size;
        }
        var first = Path.GetDirectoryName(items[0].Full) ?? Path.GetTempPath();
        var name = items.Count == 1 ? Path.GetFileName(items[0].Rel) : $"{items.Count} arquivos";
        return new Archive(first, name, files, off);
    }

    public static async Task<(Archive Archive, string PartPath)> PrepareOutputAsync(
        string destination,
        List<FileMsg>? fileMessages,
        long totalSize,
        bool force)
    {
        var dest = Path.GetFullPath(destination);
        var isFolderMode = fileMessages is not null;

        if (File.Exists(dest) || Directory.Exists(dest))
        {
            if (!force) throw new IOException("O destino já existe. Marque sobrescrever.");
            if (Directory.Exists(dest)) Directory.Delete(dest, true);
            else File.Delete(dest);
        }

        var partRoot = dest + ".part";
        if (Directory.Exists(partRoot)) Directory.Delete(partRoot, true);
        if (File.Exists(partRoot)) File.Delete(partRoot);

        var files = new List<FileEntry>();
        long off = 0;

        if (isFolderMode)
        {
            Directory.CreateDirectory(partRoot);
            foreach (var f in fileMessages!)
            {
                var rel = f.P ?? throw new InvalidDataException("Arquivo sem nome no manifesto.");
                var full = SafePath(partRoot, rel);
                var dir = Path.GetDirectoryName(full);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                using var stream = new FileStream(full, FileMode.Create, FileAccess.Write, FileShare.Read, bufferSize: 64 * 1024, FileOptions.Asynchronous);
                var size = Math.Max(0, f.S);
                if (size > 0) stream.SetLength(size);
                files.Add(new FileEntry { RelativePath = rel.Replace('\\', '/'), FullPath = full, Size = size, Offset = off });
                off += size;
            }
        }
        else
        {
            using var stream = new FileStream(partRoot, FileMode.Create, FileAccess.Write, FileShare.Read, bufferSize: 64 * 1024, FileOptions.Asynchronous);
            if (totalSize > 0) stream.SetLength(totalSize);
            files.Add(new FileEntry { RelativePath = Path.GetFileName(dest), FullPath = partRoot, Size = totalSize, Offset = 0 });
            off = totalSize;
        }

        var archive = new Archive(partRoot, Path.GetFileName(dest), files, off);
        await Task.CompletedTask;
        return (archive, partRoot);
    }

    public static Archive FromPart(string destination, List<FileMsg>? fileMessages, long totalSize, string partRoot)
    {
        var dest = Path.GetFullPath(destination);
        var files = new List<FileEntry>();
        long off = 0;

        if (fileMessages is not null)
        {
            foreach (var f in fileMessages)
            {
                var rel = f.P ?? throw new InvalidDataException("Arquivo sem nome no manifesto.");
                var size = Math.Max(0, f.S);
                files.Add(new FileEntry
                {
                    RelativePath = rel.Replace('\\', '/'),
                    FullPath = SafePath(partRoot, rel),
                    Size = size,
                    Offset = off,
                });
                off += size;
            }
        }
        else
        {
            files.Add(new FileEntry
            {
                RelativePath = Path.GetFileName(dest),
                FullPath = partRoot,
                Size = totalSize,
                Offset = 0,
            });
            off = totalSize;
        }

        return new Archive(partRoot, Path.GetFileName(dest), files, off);
    }

    public static void Finalize(Archive archive, string destination, bool isFolderMode)
    {
        var dest = Path.GetFullPath(destination);
        if (File.Exists(dest) || Directory.Exists(dest))
        {
            if (Directory.Exists(dest)) Directory.Delete(dest, true);
            else File.Delete(dest);
        }
        if (isFolderMode) Directory.Move(archive.Root, dest);
        else File.Move(archive.Root, dest);
    }

    public Msg ToManifest(string name, int chunkSize, long chunks, string sha256)
    {
        var msg = new Msg
        {
            Name = name,
            Size = TotalSize,
            ChunkSize = chunkSize,
            Chunks = chunks,
            Sha256 = sha256,
            Files = Files.Select(f => new FileMsg { P = f.RelativePath, S = f.Size, O = f.Offset }).ToList(),
        };
        return msg;
    }

    public async Task<string> ComputeSha256Async()
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        using var reader = OpenReader();
        var buffer = new byte[16 * 1024 * 1024];
        long offset = 0;
        while (offset < TotalSize)
        {
            var n = await reader.ReadAtAsync(offset, buffer, buffer.Length);
            if (n == 0) break;
            hash.AppendData(buffer, 0, n);
            offset += n;
        }
        return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
    }

    public ArchiveReader OpenReader() => new(this);
    public ArchiveWriter OpenWriter() => new(this);

    private static string SafePath(string root, string relative)
    {
        var rootFull = Path.GetFullPath(root);
        var full = Path.GetFullPath(Path.Combine(rootFull, relative.Replace('/', Path.DirectorySeparatorChar)));
        var prefix = rootFull.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && full != rootFull)
            throw new InvalidDataException("Caminho inválido no manifesto.");
        return full;
    }
}

internal sealed class ArchiveReader : IDisposable
{
    private readonly Archive _archive;
    private readonly Dictionary<string, FileStream> _streams = new(StringComparer.OrdinalIgnoreCase);

    public ArchiveReader(Archive archive) => _archive = archive;

    private FileStream Stream(FileEntry entry)
    {
        if (_streams.TryGetValue(entry.FullPath, out var existing)) return existing;
        var stream = new FileStream(
            entry.FullPath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite,
            bufferSize: 64 * 1024,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        _streams[entry.FullPath] = stream;
        return stream;
    }

    private FileEntry? FindEntry(long offset)
    {
        var files = _archive.Files;
        if (files.Count == 0) return null;

        int lo = 0, hi = files.Count - 1, ans = -1;
        while (lo <= hi)
        {
            var mid = (lo + hi) / 2;
            if (files[mid].Offset <= offset)
            {
                ans = mid;
                lo = mid + 1;
            }
            else hi = mid - 1;
        }
        if (ans < 0) ans = 0;
        while (ans < files.Count && offset >= files[ans].Offset + files[ans].Size && files[ans].Size > 0)
            ans++;
        if (ans >= files.Count) return null;
        return files[ans];
    }

    public async Task<int> ReadAtAsync(long offset, byte[] buffer, int count)
    {
        if (count <= 0 || offset >= _archive.TotalSize) return 0;
        var written = 0;
        var currentOffset = offset;

        while (written < count && currentOffset < _archive.TotalSize)
        {
            var entry = FindEntry(currentOffset);
            if (entry is null || entry.Size <= 0) break;

            var end = entry.Offset + entry.Size;
            if (currentOffset < entry.Offset)
            {
                currentOffset = entry.Offset;
                if (currentOffset >= _archive.TotalSize) break;
                continue;
            }
            if (currentOffset >= end) continue;

            var fs = Stream(entry);
            fs.Position = currentOffset - entry.Offset;
            var want = (int)Math.Min(count - written, end - currentOffset);
            var n = await fs.ReadAsync(buffer.AsMemory(written, want));
            if (n == 0) throw new EndOfStreamException("Arquivo de origem mudou durante o envio.");
            written += n;
            currentOffset += n;
        }
        return written;
    }

    public void Dispose()
    {
        foreach (var s in _streams.Values) s.Dispose();
        _streams.Clear();
    }
}

internal sealed class ArchiveWriter : IDisposable
{
    private readonly Archive _archive;
    private readonly Dictionary<string, FileStream> _streams = new(StringComparer.OrdinalIgnoreCase);

    public ArchiveWriter(Archive archive) => _archive = archive;

    private FileStream Stream(FileEntry entry)
    {
        if (_streams.TryGetValue(entry.FullPath, out var existing)) return existing;
        var stream = new FileStream(
            entry.FullPath,
            FileMode.Open,
            FileAccess.Write,
            FileShare.ReadWrite,
            bufferSize: 64 * 1024,
            FileOptions.Asynchronous);
        _streams[entry.FullPath] = stream;
        return stream;
    }

    private FileEntry? FindEntry(long offset)
    {
        var files = _archive.Files;
        if (files.Count == 0) return null;

        int lo = 0, hi = files.Count - 1, ans = -1;
        while (lo <= hi)
        {
            var mid = (lo + hi) / 2;
            if (files[mid].Offset <= offset)
            {
                ans = mid;
                lo = mid + 1;
            }
            else hi = mid - 1;
        }
        if (ans < 0) ans = 0;
        while (ans < files.Count && offset >= files[ans].Offset + files[ans].Size && files[ans].Size > 0)
            ans++;
        if (ans >= files.Count) return null;
        return files[ans];
    }

    public async Task WriteAtAsync(long offset, byte[] data, int count)
    {
        if (count <= 0) return;
        var written = 0;
        var currentOffset = offset;

        while (written < count && currentOffset < _archive.TotalSize)
        {
            var entry = FindEntry(currentOffset);
            if (entry is null || entry.Size <= 0) break;

            var end = entry.Offset + entry.Size;
            if (currentOffset < entry.Offset)
            {
                currentOffset = entry.Offset;
                if (currentOffset >= _archive.TotalSize) break;
                continue;
            }
            if (currentOffset >= end) continue;

            var fs = Stream(entry);
            fs.Position = currentOffset - entry.Offset;
            var want = (int)Math.Min(count - written, end - currentOffset);
            await fs.WriteAsync(data.AsMemory(written, want));
            written += want;
            currentOffset += want;
        }
    }

    public async Task FlushAsync()
    {
        foreach (var stream in _streams.Values) await stream.FlushAsync();
    }

    public void Dispose()
    {
        foreach (var s in _streams.Values) s.Dispose();
        _streams.Clear();
    }
}
