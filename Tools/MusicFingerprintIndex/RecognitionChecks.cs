using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using Mizon.API.AudioFingerprinting;
using Mizon.Server.Logic.Operations.Musics.Recognition;

internal static class RecognitionChecks
{
    public static async Task RunAsync(string reference, string instrumental, string output)
    {
        var root = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(root);
        try
        {
            using var writer = new IndexWriter(root);
            var expected = new List<AudioFingerprintPoint>();
            var source = new List<float>();
            var extractor = new AudioFingerprintExtractor(expected.Add);
            await NativeAudioDecoder.DecodeAsync(Path.GetFullPath(reference), root, samples =>
            {
                extractor.Append(samples);
                source.AddRange(samples);
            }, default);
            var variant = new List<AudioFingerprintPoint>();
            await NativeAudioDecoder.DecodeAsync(Path.GetFullPath(instrumental), root,
                new AudioFingerprintExtractor(variant.Add).Append, default);
            var unknown = GenerateUnrelated();
            writer.Add(1, new byte[32], expected, default);
            writer.Add(2, new byte[32], variant, default);
            writer.Add(3, new byte[32], unknown, default);
            writer.Publish(default);
            using var index = new AcousticIndex(root);
            using var lease = index.Open() ?? throw new Exception("Fresh index unavailable.");
            var observed = new List<double>();
            var cpu = TimeSpan.Zero;
            var foundVariant = false;
            foreach (var seconds in new[] { 4.137, 12.211, 24.053, 36.117, 56.283, 67.203, 87.135, 101.371, 119.123, 130.151 })
            {
                var matcher = new AcousticMatcher(lease);
                var clip = CollectionsMarshal.AsSpan(source).Slice((int)(seconds * 12_000), 120_000).ToArray();
                var noise = new Random(42);
                for (var frame = 0; frame < clip.Length; frame++)
                    clip[frame] = clip[frame] * 0.60f + (noise.NextSingle() - 0.5f) * 0.024f;

                var timer = Stopwatch.StartNew();
                var batches = CreateBatches(clip);
                double? first = null;
                foreach (var batch in batches)
                {
                    Require(matcher.TryAdd(batch, default), "valid stream accepted");
                    var matches = matcher.GetConfidentMatches();
                    if (matches.Any(x => x.FileId == 1 && Math.Abs(x.PositionMilliseconds - seconds * 1000) <= 80))
                        first ??= (batch.Frames[^1] * 20 + 820) / 1000d;
                    foundVariant |= matches is [{ FileId: 1 }, ..] && matches.Any(x => x.FileId == 2);
                    Require(matches.All(x => x.FileId != 3), "unrelated signal excluded");
                }
                cpu += timer.Elapsed;
                if (first is not null)
                    observed.Add(first.Value);
                if (seconds == 36.117)
                    File.WriteAllText(output, JsonSerializer.Serialize(batches, RecognitionCheckJson.Default.AcousticFingerprintBatchArray));
            }
            Require(foundVariant, "independent original and instrumental results");
            Require(observed.Count == 10, "all clips matched the real reference with a correct offset");
            observed.Sort();
            Require(!new AcousticMatcher(lease).TryAdd(new(0, [0], [1]), default), "invalid hash rejected");
            Require(!new AcousticMatcher(lease).TryAdd(new(0, [1, 2], [4, 3]), default), "unordered frames rejected");
            Require(!new AcousticMatcher(lease).TryAdd(new(1, [1], [1]), default), "invalid sequence rejected");
            Console.WriteLine($"Matched {observed.Count}/10 noisy ten-second crops. First recognized after {observed[0]:F2} to {observed[^1]:F2} seconds of input audio, median {(observed[4] + observed[5]) / 2:F2}s.");
            Console.WriteLine($"Local extraction and matching averaged {cpu.TotalMilliseconds / 10:F2}ms per ten-second crop. Variant, offset and stream validation passed.");
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    private static AcousticFingerprintBatch[] CreateBatches(float[] source)
    {
        var points = new List<AudioFingerprintPoint>();
        var extractor = new AudioFingerprintExtractor(points.Add);
        var batches = new List<AcousticFingerprintBatch>();
        for (var start = 0; start < source.Length; start += 4_000)
        {
            extractor.Append(source.AsSpan(start, Math.Min(4_000, source.Length - start)));
            if (points.Count == 0)
                continue;
            batches.Add(new(batches.Count, points.Select(p => p.Hash).ToArray(), points.Select(p => p.Frame).ToArray()));
            points.Clear();
        }
        return batches.ToArray();
    }

    private static List<AudioFingerprintPoint> GenerateUnrelated()
    {
        var points = new List<AudioFingerprintPoint>();
        var extractor = new AudioFingerprintExtractor(points.Add);
        var pcm = new float[12_000];
        var random = new Random(741);
        for (var second = 0; second < 20; second++)
        {
            for (var index = 0; index < pcm.Length; index++)
            {
                var time = index / 12000f;
                pcm[index] = 0.2f * MathF.Sin(MathF.Tau * time * (239 + second * 17)) *
                    MathF.Sin(MathF.PI * time) + 0.35f * (random.NextSingle() - 0.5f);
            }
            extractor.Append(pcm);
        }
        return points;
    }

    private static void Require(bool condition, string name)
    {
        if (!condition)
            throw new InvalidOperationException(name);
    }
}

[JsonSerializable(typeof(AcousticFingerprintBatch[]))]
internal sealed partial class RecognitionCheckJson : JsonSerializerContext;
