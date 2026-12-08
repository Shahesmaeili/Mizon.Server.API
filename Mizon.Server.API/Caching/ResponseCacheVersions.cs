using System.Globalization;
using Microsoft.AspNetCore.OutputCaching;

namespace Mizon.Server.API.Caching;

public sealed class ResponseCacheVersions(IOutputCacheStore store, ILogger<ResponseCacheVersions> logger)
{
    // Account-local story flags use a fixed number of buckets. A collision
    // causes extra evictions only; the cache key still contains the full identity.
    private const int ViewerBucketCount = 128;
    private static readonly int DomainCount = Enum.GetValues<ResponseCacheDomain>().Length;
    private readonly long[] _versions = new long[DomainCount + ViewerBucketCount];

    internal long[] Capture(ResponseCacheDomain[] domains, int clientId)
    {
        var snapshot = new long[domains.Length];
        for (var index = 0; index < domains.Length; index++)
            snapshot[index] = Volatile.Read(ref _versions[Slot(domains[index], clientId)]);
        return snapshot;
    }

    internal bool IsCurrent(ResponseCacheDomain[] domains, long[] snapshot, int clientId)
    {
        for (var index = 0; index < domains.Length; index++)
            if (Volatile.Read(ref _versions[Slot(domains[index], clientId)]) != snapshot[index]) return false;
        return true;
    }

    private static int Slot(ResponseCacheDomain domain, int clientId) => domain == ResponseCacheDomain.StoryViewer
        ? DomainCount + (clientId & (ViewerBucketCount - 1))
        : (int)domain;

    internal static string Tag(ResponseCacheDomain domain, long version, int clientId) =>
        string.Create(CultureInfo.InvariantCulture, $"mizon:{Slot(domain, clientId)}:{version}");

    public ValueTask InvalidateAsync(params ResponseCacheDomain[] domains) => InvalidateAsync(0, domains);

    internal async ValueTask InvalidateAsync(int clientId, ResponseCacheDomain[] domains)
    {
        // Change every key generation BEFORE eviction. A read already in flight
        // can never repopulate the generation used by subsequent requests.
        var expiredTags = new string[domains.Length];
        for (var index = 0; index < domains.Length; index++)
        {
            var previous = Interlocked.Increment(ref _versions[Slot(domains[index], clientId)]) - 1;
            expiredTags[index] = Tag(domains[index], previous, clientId);
        }
        foreach (var tag in expiredTags)
        {
            try
            {
                // Committed writes must invalidate even if their caller disconnected.
                await store.EvictByTagAsync(tag, CancellationToken.None);
            }
            catch (Exception exception)
            {
                // New reads already use the new generation; old entries age out.
                logger.LogWarning(exception, "Could not evict obsolete response cache tag {Tag}", tag);
            }
        }
    }
}
