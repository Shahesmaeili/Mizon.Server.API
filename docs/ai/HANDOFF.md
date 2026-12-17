# Server handoff — .NET 11 upgrade, 2026-11-10

## Track voice renditions — 2026-12-16

See the [voice rendition handoff](tasks/2026-12-16-track-voice-renditions.md).


## Track playlist insights — 2026-12-13

The authenticated MusicPlaylistInsights read returns the count of other
people's playlists visible to the caller and up to five recent track additions. The latest item remains available for earlier clients.
It shares the existing playlist detail access rule and membership invalidation.

## Timed music file structure — 2026-12-09

GET /Musics/MusicFileStructures serves authenticated, ordered waveform tags
with catalog colors. The local Arezoomeh master has ten real segments.
See the [API contract, seed and checks](tasks/2026-12-09-music-file-structures.md).

## Arezoomeh studio lyric timing — 2026-12-09

The development recording now has verified acoustic word intervals for
22 lines. The remaining four captions retain line timing. See the
[local catalog validation](tasks/2026-12-09-local-music-catalog.md#word-timing-from-the-studio-master).

## Acoustic song recognition — 2026-12-09

Authenticated duplex SignalR receives versioned spectral hashes and streams
ranked track snapshots. The server uses an immutable local inverted index
and rechecks new candidates against the current EF Core catalog. See the
[indexing procedure and contract](tasks/2026-12-09-audio-recognition.md).

## Media and track read optimization — 2026-12-09

Equivalent media metadata, original file, view history and stem reads share
server responses across authenticated devices. Signed links still bypass both
caches. Media metadata exposes an optional peer-lookup capability so disabled
peer publishing avoids manifest requests in the .NET downloader. The SDK
coalesces repeated cacheable GET misses. View history and stem mix each issue
one EF Core query. The session check remains live. See the [cache matrix](../../Mizon.Server.API/Caching/README.md).

## Windows Explorer context menu

The authenticated GET /Clients/WindowsExplorerMenu returns an ordered, localized
list of static menu entries with stable keys, Mizon routes and logo identifiers.
By default it returns music and playlists. Set the optional server setting
WindowsExplorerMenu:Clients:<client-public-id> to a comma-separated subset/order
of music and playlists for a particular account. The empty string hides both
entries for that account. The operation reads no database tables and adds no
write endpoint. Cache entries are private to the authenticated session and
language.

## ARM64 deployment — 2026-12-08

The Windows solution and folder profiles expose ARM64. The API publishes for
win-arm64 and linux-arm64 on .NET 11 with the native ARM64 runtime. Windows
SqlClient uses ARM64 SNI. Server API production NativeAOT remains a separate
EF/SqlClient validation effort. All twelve tracked server C# tools cross-built
for Windows ARM64, including the Whisper CPU transcriber. API diagnostics and
41 database regression checks passed on x64 without a database connection.
ARM64 runtime behavior and external Python/model/device integrations require
an ARM64 environment.

## Track details album and vocal credits

The existing album and contributor GET operations supply bounded discovery
rails with additive duration, localized genre, cover and public performer
metadata. The artist rail matches lead and guest singers on both sides;
the album rail keeps all active album members. Album and singer cards share
authenticated server cache entries per track and language. Playback and view
writes preserve those entries, while likes invalidate them. Story lists and
details keep private account/session entries and respect story expiration.
See [track read cache policy](../../Mizon.Server.API/Caching/README.md) for
both layers and write dependencies. No database migration or remix endpoint
is required.


## Independent track insight cards — 2026-12-05

`MusicViewHistory` supplies the chart's period and buckets. `MusicCommentInsights`,
`MusicListeningInsights`, and `MusicPulseInsights` take only a track ID. Their
counts are independent of the chart period. The pulse route returns zero
samples and null BPM until there is an opt-in measurement store. The original
`MusicViewTrend` contract stays available to earlier clients. Server cache
lifetimes and write dependencies are documented in the cache matrix.

## Track view timeline — 2026-12-04

Authenticated MusicViewTrend returns aggregate hourly, daily or monthly
view buckets, plus play and comment counts for the same window. It uses
the current persisted view semantics and source-generated JSON. The new
read is cached for 30 seconds; view, play and comment writes invalidate it.
See the [contract and checks](tasks/2026-12-04-track-view-trend.md).

## Random suggestion waveform dynamics — 2026-12-02

Compact waveform buckets combine the stored RMS frames using mean squared
energy. This preserves track dynamics when peak samples saturate across the
whole song. The authenticated route and 48-value response are unchanged.
The read-only Arezome fixture changed from one to ten visible height levels.
API validation and cache checks passed.

## Random music suggestion — 2026-12-02

The authenticated `GET /Musics/MusicSuggestion` returns a playable catalog
track and compact waveform on each request. See the [API contract and
verification](tasks/2026-12-02-random-music-suggestion.md).

## EF Core-only database operations — 2026-11-29

Registration protects active identifiers with indexed serializable reads
and retries owned transactions after SQL Server lock conflicts. Playlist
mutations serialize on the owning Client row through EF ExecuteUpdate.
Migration diagnostics use EF's typed commands and migration executor.
See [implementation and checks](tasks/2026-11-29-ef-only-database-access.md).

## Safe read caching and Runtime Async benchmark — 2026-11-28

Server and SDK reads share an absolute freshness deadline, including cache
hits. Person reads and comment tag lookups have explicit output policies.
See the [cache matrix](../../Mizon.Server.API/Caching/README.md) and
[Runtime Async measurements](tasks/2026-11-28-runtime-async-benchmark.md).

## API request validation — 2026-11-28

HTTP operations check bound inputs before operation resolution and cache
invalidation. Request rules and tests are required for new routes. See
[request validation and coverage](tasks/2026-11-28-api-input-validation.md)
and the separate [Runtime Async rollout](tasks/2026-11-28-runtime-async.md).

## Batch mood previews — 2026-11-28

The authenticated `GET /Clients/ClientMoodPreviews` returns a map of preview IDs
to encoded images. Each request takes up to 32 existing preview IDs. The
operation reads active mood previews from the allowed local media store and
limits each image to 32 KiB. The authenticated output cache shares mood
catalog and preview responses across devices for 30 minutes. Preview sets
have separate cache keys.

The .NET SDK and Windows picker consume the additive route. Release build
and synthetic Kestrel cache and media checks passed. Live database-backed
preview delivery was not exercised.

## Public peer media manifests — 2026-11-21

The authenticated manifest route enables verified peer ranges for explicitly
published public media. It uses deployment-owned digests and falls back cleanly
when none are configured. See [configuration and checks](tasks/2026-11-21-public-peer-media.md).

## Development HTTPS on a changing LAN — 2026-11-21

An opt-in Development configuration can own the Kestrel listeners and keep
the existing localhost certificate while negotiating HTTP/3 on the same port.
See the [development settings and validation](tasks/2026-11-21-development-lan-https.md).

## Track comment discussion — 2026-11-20

`Musics/MusicComments` supports paged threads, exact comments, sorting and
optional timed-only reads. Create supports replies and typed tags. Vote and
tag lookup routes are available after deploying the matching database migration.
See the [contract and checks](tasks/2026-11-20-music-comment-discussion.md).

## Main-window profile presence — 2026-11-11

The authenticated hub now acknowledges main-window focus through the existing
connection, with caller-only events, connection identity and monotonic intent
revisions. State is ephemeral and cleared on disconnect; no database or global
presence broadcast was added. Real loopback production SignalR/generated JSON and
the existing API diagnostics pass. See the [contract and checks](tasks/2026-11-11-profile-window-presence.md).
Coordinate the matching SDK/Windows changes before deploying this feature.

## Taskbar companion solution restore — 2026-11-11

The latest VS Rebuild log passed the server but failed with NETSDK1005 for
`Mizon.Windows.Taskbar`: its assets still targeted .NET 10. The open `.slnx`
omitted the companion, although the legacy `.sln` included it. It is now included
with an x64 mapping so solution restore refreshes its .NET 11 dependencies.
VS MSBuild Debug/x64 solution Restore and Rebuild passed (0 errors; existing
warnings remain). Main-app output contains the companion payload. No Windows
source, runtime behavior or deployment changed. See the
[task record](tasks/2026-11-11-taskbar-solution-restore.md) for validation limits.

## Visual Studio build compatibility — 2026-11-11

The API's SDK 11.0.100 StaticWebAssets tasks could not load
`Microsoft.Bcl.AsyncInterfaces, Version=10.0.0.10` in Visual Studio's
full-framework MSBuild. The project now imports scoped .NET TaskHost overrides
through the SDK's `CustomAfterStaticWebAssetsSdkTargets` hook. Hot Reload and
static assets remain enabled; no application packages or SDK installation files
were changed. The override applies only to Full MSBuild with SDK 11.0.100.

The [empty-cache follow-up](tasks/2026-11-11-empty-static-assets-cache.md) adds
automatic recovery for the SDK's five known empty/whitespace-only asset caches.
It runs before consumers in normal and design-time builds, under either VS MSBuild
or CLI with SDK 11.0.100. It preserves valid caches and other configuration/output
files; there is no recursive cleanup or cache-disable flag.

See [the reproduction and verification note](tasks/2026-11-11-vs-static-web-assets.md).
Do not replace this with a runtime NuGet reference or remove it based only on a
successful CLI build: CLI uses a different task runtime. When upgrading the SDK,
verify fresh Debug, incremental Debug and Release builds using VS MSBuild.

## Upgrade checkpoint

All 13 server, Logic, shared infrastructure and utility projects target .NET 11.
SDK11.0.100 is selected by global.json with patch roll-forward. ASP.NET Core,
EF Core and related framework packages are aligned to 11.0.0. The two tracked
Visual Studio folder publish profiles also use net11.0.

Database, .NET SDK and Windows upgrades are coordinated in the same task.
Baseline executables were retained before changing production targets.
No schema, migration, stored data, API contract, authorization rule or UI design changed.

## Validation

- All 13 projects: Release/x64 build passed.
- API isolated checks passed: authentication, generated NDJSON/backpressure,
  diagnostics, SignalR lifecycle/concurrent membership, real OutputCache
  isolation/expiry/invalidation/failure/cancellation.
- Baseline/candidate SQL smoke runs: all 53 read-only operation cases passed;
  response hashes and query counts match. Repeated measurements are separate.
- SQL checks use a SELECT-only interceptor; no seeds/imports/migrations ran.

See [the task record](tasks/2026-11-10-net11-upgrade.md) and
[benchmark workflow](../../Tools/RuntimeUpgradeBenchmarks/README.md).
Older PERFORMANCE.md results are historical, not .NET10-versus11 measurements.

## Boundaries

- Full EF-consuming API NativeAOT support is not established. Model/component
  NativeAOT checks do not prove all dynamically composed queries support AOT.
- EF/SqlClient AOT and trimming warnings remain visible where applicable.
- Allocation traffic is not total WinUI working set, GPU memory or frame rate.
- No Windows registration, deployment, application restart or UI automation was
  performed by this server migration.
- The existing development JWT value previously approved by the user is unchanged.

Read the performance report and cross-repository task notes before further work.

## Actual WinUI memory follow-up —2026-11-11

[Real packaged app measurements](../performance/net11/WINUI_MEMORY.md) now cover
Login and MusicHome, separately from the earlier headless allocations/SDK peaks.
Twelve valid Release/x64 runs produced360 samples. Private resident medians were
59.28→59.91MiB and181.46→182.07MiB; ranges overlap, so no meaningful reduction is
claimed. One .NET10native crash was excluded and documented. Original package
registration/state was restored. Reproducible external tools and sanitized evidence
are included; no product code or API behavior changed in this follow-up.

## Music home demo artwork — 2026-11-11

The twelve known sample stories and four featured hero slides now use licensed
music photography. An explicit .NET Logic operation inserted eighteen dedicated
Media rows and repointed only those fixture content/preview relations. Existing
avatars, music covers, original media, authors and widgets are preserved. Video
fixtures use silent twelve-second photo-motion loops with matching frame previews.

Assets and attribution are committed under `Mizon.Server.API/App_Data/MusicHomeArtwork`.
The tool's artwork mode is plan-only unless `--apply` is passed; it is not an API
endpoint or startup seed. Exact scope, readback/idempotency and preservation results:
[artwork task record](tasks/2026-11-11-music-home-artwork.md).
No schema/UI changes or Windows automation were required.

Track details return an optional active MusicVideo summary with video and cover media IDs via GET /Musics/Music. Deploy the AddTrackMusicVideos migration before this server version. Release build and isolated API diagnostics passed without database writes.

## Safar structure — 2026-12-17

The Paricheh recording of Safar has a source-hash-guarded structure seed.
The existing MusicFileStructures API serves the annotations for the original
file. The offline seed command is dry-run by default.

## Humming search - 2026-12-17

The Windows microphone now has a humming mode using the additive
`RecognizeMelody` duplex SignalR method. Deploy the three melody index
tables first. See the [contract and validation](tasks/2026-12-17-humming-search.md).
