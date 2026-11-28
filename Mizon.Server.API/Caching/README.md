# Mizon response caching

ASP.NET Core 11 OutputCache controls the server cache. Authentication and
client context run before cache lookup. The .NET SDK uses a private in-memory
cache within the active session and device. Both layers vary by request and
language. Explicitly shared server catalogs still require authentication.

| Endpoint | Method | Server TTL | .NET SDK TTL | Server scope |
| --- | --- | --- | --- | --- |
| Clients/Me | GET | 15 s | Live for session bootstrap | Account + session |
| Clients/ClientProfile | GET | 30 s | 8 s | Account + session |
| Clients/ClientMoodTypes, ClientMoodPreviews | GET | 30 min | 30 min | Shared |
| Clients/FollowingActivities | POST | 5 s | 3 s | Account + session |
| Clients/Sessions | GET | Live | Live | Live security state |
| Persons/FeaturedPersons, PersonProfile, PersonMusics | GET | 15 s | 8 s | Account + session |
| Musics/Music | GET | 10 s | 7 s | Account + session |
| Musics/MusicContributors | GET | 5 min | 2 min | Shared |
| Musics/MusicFile | GET | 60 s | 15 s | Shared |
| Musics/MusicStemMix | GET | 5 min | 60 s | Shared |
| Musics/MusicFileWaveform | GET | 1 h | 15 min | Shared |
| Musics/MusicLyric, MusicLyricLine | GET | 1 h | 10 min | Shared |
| Musics/MusicReactions | GET | 5 s | 3 s | Account + session |
| Musics/MusicReactionTypes | GET | 1 h | 15 min | Shared |
| Musics/MusicGenreTypes | GET | 5 min | 3 min | Shared |
| Musics/MusicAlbumMusics, MusicContributorMusics | GET | 30 s | 12 s | Account + session |
| Musics/MusicComments | GET | 10 s | 5 s | Account + session |
| Musics/MusicCommentTagSearch | GET | 20 s | 10 s | Account + session |
| Musics/MusicPlaylists, MusicLibrary, MusicPlaylistDetails | POST | 10 s | 6 s | Account + session |
| Musics/MusicFeatures | POST | 10 s | 5 s | Account + session |
| Stories/Stories, MusicStories | GET | 5 s | 3 s | Account + session |
| Stories/StoryDetails | GET | 3 s | 2 s | Account + session |
| Medias/Media | GET | 60 s | 15 s | Shared |
| Search/Global | GET | Streamed | Streamed | Incremental NDJSON |
| Medias/MediaContent, PeerManifest | GET | Live | Live | Ranges and current peer publication |

Writes such as auth, session management, follow, reactions, comments, playlist
and story mutations always execute normally. Responses containing errors,
cookies, unrecognized requests and expired content are bypassed.
Signed HTTP media URLs bypass storage when their independent expiry is unknown.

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
A read from before a write cannot restore the new generation. Other devices
observe changes at expiry or through their existing live events. Multiple API
processes require coordinated invalidation in addition to a shared store.

The server store limits storage to 64 MiB, individual responses to 2 MiB and
body hashing to 64 KiB by default. Larger or unknown-length inputs and
responses continue normally. These limits refer to server cache storage.
See [the required API review](../../docs/ai/API.md) for new endpoints.
