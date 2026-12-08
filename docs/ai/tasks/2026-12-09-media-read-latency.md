# 2026-12-09 music and media request hotspots

- Status: complete
- Owner: Codex
- Repository/branch: Mizon.Server.API, codex/optimize-music-media-reads
- Base: 65a85ba9f69bd73af9adf28eb4175703ef5789c8
- Related: Mizon.API.DotNet, codex/coalesce-media-and-music-reads
- Ownership: media capability hint, view/stream read queries, cache policies and their diagnostics

## Evidence

A supplied trace had 163 completed HTTP/3 requests, one cancelled request, and
381 EF commands. Durations overlap so the sums describe accumulated work and
are not wall-clock elapsed time.

| Endpoint | Count | Maximum (ms) | Sum (ms) |
| --- | ---: | ---: | ---: |
| Medias/Media | 40 | 583.67 | 3961.62 |
| Musics/MusicViewHistory | 9 | 615.50 | 679.51 |
| Medias/PeerManifest | 63 | 230.85 | 490.58 |
| Musics/MusicStemMix | 2 | 330.90 | 332.55 |
| Musics/MusicComments | 6 | 249.76 | 284.66 |

All recorded PeerManifest requests returned 404. One other Media request was
cancelled after 872.69 ms. The authentication query appeared 195 times and
accumulated 1082 ms with a 97 ms maximum. The Medias lookup appeared 26 times
and accumulated 375 ms with a 123 ms maximum. The MusicViews bucket query
appeared nine times and accumulated 129 ms with a 93 ms maximum.

## Implementation and validation

The live session check remains unchanged. Media metadata advertises when peer
lookup is impossible and the SDK skips the probe only on an explicit false.
Stable reads share server cache entries across device headers while preserving
authentication and query/representation boundaries. Comment data stays scoped
to account/session. See the [cache matrix](../../Mizon.Server.API/Caching/README.md).

The SQL Server LocalDB fixture verified two to one commands for view history
and three to one for successful stem mix lookup. It covered bounds, zero
buckets, inactive tracks, absent stems and the peer capability. API diagnostics
exercised actual Kestrel response-cache isolation and all validation checks.
The SDK fixture sent one request for sixteen concurrent identical cold reads.
The request, cache and SQL counts were measured with synthetic fixtures.
Deploy-time latency and real cache-hit rate were not measured.

## Publication

Push the wire-compatible server and SDK changes to their respective main
branches. Existing clients can ignore the added media metadata field.
