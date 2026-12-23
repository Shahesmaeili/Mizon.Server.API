# Required API review

For every HTTP endpoint, validate all input from JSON, query, route and
feature-specific headers before resolving a business operation. Add or update
the typed rule in `OperationInputValidation`, explicitly account for empty
requests and intentional defaults, and extend the route audit in
`RequestInputValidationChecks`. Keep existence, access and integrity checks
that depend on stored data inside the operation. Preserve generated JSON,
localized envelopes and framework status codes.

Classify every route for server and SDK caching. Safe reads use a documented
business TTL and a bounded cache key with account/session isolation where
needed. A read-only POST needs explicit opt-in and body variation. A write
declares its dependent invalidations even if its response can fail after
commit. Streams, binary ranges, live security state and expiring credentials
need an explicit freshness policy. The
[cache matrix](../../Mizon.Server.API/Caching/README.md) is the server/SDK
review checklist.

Keep both projects on .NET 11 and prefer generated serialization,
allocation-conscious APIs and cancellable I/O. Enable Runtime Async in
projects where A/B measurements demonstrate a useful improvement. Validate
JIT, NativeAOT where supported, and the regular consuming build. A microbenchmark
for a hot method does not measure the whole WinUI process or SQL engine.

## Async return types

Prefer `ValueTask<T>` for measured hot paths that frequently return a
synchronous result, such as a memory-cache hit, and have one direct await
per call. Keep `Task<T>` for shared in-flight work, repeated awaits, task
combinators, and public or framework contracts that already require it.
Only call `AsTask()` once at an actual composition boundary. Preserve
cancellation, timeouts, and fault behavior, and apply the CA2012 guidance.
Non-generic methods that already return `Task.CompletedTask` need their
own allocation or throughput evidence before a conversion.

Review the cache-hit and cache-miss paths together. Check allocations on the
hot path, and exercise pending work, cancellation and the existing consumer
contract. Keep source-generated JSON and test NativeAOT where supported.

## Original and translated track lyrics

`GET /Musics/MusicLyric` includes the public ID of the original lyric where
available. It prefers the track's first registered recording language and
falls back to the earliest lyric for older catalog entries. Each language
reuses existing `MusicLyrics` storage, and corresponding translated lines
use the original line order. Both lyric GET operations retain their existing
validation and existing cache policies in the music content domain (60 minutes on the server and 10 minutes in the SDK).
