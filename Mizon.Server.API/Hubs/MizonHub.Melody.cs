using System.Runtime.CompilerServices;
using System.Threading.Channels;
using Microsoft.AspNetCore.SignalR;
using Mizon.Server.Logic.Operations.Musics.Recognition;

namespace Mizon.Server.API.Hubs;

public sealed record MelodyPitchBatch(int Sequence, int[] Pitches);

public partial class MizonHub
{
    private static readonly SemaphoreSlim MelodySlots = new(8, 8);

    public async IAsyncEnumerable<AcousticRecognitionResult> RecognizeMelody(int version,
        ChannelReader<MelodyPitchBatch> input, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        if (version != MelodyMatcher.Version)
        {
            yield return new("unsupported_version", []);
            yield break;
        }

        bool acquired;
        var items = Context.Items;
        lock (items)
        {
            acquired = !items.ContainsKey(RecognitionKey) && MelodySlots.Wait(0);
            if (acquired)
                items[RecognitionKey] = true;
        }

        if (!acquired)
        {
            yield return new("busy", []);
            yield break;
        }

        try
        {
            await using var scope = Context.GetHttpContext()!.RequestServices.CreateAsyncScope();
            var operation = scope.ServiceProvider.GetRequiredService<MelodyRecognitionOperation>();
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, Context.ConnectionAborted);
            timeout.CancelAfter(TimeSpan.FromSeconds(15));
            var token = timeout.Token;
            var pitches = new List<int>(MelodyMatcher.MaxQueryFrames);
            int sequence = 0;
            int lastSearch = 0;
            yield return new("listening", []);

            await foreach (var batch in input.ReadAllAsync(token))
            {
                if (batch is null || batch.Sequence != sequence++ || batch.Pitches is not { Length: > 0 and <= 40 } frames ||
                    frames.Length > MelodyMatcher.MaxQueryFrames - pitches.Count ||
                    Array.Exists(frames, static pitch => pitch != 0 && pitch is < 2800 or > 9600))
                {
                    yield return new("invalid_fingerprint", []);
                    yield break;
                }

                pitches.AddRange(frames);
                if (pitches.Count >= 90 && pitches.Count - lastSearch >= 65)
                {
                    lastSearch = pitches.Count;
                    yield return new("searching", await FindAsync());
                }
            }

            var matches = await FindAsync();
            yield return new(matches.Length == 0 ? "no_match" : "completed", matches);

            Task<AcousticTrackMatch[]> FindAsync()
            {
                var query = pitches.SkipWhile(static pitch => pitch == 0).ToArray();
                int last = Array.FindLastIndex(query, static pitch => pitch != 0);
                return last < 49
                    ? Task.FromResult(Array.Empty<AcousticTrackMatch>())
                    : operation.FindAsync(query[..(last + 1)], token);
            }
        }
        finally
        {
            lock (items)
                items.Remove(RecognitionKey);
            MelodySlots.Release();
        }
    }
}
