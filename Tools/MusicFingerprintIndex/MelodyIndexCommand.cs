using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Mizon.API.AudioFingerprinting;
using Mizon.Database;
using Mizon.Server.Logic.Operations.Musics.Recognition;

internal static class MelodyIndexCommand
{
    internal static async Task<int> RunAsync(string[] args, Func<string?, string[], string?> localPath,
        CancellationToken token)
    {
        if (args.Length < 3 || !Guid.TryParse(args[1], out var musicId))
        {
            Console.Error.WriteLine("Usage: --melody <music-public-id> <approved-media-root> [--apply] [--verify]");
            return 2;
        }
        bool apply = args.Contains("--apply", StringComparer.Ordinal);
        bool verify = args.Contains("--verify", StringComparer.Ordinal);
        var fixtureOutput = args.FirstOrDefault(arg => arg.StartsWith("--fixture=", StringComparison.Ordinal))?[10..];
        var roots = args.Skip(2).Where(arg => !arg.StartsWith("--", StringComparison.Ordinal))
            .Select(Path.GetFullPath).ToArray();
        string? connection = Environment.GetEnvironmentVariable("MIZON_FINGERPRINT_CONNECTION");
        if (connection is null || roots.Length == 0 || !roots.All(Directory.Exists))
            return 2;

        var options = new DbContextOptionsBuilder<MizonDatabaseContext>().UseSqlServer(connection).Options;
        await using var database = new MizonDatabaseContext(options);
        var file = await database.MusicFiles.AsNoTracking().Where(f => f.Music!.PublicId == musicId)
            .Where(f => f.Music!.IsActive).OrderBy(f => f.Id)
            .Select(f => new
            {
                f.Id, f.MediaId, f.Media!.StoragePath, f.Media.FileHash,
                Vocals = f.MusicFileStems.Where(stem => stem.MusicFileStemType!.Title == "Vocals")
                    .OrderBy(stem => stem.Id)
                    .Select(stem => new { stem.MediaId, stem.Media!.StoragePath, stem.Media.FileHash })
                    .FirstOrDefault(),
            }).FirstOrDefaultAsync(token);
        if (file is null)
            return 3;
        var source = file.Vocals ?? new { file.MediaId, file.StoragePath, file.FileHash };
        if (localPath(source.StoragePath, roots) is not { } path || source.FileHash is not { Length: 64 })
        {
            Console.Error.WriteLine("The reference audio is outside the approved roots or has no checksum.");
            return 3;
        }

        await using var input = File.OpenRead(path);
        var hash = await SHA256.HashDataAsync(input, token);
        if (!Convert.ToHexString(hash).Equals(source.FileHash, StringComparison.OrdinalIgnoreCase))
            return 3;

        var pitches = new List<int>();
        var extractor = new MelodyPitchExtractor();
        await NativeAudioDecoder.DecodeAsync(path, Path.GetTempPath(), pcm => extractor.Add(pcm, pitches), token);
        Console.WriteLine($"Pitch frames: {pitches.Count}, voiced: {pitches.Count(pitch => pitch != 0)}, vocal stem: {file.Vocals is not null}.");
        if (apply)
        {
            var count = await new MelodyIndexWriter(database).WriteAsync(file.Id, source.MediaId, hash, pitches.ToArray(), token);
            Console.WriteLine($"Saved {count} melody segments.");
            if (count == 0)
                return 3;
        }

        if (!verify)
            return 0;

        var query = new List<int>();
        var pcmFrame = new float[MelodyPitchExtractor.SampleRate * MelodyPitchExtractor.FrameMilliseconds / 1000];
        var verificationExtractor = new MelodyPitchExtractor();
        int start = Enumerable.Range(0, Math.Max(0, pitches.Count - 175) / 25)
            .Select(i => i * 25)
            .OrderByDescending(i => MelodyMatcher.Hashes(pitches.GetRange(i, 175).ToArray()).Select(h => h.Hash).Distinct().Count())
            .FirstOrDefault();
        double phase = 0;
        foreach (int pitch in pitches.Skip(start).Take(175))
        {
            double increment = pitch == 0 ? 0 : 2 * Math.PI * 440 * Math.Pow(2, (pitch + 300 - 6900) / 1200d)
                / MelodyPitchExtractor.SampleRate;
            for (int i = 0; i < pcmFrame.Length; i++)
            {
                pcmFrame[i] = increment == 0 ? 0 : 0.1f * (float)Math.Sin(phase);
                phase += increment;
            }
            verificationExtractor.Add(pcmFrame, query);
        }
        var sample = query.SkipWhile(pitch => pitch == 0).ToArray();
        if (fixtureOutput is not null)
            await File.WriteAllLinesAsync(fixtureOutput, [
                (start * MelodyMatcher.FrameMilliseconds).ToString(System.Globalization.CultureInfo.InvariantCulture),
                string.Join(',', sample)], token);
        var result = await new MelodyRecognitionOperation(database).FindAsync(sample, token);
        var rank = Array.FindIndex(result, match => match.MusicPublicId == musicId);
        Console.WriteLine($"Pitch-shifted synthesized query at {start * MelodyMatcher.FrameMilliseconds} ms. Rank: {rank + 1}.");
        foreach (var match in result)
            Console.WriteLine($"{match.Title}: {match.PositionMilliseconds} ms");
        return rank >= 0 ? 0 : 4;
    }
}
