namespace Mizon.Server.Logic.Operations.Musics.Recognition;

public sealed class MelodyRecognitionOperation(MizonDatabaseContext database)
{
    public async Task<AcousticTrackMatch[]> FindAsync(int[] pitches, CancellationToken token)
    {
        var anchors = MelodyMatcher.Hashes(pitches).GroupBy(x => x.Hash)
            .ToDictionary(group => group.Key, group => group.Select(x => x.Frame).Take(12).ToArray());
        if (anchors.Count < 4)
            return [];

        var votes = new Dictionary<(long Segment, int Offset), int>();
        foreach (int[] hashes in anchors.Keys.Chunk(24))
        {
            var postings = await database.MusicFileMelodyHashes.AsNoTracking()
                .Where(row => hashes.Contains(row.Hash))
                .Where(row => row.MusicFileMelodySegment!.MusicFileMelodyIndex!.AlgorithmVersion == MelodyMatcher.Version)
                .OrderBy(row => row.Hash).ThenBy(row => row.MusicFileMelodySegmentId).ThenBy(row => row.OffsetInMilliseconds)
                .Take(12_000)
                .Select(row => new { row.Hash, row.MusicFileMelodySegmentId, row.OffsetInMilliseconds })
                .ToListAsync(token);
            foreach (var group in postings.GroupBy(row => row.Hash))
            {
                if (group.Count() > 256)
                    continue;
                foreach (var row in group)
                foreach (int frame in anchors[row.Hash])
                {
                    int offset = row.OffsetInMilliseconds / MelodyMatcher.FrameMilliseconds - frame;
                    if (offset >= -6)
                    {
                        var key = (row.MusicFileMelodySegmentId, (int)Math.Round(offset / 6d));
                        votes[key] = votes.GetValueOrDefault(key) + 1;
                    }
                }
            }
        }

        var candidates = votes.Where(x => x.Value >= 3).OrderByDescending(x => x.Value)
            .ThenBy(x => x.Key.Segment).Take(28).Select(x => x.Key).ToArray();
        if (candidates.Length == 0)
            return [];
        var ids = candidates.Select(x => x.Segment).Distinct().ToArray();
        var segments = await database.MusicFileMelodySegments.AsNoTracking()
            .Where(s => ids.Contains(s.Id))
            .Where(s => s.MusicFileMelodyIndex!.MusicFile!.Music!.IsActive)
            .Select(s => new
            {
                s.Id, s.PitchFrames, s.StartTimeInMilliseconds,
                Music = s.MusicFileMelodyIndex!.MusicFile!.Music!,
                s.MusicFileMelodyIndex.SourceSha256,
                SourceHash = s.MusicFileMelodyIndex.SourceMedia!.FileHash,
            })
            .Select(s => new
            {
                s.Id, s.PitchFrames, s.StartTimeInMilliseconds, s.SourceSha256, s.SourceHash,
                s.Music.PublicId, s.Music.Title, s.Music.PersianTitle,
                Cover = s.Music.MusicCover == null ? (Guid?)null : s.Music.MusicCover.Media!.PublicId,
                Artist = s.Music.MusicContributors.Where(c => c.MusicContributorTypeId == MusicTabMusicResponseFactory.LeadVocal)
                    .OrderBy(c => c.Id).Select(c => c.Person!.FirstName + " " + c.Person.LastName).FirstOrDefault(),
            }).ToDictionaryAsync(s => s.Id, token);

        var matches = new List<(float Cost, AcousticTrackMatch Match)>();
        foreach (var candidate in candidates)
        {
            if (!segments.TryGetValue(candidate.Segment, out var segment) ||
                !string.Equals(Convert.ToHexString(segment.SourceSha256), segment.SourceHash, StringComparison.OrdinalIgnoreCase))
                continue;
            var (cost, frame) = MelodyMatcher.Match(pitches, segment.PitchFrames, candidate.Offset * 6, token);
            if (cost <= 0.9f)
                matches.Add((cost, new(segment.PublicId, segment.Title, segment.PersianTitle,
                    segment.Cover, segment.Artist, segment.StartTimeInMilliseconds + frame * MelodyMatcher.FrameMilliseconds)));
        }
        return matches.OrderBy(x => x.Cost).Select(x => x.Match).DistinctBy(x => x.MusicPublicId).Take(8).ToArray();
    }
}
