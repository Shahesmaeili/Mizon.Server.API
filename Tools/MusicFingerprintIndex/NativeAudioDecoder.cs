using System.Buffers;
using System.Buffers.Binary;
using System.Runtime.InteropServices;
using Mizon.API.AudioFingerprinting;
using Windows.Media.MediaProperties;
using Windows.Media.Transcoding;
using Windows.Storage;

internal static class NativeAudioDecoder
{
    internal delegate void PcmConsumer(ReadOnlySpan<float> samples);

    internal static async Task DecodeAsync(string path, string scratch, PcmConsumer consume,
        CancellationToken token)
    {
        var wave = Path.Combine(scratch, Guid.NewGuid().ToString("N") + ".wav");
        try
        {
            using (File.Create(wave)) { }
            var input = await StorageFile.GetFileFromPathAsync(path).AsTask(token);
            var output = await StorageFile.GetFileFromPathAsync(wave).AsTask(token);
            var profile = MediaEncodingProfile.CreateWav(AudioEncodingQuality.Medium);
            var prepared = await new MediaTranscoder().PrepareFileTranscodeAsync(input, output, profile).AsTask(token);
            if (!prepared.CanTranscode)
                throw new NotSupportedException($"Windows audio decoder unavailable ({prepared.FailureReason}).");
            await prepared.TranscodeAsync().AsTask(token);
            using var stream = File.OpenRead(wave);
            ReadWave(stream, consume, token);
        }
        finally
        {
            File.Delete(wave);
        }
    }

    private static void ReadWave(Stream stream, PcmConsumer consume, CancellationToken token)
    {
        Span<byte> header = stackalloc byte[12];
        stream.ReadExactly(header);
        if (!header[..4].SequenceEqual("RIFF"u8) || !header[8..].SequenceEqual("WAVE"u8))
            throw new InvalidDataException("Expected a PCM WAVE file.");
        uint rate = 0;
        var channels = 0;
        Span<byte> format = stackalloc byte[16];
        while (stream.Position + 8 <= stream.Length)
        {
            stream.ReadExactly(header[..8]);
            var length = BinaryPrimitives.ReadUInt32LittleEndian(header[4..]);
            var end = stream.Position + length;
            if (end > stream.Length)
                throw new InvalidDataException("Truncated audio chunk.");
            if (header[..4].SequenceEqual("fmt "u8) && length >= 16)
            {
                stream.ReadExactly(format);
                var encoding = BinaryPrimitives.ReadUInt16LittleEndian(format);
                channels = BinaryPrimitives.ReadUInt16LittleEndian(format[2..]);
                rate = BinaryPrimitives.ReadUInt32LittleEndian(format[4..]);
                var bits = BinaryPrimitives.ReadUInt16LittleEndian(format[14..]);
                if (encoding is not (1 or 65534) || channels is < 1 or > 2 || bits != 16 || rate is < 12_000 or > 192_000)
                    throw new NotSupportedException("Expected mono or stereo, 16 bit PCM.");
            }
            else if (header[..4].SequenceEqual("data"u8) && rate != 0 && length % (channels * 2) == 0)
            {
                if (length / (channels * 2) / rate > 4 * 60 * 60)
                    throw new NotSupportedException("Recording exceeds the supported catalog duration.");
                ReadSamples(stream, length, rate, channels, consume, token);
                return;
            }
            stream.Position = end + (length & 1);
        }
        throw new InvalidDataException("Missing PCM audio data.");
    }

    private static void ReadSamples(Stream stream, uint remaining, uint rate, int channels, PcmConsumer consume,
        CancellationToken token)
    {
        // Integrate each 12 kHz output interval over all contributing PCM samples.
        var bytes = ArrayPool<byte>.Shared.Rent(32768);
        Span<float> output = stackalloc float[2048];
        var used = 0;
        uint phase = 0;
        float sum = 0;
        try
        {
            while (remaining > 0)
            {
                token.ThrowIfCancellationRequested();
                var read = (int)Math.Min(remaining, 32768);
                stream.ReadExactly(bytes.AsSpan(0, read));
                remaining -= (uint)read;
                var samples = MemoryMarshal.Cast<byte, short>(bytes.AsSpan(0, read));
                for (var index = 0; index < samples.Length; index += channels)
                {
                    var value = channels == 1 ? samples[index] : (samples[index] + samples[index + 1]) * 0.5f;
                    var next = phase + AudioFingerprintExtractor.SampleRate;
                    if (next < rate)
                    {
                        sum += value * (float)AudioFingerprintExtractor.SampleRate;
                        phase = next;
                        continue;
                    }
                    sum += value * (float)(rate - phase);
                    output[used++] = sum / (rate * 32768f);
                    phase = next - rate;
                    sum = value * (float)phase;
                    if (used == output.Length)
                    {
                        consume(output);
                        used = 0;
                    }
                }
            }
            consume(output[..used]);
        }
        finally { ArrayPool<byte>.Shared.Return(bytes); }
    }
}
