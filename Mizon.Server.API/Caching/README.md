# Mizon response caching

ASP.NET Core 11 OutputCache controls the server cache. Authentication and
client context run before cache lookup. The .NET SDK uses a private in-memory
cache within the active session and device. Both layers vary by request and
language. Explicitly shared server catalogs still require authentication.

| Endpoint | Method | Server TTL | .NET SDK TTL | Server scope |
| --- | --- | --- | --- | --- |
| Clients/Me | GET | 15 s | Live for session bootstrap | Account + session |
| Clients/WindowsExplorerMenu | GET | 60 s | 45 s, bounded by server deadline | Account + session + language. No writes. |
| Clients/ClientProfile | GET | 30 s | 8 s | Account + session |
| Clients/ClientMoodTypes, ClientMoodPreviews | GET | 30 min | 30 min | Shared |
| Clients/FollowingActivities | POST | 5 s | 3 s | Account + session |
| Clients/Sessions | GET | Live | Live | Live security state |
| Persons/FeaturedPersons, PersonProfile, PersonMusics | GET | 15 s | 8 s | Account + session |
| Musics/Music | GET | 10 s | 7 s | Account + session |
| Musics/MusicSuggestion | GET | Live | Live | Authenticated random draw per request |
| MizonHub.RecognizeMusic | SignalR duplex | Live | Live | Per authenticated invocation. Only the read-only index is shared. |
| Musics/MusicContributors | GET | 5 min | 2 min | Shared |
| Musics/MusicFile | GET | 120 s | 60 s | Shared across devices. Signed links bypass caching. |
| Musics/MusicStemMix | GET | 5 min | 2 min | Shared across devices |
| Musics/MusicFileWaveform | GET | 1 h | 15 min | Shared |
| Musics/MusicFileStructures | GET | 5 min | 2 min | Shared authenticated catalog by file ID. Maintenance imports become visible within the cache expiry. |
| Musics/MusicLyric, MusicLyricLine | GET | 1 h | 10 min | Shared |
| Musics/MusicReactions | GET | 5 s | 3 s | Account + session |
| Musics/MusicReactionTypes | GET | 1 h | 15 min | Shared |
| Musics/MusicGenreTypes | GET | 5 min | 3 min | Shared |
| Musics/MusicAlbumDetails | GET | 5 min | 2 min | Shared active album tracks and music videos, varied by album, page and language. |
| Musics/MusicAlbumMusics | GET | 5 min | 2 min | Shared active album cards. Varies by track and language. |
| Musics/MusicContributorMusics | GET | 3 min | 1 min | Shared active singer catalog. Varies by track and language. |
| Musics/MusicComments | GET | 15 s | 8 s | Account + session |
| Musics/MusicCommentTagSearch | GET | 20 s | 10 s | Account + session |
| Musics/MusicPlaylists, MusicLibrary, MusicPlaylistDetails | POST | 10 s | 6 s | Account + session |
| Musics/MusicFeatures | POST | 10 s | 5 s | Account + session |
| Musics/MusicViewTrend | GET | 30 s | 15 s | Shared aggregate, normalized track and period |
| Musics/MusicViewHistory | GET | 30 s | 15 s | Shared across devices. Varies by track and period, invalidated by views. |
| Musics/MusicCommentInsights | GET | 20 s | 10 s | Shared all-time comments, replies and timestamp counts |
| Musics/MusicPlaylistInsights | GET | 15 s | 8 s | Per account/session. Playlist membership and relationship changes invalidate the widget. |
| Musics/MusicVoiceVariants | GET | 15 s | 8 s | Per account/session. Lists completed, synchronized renditions only. Music content changes invalidate the list. |
| Musics/MusicListeningInsights | GET | 30 s | 15 s | Shared all-time plays and listener counts, invalidated by plays |
| Musics/MusicPulseInsights | GET | 120 s | 60 s | Empty aggregate until an opt-in data source exists, vary by track |
| Stories/Stories, MusicStories | GET | 30 s | 15 s | Account + session, capped by earliest story expiry |
| Stories/StoryDetails | GET | 15 s | 8 s | Account + session, capped by story expiry |
| Medias/Media | GET | 120 s | 60 s | Shared across devices. Signed links bypass caching. |
| Search/Global | GET | Streamed | Streamed | Incremental NDJSON |
| Medias/MediaContent, PeerManifest | GET | Live | Live | Ranges and current peer publication |

Writes such as auth, session management, follow, reactions, comments, playlist
and story mutations always execute normally. Responses containing errors,
cookies, unrecognized requests and expired content are bypassed.
Signed HTTP media URLs bypass storage when their independent expiry is unknown.
When media metadata explicitly sets `peerManifestLookupAllowed` to `false`, the
SDK skips the probe. An enabled candidate still requires a live, authenticated
manifest lookup before any peer transfer.

## Absolute freshness and invalidation

An eligible response carries `Mizon-Cache-Until` as UTC Unix milliseconds.
The deadline survives output-cache hits and is capped by the original TTL,
story expiry or the next eligible carousel item. Cached bytes cannot restart
the TTL in the SDK. Browser and proxy responses continue to be private,
no-store. Missing or malformed deadlines cannot authorize an SDK cache entry
for scheduled content or potentially signed media. Live reads stay on the
normal paths, including the current session list and peer publication check.

Cache keys vary by exact query, representation and applicable device and
identity. POST lookup also varies by the exact JSON body. The .NET SDK sends
the five small read-only POST bodies uncompressed so the server can hash
and rewind their known-length JSON. No-store bypasses storage and lookup.
No-cache refreshes server storage.

