using System.Buffers.Binary;
using System.Data;
using Mizon.Database.Entities;

namespace Mizon.Server.Logic.Operations.Musics.Recognition;

public sealed class MelodyIndexWriter(MizonDatabaseContext database)
{
    public async Task<int> WriteAsync(int fileId, int sourceMediaId, byte[] sourceHash, int[] pitches,
        CancellationToken token)
    {
        const int window = 375;
        const int stride = 100;
        var index = new MusicFileMelodyIndex
        {
            MusicFileId = fileId,
            SourceMediaId = sourceMediaId,
            SourceSha256 = sourceHash,
            AlgorithmVersion = MelodyMatcher.Version,
            CreateDateTime = DateTimeOffset.UtcNow,
        };
        for (int start = 0; start + 75 < pitches.Length; start += stride)
        {
            var frames = pitches[start..Math.Min(start + window, pitches.Length)];
            var hashes = MelodyMatcher.Hashes(frames).ToArray();
            if (hashes.Length < 4)
                continue;

            var encoded = new byte[frames.Length * sizeof(ushort)];
            for (int i = 0; i < frames.Length; i++)
                BinaryPrimitives.WriteUInt16LittleEndian(encoded.AsSpan(i * sizeof(ushort)), checked((ushort)frames[i]));
            index.MusicFileMelodySegments.Add(new()
            {
                StartTimeInMilliseconds = start * MelodyMatcher.FrameMilliseconds,
                EndTimeInMilliseconds = (start + frames.Length) * MelodyMatcher.FrameMilliseconds,
                PitchFrames = encoded,
                MusicFileMelodyHashes = hashes.Select(anchor => new MusicFileMelodyHash
                {
                    Hash = anchor.Hash,
                    OffsetInMilliseconds = anchor.Frame * MelodyMatcher.FrameMilliseconds,
                }).ToList(),
            });
        }
        if (index.MusicFileMelodySegments.Count == 0)
            return 0;

        await using var transaction = await database.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
        await database.MusicFileMelodyIndexes.Where(row => row.MusicFileId == fileId)
            .Where(row => row.AlgorithmVersion == MelodyMatcher.Version).ExecuteDeleteAsync(token);
        database.MusicFileMelodyIndexes.Add(index);
        await database.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        database.ChangeTracker.Clear();
        return index.MusicFileMelodySegments.Count;
    }
}
