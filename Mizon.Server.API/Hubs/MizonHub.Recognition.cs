using System.Runtime.CompilerServices;
using System.Threading.Channels;
using Microsoft.AspNetCore.SignalR;
using Mizon.Server.Logic.Operations.Musics.Recognition;

namespace Mizon.Server.API.Hubs;

public partial class MizonHub
{
    private const string RecognitionKey = "Mizon.AcousticRecognition";
    private static readonly SemaphoreSlim RecognitionSlots = new(48, 48);

    public async IAsyncEnumerable<AcousticRecognitionResult> RecognizeMusic(int version,
        ChannelReader<AcousticFingerprintBatch> input,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        if (version != AcousticMatcher.AlgorithmVersion)
        {
            yield return new("unsupported_version", []);
            yield break;
        }

        var items = Context.Items;
        lock (items)
        {
            if (!items.ContainsKey(RecognitionKey) && RecognitionSlots.Wait(0))
                items[RecognitionKey] = true;
            else
                version = 0;
        }
        if (version == 0)
        {
            yield return new("busy", []);
            yield break;
        }

        try
        {
            await using var scope = Context.GetHttpContext()!.RequestServices.CreateAsyncScope();
            var operation = scope.ServiceProvider.GetRequiredService<AcousticRecognitionOperation>();
            using var index = operation.OpenIndex();
            if (index is null)
            {
                yield return new("index_unavailable", []);
                yield break;
            }

            using var ended = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, Context.ConnectionAborted);
            ended.CancelAfter(TimeSpan.FromSeconds(15));
            var token = ended.Token;
            var matcher = new AcousticMatcher(index);
            var lastProgress = -25;
            AcousticTrackMatch[] matches = [];
            var catalog = new Dictionary<int, AcousticRecognitionOperation.CatalogTrack>();
            yield return new("listening", []);
            while (await ReadFingerprintBatchAsync(input, token) is { } batch)
            {
                if (!matcher.TryAdd(batch, token))
                {
                    yield return new("invalid_fingerprint", []);
                    yield break;
                }

                var frame = batch.Frames[^1];
                if (frame - lastProgress < 20)
                    continue;
                lastProgress = frame;
                matches = await ResolveMatchesAsync(operation, index, matcher, catalog, token);
                yield return new("searching", matches);
            }

            if (!cancellationToken.IsCancellationRequested && !Context.ConnectionAborted.IsCancellationRequested)
            {
                if (!token.IsCancellationRequested)
                    matches = await ResolveMatchesAsync(operation, index, matcher, catalog, token);
                yield return new(matches.Length == 0 ? "no_match" : "completed", matches);
            }
        }
        finally
        {
            lock (items)
                items.Remove(RecognitionKey);
            RecognitionSlots.Release();
        }
    }

    private static async ValueTask<AcousticTrackMatch[]> ResolveMatchesAsync(AcousticRecognitionOperation operation,
        AcousticIndex.Lease index, AcousticMatcher matcher,
        Dictionary<int, AcousticRecognitionOperation.CatalogTrack> catalog, CancellationToken token)
    {
        var candidates = matcher.GetConfidentMatches();
        var missing = candidates.Where(candidate => !catalog.ContainsKey(candidate.FileId))
            .Select(candidate => candidate.FileId).ToArray();
        if (missing.Length != 0)
        {
            var resolved = await operation.ResolveAsync(index, missing, token);
            foreach (var fileId in missing)
            {
                if (resolved.TryGetValue(fileId, out var track))
                    catalog.Add(fileId, track);
                else
                    matcher.Exclude(fileId);
            }
        }

        var tracks = new List<AcousticTrackMatch>(8);
        var seen = new HashSet<Guid>();
        foreach (var candidate in candidates)
        {
            if (catalog.TryGetValue(candidate.FileId, out var track) && seen.Add(track.PublicId))
            {
                tracks.Add(track.ToMatch(candidate.PositionMilliseconds));
                if (tracks.Count == 8)
                    break;
            }
        }
        return tracks.ToArray();
    }

    private static async ValueTask<AcousticFingerprintBatch?> ReadFingerprintBatchAsync(
        ChannelReader<AcousticFingerprintBatch> input, CancellationToken token)
    {
        try
        {
            while (await input.WaitToReadAsync(token))
                if (input.TryRead(out var batch))
                    return batch;
            return null;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { return null; }
    }
}
