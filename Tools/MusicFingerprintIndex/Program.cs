using System.Diagnostics;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Mizon.API.AudioFingerprinting;
using Mizon.Database;
using Mizon.Server.Logic.Operations.Musics.Recognition;

if (args is ["--melody", ..])
{
    using var cancellation = new CancellationTokenSource();
    Console.CancelKeyPress += (_, e) => { e.Cancel = true; cancellation.Cancel(); };
    return await MelodyIndexCommand.RunAsync(args, LocalMusicPath, cancellation.Token);
}
if (args is ["--verify", var reference, var second, var output])
{
    await RecognitionChecks.RunAsync(reference, second, output);
    return 0;
}
if (args.Length < 2)
{
    Console.Error.WriteLine("Usage: MusicFingerprintIndex <index-directory> <media-root> [additional-media-roots]");
    return 2;
}

var roots = args.Skip(1).Select(Path.GetFullPath).ToArray();
if (!roots.All(Directory.Exists))
{
    Console.Error.WriteLine("All media roots must be existing directories.");
    return 2;
}
var connection = Environment.GetEnvironmentVariable("MIZON_FINGERPRINT_CONNECTION");
if (string.IsNullOrWhiteSpace(connection))
{
    Console.Error.WriteLine("Set MIZON_FINGERPRINT_CONNECTION to the catalog connection string.");
    return 2;
}

using var stopping = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; stopping.Cancel(); };
var token = stopping.Token;
var watch = Stopwatch.StartNew();
var options = new DbContextOptionsBuilder<MizonDatabaseContext>().UseSqlServer(connection).Options;
await using var database = new MizonDatabaseContext(options);
using var writer = new IndexWriter(Path.GetFullPath(args[0]));
var indexed = 0;
var skipped = 0;
var cursor = 0;
while (true)
{
    var rows = await database.MusicFiles.AsNoTracking().Where(file => file.Id > cursor && file.Music!.IsActive)
        .OrderBy(file => file.Id).Take(128)
        .Select(file => new { file.Id, file.Media!.StoragePath, file.Media.FileHash }).ToListAsync(token);
    if (rows.Count == 0)
        break;
    foreach (var row in rows)
    {
        token.ThrowIfCancellationRequested();
        cursor = row.Id;
        if (LocalMusicPath(row.StoragePath, roots) is not { } path || row.FileHash is not { Length: 64 })
        {
            skipped++;
            continue;
        }

        var landmarks = new List<AudioFingerprintPoint>(48_000);
        byte[] sha;
        try
        {
            // Keep the source open without write/delete sharing through hashing and decode.
            await using var master = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 65536,
                FileOptions.SequentialScan | FileOptions.Asynchronous);
            sha = await SHA256.HashDataAsync(master, token);
            if (!Convert.ToHexString(sha).Equals(row.FileHash, StringComparison.OrdinalIgnoreCase))
            {
                skipped++;
                continue;
            }

            var extractor = new AudioFingerprintExtractor(landmarks.Add);
            await NativeAudioDecoder.DecodeAsync(path, writer.Workspace, extractor.Append, token);
            if (landmarks.Count == 0)
            {
                skipped++;
                continue;
            }

        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or NotSupportedException or
                                      InvalidDataException or System.Runtime.InteropServices.COMException)
        {
            skipped++;
            Console.Error.WriteLine($"Music file {row.Id} skipped ({error.GetType().Name}).");
            continue;
        }
        writer.Add(row.Id, sha, landmarks, token);
        indexed++;
    }
}

if (indexed == 0)
{
    Console.Error.WriteLine($"No verified recordings could be indexed ({skipped} skipped).");
    return 3;
}

var (buckets, postings) = writer.Publish(token);
Console.WriteLine($"Indexed {indexed} recordings, skipped {skipped}, {buckets:N0} keys and {postings:N0} postings in {watch.Elapsed.TotalSeconds:F2}s.");
return 0;

static string? LocalMusicPath(string? storagePath, string[] roots)
{
    if (string.IsNullOrWhiteSpace(storagePath))
        return null;
    try
    {
        if (Uri.TryCreate(storagePath, UriKind.Absolute, out var uri) && uri.IsFile && !uri.IsUnc)
            storagePath = uri.LocalPath;
        if (!Path.IsPathFullyQualified(storagePath) || storagePath.StartsWith(@"\\", StringComparison.Ordinal))
            return null;
        var path = Path.GetFullPath(storagePath);
        foreach (var root in roots)
        {
            var relative = Path.GetRelativePath(root, path);
            if (Path.IsPathRooted(relative) || relative == ".." ||
                relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
                continue;
            var current = root;
            var safe = true;
            foreach (var part in relative.Split(Path.DirectorySeparatorChar))
            {
                current = Path.Combine(current, part);
                if (Path.Exists(current) && File.GetAttributes(current).HasFlag(FileAttributes.ReparsePoint))
                {
                    safe = false;
                    break;
                }
            }
            if (safe && File.Exists(path))
                return path;
        }
    }
    catch (IOException) { }
    catch (UnauthorizedAccessException) { }
    catch (ArgumentException) { }
    return null;
}
