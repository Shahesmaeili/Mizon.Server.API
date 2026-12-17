using System.Buffers.Binary;

namespace Mizon.Server.Logic.Operations.Musics.Recognition;

public static class MelodyMatcher
{
    public const int Version = 1;
    public const int FrameMilliseconds = 40;
    public const int MaxQueryFrames = 250;

    public static IEnumerable<(int Hash, int Frame)> Hashes(int[] pitches)
    {
        for (int i = 0; i + 12 < pitches.Length; i += 2)
        {
            int root = pitches[i];
            int second = pitches[i + 4];
            int third = pitches[i + 8];
            int fourth = pitches[i + 12];
            if (root == 0 || second == 0 || third == 0 || fourth == 0)
                continue;
            int a = Quantize(second - root);
            int b = Quantize(third - root);
            int c = Quantize(fourth - root);
            if (a == 32 && b == 32 && c == 32)
                continue;
            yield return ((a << 12) | (b << 6) | c, i);
        }

        static int Quantize(int cents) => Math.Clamp((int)Math.Round(cents / 150d), -32, 31) + 32;
    }

    public static (float Cost, int Frame) Match(ReadOnlySpan<int> query, ReadOnlySpan<byte> encoded, int expectedStart,
        CancellationToken token)
    {
        int length = encoded.Length / sizeof(ushort);
        int start = Math.Max(0, expectedStart - 12);
        int stop = Math.Min(length, expectedStart + 13);
        float best = float.PositiveInfinity;
        int bestFrame = 0;
        Span<float> previous = stackalloc float[2 * MaxQueryFrames + 1];
        Span<float> current = stackalloc float[2 * MaxQueryFrames + 1];
        for (int offset = start; offset < stop; offset += 2)
        {
            token.ThrowIfCancellationRequested();
            int keyDifference = 0;
            bool foundKey = false;
            for (int i = 0; i < Math.Min(18, Math.Min(query.Length, length - offset)); i++)
            {
                int reference = Read(encoded, offset + i);
                if (query[i] != 0 && reference != 0)
                {
                    keyDifference = query[i] - reference;
                    foundKey = true;
                    break;
                }
            }
            if (!foundKey)
                continue;

            int width = Math.Min(length - offset, query.Length * 5 / 4 + 8);
            int minimum = query.Length * 4 / 5;
            if (width < minimum)
                continue;
            previous[..(width + 1)].Fill(float.PositiveInfinity);
            previous[0] = 0;
            foreach (int pitch in query)
            {
                current[0] = float.PositiveInfinity;
                for (int j = 1; j <= width; j++)
                {
                    int reference = Read(encoded, offset + j - 1);
                    float cost = pitch == 0 || reference == 0
                        ? (pitch == reference ? 0 : 1.8f)
                        : Math.Min(4, Math.Abs(pitch - reference - keyDifference) / 100f);
                    current[j] = cost + Math.Min(previous[j - 1], Math.Min(previous[j], current[j - 1]) + 0.35f);
                }
                var swap = previous;
                previous = current;
                current = swap;
            }
            for (int j = minimum; j <= width; j++)
            {
                float cost = previous[j] / query.Length;
                if (cost < best)
                    (best, bestFrame) = (cost, offset);
            }
        }
        return (best, bestFrame);
    }

    private static int Read(ReadOnlySpan<byte> frames, int index) =>
        BinaryPrimitives.ReadUInt16LittleEndian(frames[(index * sizeof(ushort))..]);
}
