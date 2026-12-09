using System.Buffers.Binary;
using System.Diagnostics;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;

namespace Mizon.Server.Logic.Operations.Musics.Recognition;

public readonly record struct AcousticPosting(int FileId, int Frame);

public sealed class AcousticIndex(string root) : IDisposable
{
    public const int FormatVersion = 1;
    public const int BucketBytes = 20;
    public const int PostingBytes = 8;
    public const int FileBytes = 36;
    public const int PostingLimit = 192;
    private readonly Lock _gate = new();
    private readonly string _root = Path.GetFullPath(root);
    private Snapshot? _current;
    private long _nextRefresh;
    private bool _disposed;

    public Lease? Open()
    {
        lock (_gate)
        {
            if (_disposed)
                return null;
            var now = Stopwatch.GetTimestamp();
            if (now >= _nextRefresh)
            {
                _nextRefresh = now + Stopwatch.Frequency;
                Refresh();
            }
            if (_current is not { } snapshot)
                return null;
            snapshot.AddReference();
            return new(snapshot);
        }
    }

    private void Refresh()
    {
        try
        {
            var pointer = Path.Combine(_root, "current");
            if (new FileInfo(pointer).Length != 32 || !Guid.TryParseExact(File.ReadAllText(pointer), "N", out var id))
                return;
            if (_current?.Id == id)
                return;
            var replacement = new Snapshot(Path.Combine(_root, id.ToString("N")), id);
            var previous = _current;
            _current = replacement;
            previous?.Release();
        }
        catch (IOException) { }
        catch (InvalidDataException) { }
        catch (UnauthorizedAccessException) { }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
            _current?.Release();
            _current = null;
        }
    }

    public sealed class Lease : IDisposable
    {
        private Snapshot? _snapshot;

        internal Lease(Snapshot snapshot) => _snapshot = snapshot;

        public ReadOnlySpan<AcousticPosting> Find(ulong hash) =>
            (_snapshot ?? throw new ObjectDisposedException(nameof(Lease))).Find(hash);

        public string? GetFileHash(int fileId) =>
            (_snapshot ?? throw new ObjectDisposedException(nameof(Lease))).GetFileHash(fileId);

        public void Dispose() => Interlocked.Exchange(ref _snapshot, null)?.Release();
    }

    internal sealed class Snapshot
    {
        private readonly MappedTable _buckets;
        private readonly MappedTable _postings;
        private readonly MappedTable _files;
        private int _references = 1;
        public Guid Id { get; }

        public Snapshot(string directory, Guid id)
        {
            Id = id;
            var versionFile = Path.Combine(directory, "version");
            if (new FileInfo(versionFile).Length != 1 || File.ReadAllText(versionFile) != "1" || !BitConverter.IsLittleEndian)
                throw new InvalidDataException("Unknown acoustic index format.");
            _buckets = MappedTable.Open(Path.Combine(directory, "buckets"), BucketBytes);
            try
            {
                _postings = MappedTable.Open(Path.Combine(directory, "postings"), PostingBytes);
                try { _files = MappedTable.Open(Path.Combine(directory, "files"), FileBytes); }
                catch { _postings.Dispose(); throw; }
            }
            catch { _buckets.Dispose(); throw; }
        }

        public void AddReference() => Interlocked.Increment(ref _references);

        public void Release()
        {
            if (Interlocked.Decrement(ref _references) != 0)
                return;
            _files.Dispose();
            _postings.Dispose();
            _buckets.Dispose();
        }

        public ReadOnlySpan<AcousticPosting> Find(ulong hash)
        {
            var low = 0L;
            var high = _buckets.Length / BucketBytes;
            while (low < high)
            {
                var middle = low + ((high - low) >> 1);
                var row = _buckets.Read(middle * BucketBytes, BucketBytes);
                var value = BinaryPrimitives.ReadUInt64LittleEndian(row);
                if (value == hash)
                {
                    var offset = BinaryPrimitives.ReadInt64LittleEndian(row[8..]);
                    var count = BinaryPrimitives.ReadInt32LittleEndian(row[16..]);
                    if (count is <= 0 or > PostingLimit || offset < 0 ||
                        offset > _postings.Length - count * PostingBytes)
                        return [];
                    return MemoryMarshal.Cast<byte, AcousticPosting>(_postings.Read(offset, count * PostingBytes));
                }
                if (value < hash) low = middle + 1;
                else high = middle;
            }
            return [];
        }

        public string? GetFileHash(int id)
        {
            var low = 0L;
            var high = _files.Length / FileBytes;
            while (low < high)
            {
                var middle = low + ((high - low) >> 1);
                var row = _files.Read(middle * FileBytes, FileBytes);
                var value = BinaryPrimitives.ReadInt32LittleEndian(row);
                if (value == id) return Convert.ToHexStringLower(row[4..]);
                if (value < id) low = middle + 1;
                else high = middle;
            }
            return null;
        }
    }

    private sealed unsafe class MappedTable : IDisposable
    {
        private readonly MemoryMappedFile _map;
        private readonly MemoryMappedViewAccessor _view;
        private byte* _start;
        public long Length { get; }

        private MappedTable(MemoryMappedFile map, MemoryMappedViewAccessor view, long length)
        {
            _map = map;
            _view = view;
            Length = length;
            _view.SafeMemoryMappedViewHandle.AcquirePointer(ref _start);
            _start += _view.PointerOffset;
        }

        public static MappedTable Open(string path, int rowSize)
        {
            var length = new FileInfo(path).Length;
            if (length == 0 || length % rowSize != 0)
                throw new InvalidDataException("Incomplete acoustic index table.");
            var map = MemoryMappedFile.CreateFromFile(path, FileMode.Open, null, 0, MemoryMappedFileAccess.Read);
            try
            {
                var view = map.CreateViewAccessor(0, length, MemoryMappedFileAccess.Read);
                try { return new MappedTable(map, view, length); }
                catch { view.Dispose(); throw; }
            }
            catch { map.Dispose(); throw; }
        }

        public ReadOnlySpan<byte> Read(long offset, int length) => new(_start + offset, length);

        public void Dispose()
        {
            _view.SafeMemoryMappedViewHandle.ReleasePointer();
            _view.Dispose();
            _map.Dispose();
        }
    }
}
