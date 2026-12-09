using System.Runtime.InteropServices;

namespace Mizon.Server.Logic.Operations.Musics.Recognition;

public sealed record AcousticFingerprintBatch(int Sequence, ulong[] Hashes, int[] Frames);

public sealed record AcousticRecognitionResult(string Status, AcousticTrackMatch[] Matches);

public sealed record AcousticTrackMatch(Guid MusicPublicId, string Title, string? PersianTitle,
    Guid? CoverMediaPublicId, string? Artist, int PositionMilliseconds);

public sealed class AcousticMatcher(AcousticIndex.Lease index)
{
    public const int AlgorithmVersion = 1;
    public const int MaxFrame = 750;
    private const int MaxBatch = 384;
    private const int MaxPoints = 4800;
    private const int MaxCandidates = 48_000;
    private readonly Dictionary<(int File, int Offset), Vote> _votes = new(512);
    private readonly HashSet<int> _excluded = [];
    private int _sequence, _count, _lastFrame = -1;

    public bool TryAdd(AcousticFingerprintBatch? batch, CancellationToken token)
    {
        if (batch is not { Hashes.Length: > 0 and <= MaxBatch, Frames: not null } ||
            batch.Sequence != _sequence || batch.Frames.Length != batch.Hashes.Length ||
            _count + batch.Hashes.Length > MaxPoints)
            return false;

        var last = _lastFrame;
        for (var point = 0; point < batch.Hashes.Length; point++)
        {
            var frame = batch.Frames[point];
            if (frame < 0 || frame < last || frame > MaxFrame || batch.Hashes[point] is 0 or >= (1UL << 34))
                return false;
            last = frame;
        }
        _sequence++;
        _count += batch.Hashes.Length;
        for (var point = 0; point < batch.Hashes.Length; point++)
        {
            if ((point & 31) == 0)
                token.ThrowIfCancellationRequested();
            var frame = batch.Frames[point];
            var postings = index.Find(batch.Hashes[point]);
            var weight = postings.Length <= 4 ? 3 : postings.Length <= 24 ? 2 : 1;
            foreach (var posting in postings)
            {
                if (_excluded.Contains(posting.FileId))
                    continue;
                var offset = posting.Frame - frame;
                // Neighboring buckets absorb the one-frame difference from an arbitrary capture phase.
                AddVote(posting.FileId, offset, frame, weight);
                AddVote(posting.FileId, offset - 1, frame, weight);
            }
        }
        _lastFrame = last;
        return true;
    }

    public void Exclude(int fileId) => _excluded.Add(fileId);

    // The full time-alignment threshold still governs everything the listener sees.
    public int? GetCatalogLookupHint()
    {
        var bestFile = 0;
        var bestScore = 15;
        foreach (var (key, vote) in _votes)
        {
            if (vote.Support < 6 || vote.Last - vote.First < 12 || vote.Score <= bestScore)
                continue;
            bestFile = key.File;
            bestScore = vote.Score;
        }
        return bestFile == 0 ? null : bestFile;
    }

    public AcousticMatch[] GetConfidentMatches()
    {
        var matches = new Dictionary<int, AcousticMatch>();
        foreach (var (key, vote) in _votes)
        {
            if (_excluded.Contains(key.File) || !IsEligible(vote))
                continue;
            var position = Math.Max(0, key.Offset * 20);
            if (!matches.TryGetValue(key.File, out var previous) || vote.Score > previous.Score ||
                vote.Score == previous.Score && position < previous.PositionMilliseconds)
                matches[key.File] = new(key.File, position, vote.Score);
        }
        return matches.Values.OrderByDescending(match => match.Score).ThenBy(match => match.FileId).Take(24).ToArray();
    }

    private static bool IsEligible(Vote vote) => vote is { Support: >= 11, Score: >= 27 } &&
        vote.Last - vote.First >= 49;

    private void AddVote(int file, int offset, int frame, int weight)
    {
        if (_votes.Count >= MaxCandidates && !_votes.ContainsKey((file, offset)))
            return;
        ref var vote = ref CollectionsMarshal.GetValueRefOrAddDefault(_votes, (file, offset), out var exists);
        if (exists && vote.Last == frame)
            return;
        if (!exists) vote.First = frame;
        vote.Last = frame;
        vote.Support++;
        vote.Score += weight;
    }

    private struct Vote
    {
        public int First, Last, Support, Score;
    }
}

public readonly record struct AcousticMatch(int FileId, int PositionMilliseconds, int Score);
