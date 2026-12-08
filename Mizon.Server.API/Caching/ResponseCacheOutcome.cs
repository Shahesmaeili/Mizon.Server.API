using System.Globalization;
using Microsoft.AspNetCore.OutputCaching;

namespace Mizon.Server.API.Caching;

public sealed class ResponseCacheOutcome
{
    public bool IsSuccess { get; private init; }
    public DateTimeOffset? ExpiresAt { get; private init; }
    public bool SkipCache { get; private init; }

    public static void Set(HttpContext http, bool isSuccess, DateTimeOffset? expiresAt = null, bool skipCache = false)
    {
        if (http.Features.Get<ResponseCacheRequestState>() is not { } state) return;

        var cache = state.Context;
        var now = state.Clock.GetUtcNow();
        var deadline = now + state.Rule.Duration;
        if (expiresAt is { } limit && limit < deadline) deadline = limit;

        skipCache |= !isSuccess || deadline <= now || http.Response.Headers.ContainsKey("Set-Cookie")
            || http.Response.StatusCode != StatusCodes.Status200OK;
        http.Features.Set(new ResponseCacheOutcome { IsSuccess = isSuccess, ExpiresAt = deadline, SkipCache = skipCache });
        if (skipCache)
        {
            cache.AllowCacheStorage = false;
            return;
        }

        // The same absolute deadline travels with a cache hit. A downstream
        // SDK never starts a fresh TTL on an already cached representation.
        cache.ResponseExpirationTimeSpan = deadline - now;
        http.Response.Headers["Mizon-Cache-Until"] = deadline.ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture);
    }
}

internal sealed record ResponseCacheRequestState(OutputCacheContext Context, ResponseCacheRule Rule, long[] Versions, int ClientId, TimeProvider Clock);
