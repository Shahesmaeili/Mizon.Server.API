using Mizon.API.AudioFingerprinting;
using Mizon.Server.Logic.Operations.Musics.Recognition;

internal sealed class IndexWriter : IDisposable
{
    private const int RunSize = 131_072;
    private const int MergeFanIn = 32;
    private readonly string _root;
    private readonly string _generation = Guid.NewGuid().ToString("N");
    private readonly List<Posting> _buffer = new(RunSize);
    private readonly List<string> _runs = [];
    private readonly BinaryWriter _files;
    private int _nextRun;
    private int _lastFileId;
    private bool _published;

    public IndexWriter(string root)
    {
        _root = root;
        Workspace = Path.Combine(root, _generation);
        Directory.CreateDirectory(Workspace);
        _files = CreateWriter("files");
    }

    public string Workspace { get; }

    public void Add(int fileId, ReadOnlySpan<byte> sha, List<AudioFingerprintPoint> points, CancellationToken token)
    {
        if (fileId <= _lastFileId || sha.Length != 32)
            throw new InvalidDataException("Index file IDs must be unique and ascending.");
        _lastFileId = fileId;
        _files.Write(fileId);
        _files.Write(sha);
        foreach (var point in points)
        {
            _buffer.Add(new(point.Hash, fileId, point.Frame));
            if (_buffer.Count == RunSize)
                Spill(token);
        }
    }

    public (long Buckets, long Postings) Publish(CancellationToken token)
    {
        _files.Flush();
        ((FileStream)_files.BaseStream).Flush(flushToDisk: true);
        _files.Dispose();
        Spill(token);
        while (_runs.Count > MergeFanIn)
        {
            var next = new List<string>();
            foreach (var group in _runs.Chunk(MergeFanIn))
            {
                var path = NextRun();
                using (var output = CreateRunWriter(path))
                    Merge(group, item => Write(output, item), token);
                foreach (var old in group)
                    File.Delete(old);
                next.Add(path);
            }
            _runs.Clear();
            _runs.AddRange(next);
        }

        long bucketCount = 0, postingCount = 0;
        using (var buckets = CreateWriter("buckets"))
        using (var postings = CreateWriter("postings"))
        {
            var bucket = new AcousticPosting[AcousticIndex.PostingLimit];
            ulong key = 0;
            var count = 0;
            void Flush()
            {
                if (count is <= 0 or > AcousticIndex.PostingLimit)
                    return;
                buckets.Write(key);
                buckets.Write(postingCount * AcousticIndex.PostingBytes);
                buckets.Write(count);
                for (var index = 0; index < count; index++)
                {
                    postings.Write(bucket[index].FileId);
                    postings.Write(bucket[index].Frame);
                }
                bucketCount++;
                postingCount += count;
            }

            Merge(_runs, item =>
            {
                if (item.Hash != key)
                {
                    Flush();
                    key = item.Hash;
                    count = 0;
                }
                if (count > AcousticIndex.PostingLimit)
                    return;
                var posting = new AcousticPosting(item.FileId, item.Frame);
                if (count != 0 && bucket[count - 1] == posting)
                    return;
                if (count < AcousticIndex.PostingLimit)
                    bucket[count] = posting;
                count++;
            }, token);
            Flush();
            buckets.Flush();
            postings.Flush();
            ((FileStream)buckets.BaseStream).Flush(flushToDisk: true);
            ((FileStream)postings.BaseStream).Flush(flushToDisk: true);
        }
        if (bucketCount == 0)
            throw new InvalidDataException("The generated index has no searchable fingerprints.");
        foreach (var run in _runs)
            File.Delete(run);

        // Readers either see the complete previous generation or the complete new one.
        File.WriteAllText(Path.Combine(Workspace, "version"), "1");
        token.ThrowIfCancellationRequested();
        var replacement = Path.Combine(_root, $"current.{_generation}.tmp");
        try
        {
            File.WriteAllText(replacement, _generation);
            File.Move(replacement, Path.Combine(_root, "current"), overwrite: true);
            _published = true;
        }
        finally { File.Delete(replacement); }
        return (bucketCount, postingCount);
    }

    private void Spill(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (_buffer.Count == 0)
            return;
        _buffer.Sort();
        var run = NextRun();
        using (var output = CreateRunWriter(run))
            foreach (var posting in _buffer)
                Write(output, posting);
        _runs.Add(run);
        _buffer.Clear();
    }

    private static void Merge(IEnumerable<string> paths, Action<Posting> emit, CancellationToken token)
    {
        var readers = new List<RunReader>(MergeFanIn);
        var queue = new PriorityQueue<RunReader, Posting>(MergeFanIn);
        try
        {
            foreach (var path in paths)
            {
                var reader = new RunReader(path);
                readers.Add(reader);
                if (reader.TryRead(out var first))
                    queue.Enqueue(reader, first);
            }
            var count = 0;
            while (queue.TryDequeue(out var reader, out var item))
            {
                if ((count++ & 8191) == 0)
                    token.ThrowIfCancellationRequested();
                emit(item);
                if (reader.TryRead(out var next))
                    queue.Enqueue(reader, next);
            }
        }
        finally
        {
            foreach (var reader in readers)
                reader.Dispose();
        }
    }

    private string NextRun() => Path.Combine(Workspace, $"run-{++_nextRun}.bin");
    private BinaryWriter CreateWriter(string table) => CreateRunWriter(Path.Combine(Workspace, table));
    private static BinaryWriter CreateRunWriter(string path) => new(new FileStream(path, FileMode.CreateNew,
        FileAccess.Write, FileShare.None, 64 * 1024, FileOptions.SequentialScan));
    private static void Write(BinaryWriter destination, Posting item)
    {
        destination.Write(item.Hash);
        destination.Write(item.FileId);
        destination.Write(item.Frame);
    }

    public void Dispose()
    {
        _files.Dispose();
        if (!_published)
            Directory.Delete(Workspace, recursive: true);
    }

    private sealed class RunReader(string path) : IDisposable
    {
        private readonly BinaryReader _reader = new(new FileStream(path, FileMode.Open, FileAccess.Read,
            FileShare.Read, 64 * 1024, FileOptions.SequentialScan));

        public bool TryRead(out Posting posting)
        {
            if (_reader.BaseStream.Position == _reader.BaseStream.Length)
            {
                posting = default;
                return false;
            }
            posting = new(_reader.ReadUInt64(), _reader.ReadInt32(), _reader.ReadInt32());
            return true;
        }

        public void Dispose() => _reader.Dispose();
    }

    private readonly record struct Posting(ulong Hash, int FileId, int Frame) : IComparable<Posting>
    {
        public int CompareTo(Posting other)
        {
            var key = Hash.CompareTo(other.Hash);
            if (key != 0) return key;
            var file = FileId.CompareTo(other.FileId);
            return file != 0 ? file : Frame.CompareTo(other.Frame);
        }
    }
}
