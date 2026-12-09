# Track structure API and Arezoomeh seed — 2026-12-09

- Status: complete
- Owner: Codex
- Base: dc23bc6
- Branch: codex/arezoomeh-structure
- Ownership: MusicFileStructures route, operation, SDK/WinUI wire contract,
  cache registration, input diagnostics and maintenance seed.

GET /Musics/MusicFileStructures takes one nonempty MusicFilePublicId. It
requires authentication, validates input before resolving the read operation
and returns existing active catalog files with an ordered segment array.
Each segment carries its type PublicId, English model label, Persian title,
hex color and millisecond bounds. A file with no annotations returns empty.
Responses use generated JSON, a shared authenticated five-minute server
cache and a two-minute SDK cap limited by the absolute server deadline.

Database dependency: Mizon.Database 0efaa30c26c219a4c93f9859c9e48207b455c266.
SDK: Mizon.API.DotNet c7566be, source-generated types and client cache.
Both changes are additive. No API connection/profile changes are required.

The opt-in MusicFileAnalysis command --seed-arezoomeh-structure is read-only
by default. Pass --apply to import the verified Arezoomeh master after the
database migration. It matches the catalog song and audio SHA-256, preserves
existing matching entries, and aborts on conflicting edits. Ten real ranges
from all-in-one-infer 3.1.0/harmonix-all were persisted. The final model frame
at 152460 ms was clipped to the actual clip duration, rounded to 152451 ms.
Following out-of-process maintenance, warm responses expire within five
minutes. The song has ten ranges using six distinct types.

Validation: Release x64 API diagnostics passed route enumeration and malformed
request checks with zero operation resolutions or cache invalidations. A
synthetic-auth loopback request against the live local SQL catalog returned all
ten segments and verified color, timestamps, auth and an actual server cache
hit. The maintenance seed inserted 10 rows and 0 on retry. Older pending
unrelated index migrations remained pending during this schema update.