Server write operations invalidate fixed dependency domains. SDK mutations
advance local domain generations even if the response is lost after a commit.
A read from before a write cannot restore the new generation. Album and
singer cards count likes, so views and plays leave their cache intact.
Music likes invalidate both catalog endpoints. Story creation invalidates all
story reads. Story likes invalidate details, and story views invalidate
detail totals and the viewer's lists across their sessions. The server uses
128 fixed generation buckets for the latter. Bucket collisions may cause
extra misses, while the full account/session key keeps responses separated.
Other SDK instances observe changes at expiry or through their existing live
events. Multiple API processes require coordinated invalidation in addition
to a shared store.

See [the required API review](../../docs/ai/API.md) for new endpoints.

## Limits and ownership

appsettings.json ResponseCache settings:

- Enabled: true; false bypasses response caching.
- SizeLimitBytes: 67,108,864 (64 MiB of cache storage; not preallocated RAM).
- MaximumBodySizeBytes: 2,097,152 (2 MiB per cached response).
- MaximumRequestBodyBytes: 65,536 (64 KiB for read-only POST hashing).

Larger or unknown-length request bodies still execute normally without caching.
Large responses are returned normally without being stored. Pooled request buffers
are cleared/returned. The request owns buffering streams; DI disposes cache/store
services. OutputCache supplies concurrent-miss locking. The limits do not bound
the whole process working set or all concurrent request allocations.

## Verification and measurements — 2026-11-09

Release/x64 build and ApiDiagnostics passed with JSON reflection disabled.
Real loopback Kestrel tests cover identity/session/query/device/body isolation,
shared catalogs, auth before hits, request body preservation, no-store/no-cache,
large bodies/responses, business errors, invalidations, in-flight races, expiry
(including a slow response), cancellation recovery and 16 simultaneous misses.
Real HTTPS read checks, HTTP/2+HTTP/3, streaming and SignalR also passed.
No actual write endpoints or database mutations were used for tests.

Controlled benchmark: same otherwise-idle API process, current local SQL Server
fixtures and identical requests; Cache-Control:no-store bypass versus normal
cache hits. Three rounds, 50 calls per route/mode, alternating order; 2,100
measured requests. TLS/EF/JIT were warmed before measuring; each cached batch's
first miss was measured separately. All response hashes matched and private
expiry metadata was absent from JSON. Times include HTTP/2 HTTPS transport and
reading the complete response, but exclude the client's JSON/hash verification.

| Endpoint | Mean bypass / hit (ms) | p95 bypass / hit (ms) | SQL commands per 150 bypass / hit requests |
| --- | --- | --- | --- |
| Me | 5.532 / 0.409 | 8.333 / 0.754 | 900 / 0 |
| Music | 6.181 / 0.321 | 7.843 / 0.492 | 1,350 / 0 |
| Library | 4.160 / 0.412 | 5.922 / 0.731 | 750 / 0 |
| Features | 7.371 / 0.348 | 11.064 / 0.661 | 1,500 / 0 |
| Following | 12.186 / 0.303 | 17.081 / 0.494 | 2,400 / 0 |
| Stories | 3.301 / 0.296 | 6.712 / 0.469 | 300 / 0 |
| Waveform | 16.684 / 2.827 | 24.323 / 7.912 | 450 / 0 |

The 1,050 bypass requests executed 7,650 EF commands; the 1,050 cache hits
executed zero. API-process CPU accumulated 10,515.625 ms versus 1,203.125 ms
(about 88.6% lower in this test). This excludes SQL Server and benchmark-client
CPU; Windows CPU counters have coarse granularity. EF command logging was enabled
equally in both modes to count SQL, so the bypass CPU includes that logging work.

Process working set ranged about 165-217 MiB in BOTH modes, and private bytes
about 69-120 MiB. These alternating snapshots do not isolate cache memory from
JIT/GC/connection buffers, and do not establish any RAM reduction. Cache trades
storage for saved queries/serialization. Its configured 64 MiB cap is not its
measured retained size or the application's total RAM limit.

First cache-miss latency still includes database work and cache population.
For example, Following misses were 19.77/11.86/13.97 ms across rounds, versus
0.303 ms average for hits. Me first misses varied 3.91-32.56 ms. These local,
small-data, repeated-key measurements are not a production SLA or expected
hit rate for arbitrary searches/users. Expiry and writes produce new misses.

Evidence is local (contains real response data; do not commit):
D:/MizonTaskDiagnostics/ResponseCache-20261109/

- checks.log, http-checks.log, build.log and server-http.log.
- Benchmark/cache-benchmark.json: raw samples, first misses, CPU and memory snapshots.
- Benchmark/summary.json, benchmark.log and server-benchmark.log: aggregation/SQL evidence.

Reusable benchmark command after starting a dedicated API on an unused port:

```powershell
dotnet <ApiDiagnostics.dll> --cache-benchmark https://localhost:55128 <API-project-directory> <output-directory> <server-process-ID> <optional-server-stdout-log>
```

The cache implementation does not add JSON reflection or runtime-generated types.
The existing EF query-precompilation limits still prevent certification of the
entire application as NativeAOT; a managed Release test is not a native publish test.

References:
- https://learn.microsoft.com/en-us/aspnet/core/performance/caching/output?view=aspnetcore-10.0
- https://github.com/dotnet/aspnetcore/tree/v10.0.0/src/Middleware/OutputCaching/src
