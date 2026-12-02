# Random music suggestion API

- Status: complete
- Owner: Codex
- Date: 2026-12-02
- Repository and work branch: Mizon.Server.API, `codex/random-music-suggestion-api`
- Base commit: `128e8410c420abda91c4a68a806d5af69b8ec217`
- Related repositories: Mizon.API.DotNet and Mizon.Windows
- Scope: music suggestion route, DTOs, operation, JSON, validation and cache review.

## Request and acceptance criteria

Return a fresh playable catalog track for the music-home popup, with cover,
artist, genre, duration and a compact waveform.

## Implementation and decisions

`GET /Musics/MusicSuggestion` requires authentication. The optional
`ExcludeMusicPublicId` skips the previous result when another track is
available. Use a valid nonempty UUID at most once. The result uses the
standard typed response and returns private, uncached data. EF reads the
catalog and groups waveform energy into 48 buckets. Each bar uses the root
mean square of its stored frames, relative to the loudest bucket. An unanalyzed track
returns an empty waveform. The endpoint does not change catalog data.

## Validation

| Environment | Result | Limits |
| --- | --- | --- |
| .NET 11 Release x64 | Build passed | Existing project analyzer warnings |
| ApiDiagnostics | Passed 55 routes and 60 malformed-input checks | Synthetic HTTP, reflection-disabled JSON |
| Development SQL Server, read-only | 12 successful draws with 48 bars each, no adjacent repeats | Direct operation call |

## Handoff

The SDK provides the typed operation and Windows uses it from the popup and
its scoped Music Home MCP actions. The next server phase is personalization.

## Publication

Target branch: `main`. The commit containing this note is the server dependency
for the SDK and Windows changes.
