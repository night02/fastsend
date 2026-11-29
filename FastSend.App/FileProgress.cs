namespace FastSend.App;

/// <summary>Progresso de um arquivo dentro do fluxo linear do arquivamento.</summary>
internal sealed record FileProgress(
    string Name,
    long Done,
    long Total,
    int Index,
    int Count);

/// <summary>
/// Converte chunks concluídos em progresso por arquivo. O mesmo chunk pode ser
/// servido a várias conexões; apenas a primeira marcação conta.
/// </summary>
internal sealed class FileProgressTracker
{
    private readonly List<FileEntry> _files;
    private readonly long _chunkSize;
    private readonly long _total;
    private readonly long[] _done;
    private readonly HashSet<long> _chunks = new();
    private readonly object _sync = new();
    private long _uniqueBytes;

    public FileProgressTracker(IReadOnlyList<FileEntry> files, long chunkSize, long total)
    {
        _files = files.OrderBy(f => f.Offset).ToList();
        _chunkSize = Math.Max(1, chunkSize);
        _total = Math.Max(0, total);
        _done = new long[_files.Count];
    }

    public long UniqueBytes
    {
        get { lock (_sync) return _uniqueBytes; }
    }

    /// <summary>Marca um chunk como concluído e devolve os bytes realmente novos.</summary>
    public long Mark(long chunkIndex, int bytes)
    {
        if (chunkIndex < 0) return 0;
        var start = chunkIndex * _chunkSize;
        var end = Math.Min(_total, start + _chunkSize);
        if (end < start) return 0;

        lock (_sync)
        {
            if (!_chunks.Add(chunkIndex)) return 0;

            var delta = 0L;
            for (var i = 0; i < _files.Count; i++)
            {
                var file = _files[i];
                var fileStart = file.Offset;
                var fileEnd = fileStart + Math.Max(0, file.Size);
                var overlapStart = Math.Max(start, fileStart);
                var overlapEnd = Math.Min(end, fileEnd);
                if (overlapEnd <= overlapStart) continue;
                var n = overlapEnd - overlapStart;
                _done[i] = Math.Min(Math.Max(0, file.Size), _done[i] + n);
                delta += n;
            }

            var gained = bytes > 0 ? bytes : delta;
            _uniqueBytes += gained;
            return gained;
        }
    }

    public FileProgress Snapshot(string fallbackName)
    {
        lock (_sync)
        {
            if (_files.Count == 0) return new FileProgress(fallbackName, 0, 0, -1, 0);

            var index = -1;
            for (var i = 0; i < _files.Count; i++)
            {
                if (_done[i] < Math.Max(0, _files[i].Size)) { index = i; break; }
            }
            if (index < 0)
            {
                for (var i = _files.Count - 1; i >= 0; i--)
                {
                    if (_files[i].Size > 0) { index = i; break; }
                }
                if (index < 0) index = _files.Count - 1;
            }

            var file = _files[index];
            var name = string.IsNullOrWhiteSpace(file.RelativePath) ? fallbackName : file.RelativePath;
            return new FileProgress(name, _done[index], Math.Max(0, file.Size), index, _files.Count);
        }
    }

    public void ApplyTo(TransferStatus status, string fallbackName)
    {
        var p = Snapshot(fallbackName);
        status.CurrentFileName = p.Name;
        status.CurrentFileDone = p.Done;
        status.CurrentFileTotal = p.Total;
        status.CurrentFileIndex = p.Index;
        status.CurrentFileCount = p.Count;
    }
}
