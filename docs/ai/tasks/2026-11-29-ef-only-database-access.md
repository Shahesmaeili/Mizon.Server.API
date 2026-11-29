# Use EF Core for Mizon database access

- Owner: Codex
- Date: 2026-11-29
- Server baseline: 28c0877
- Database baseline: afdd313
- Identity index migration: Mizon.Database 11ea185eddd3105a5fe0ce00fcd0ced1c7614d05
- Owned areas: registration, playlist synchronization, migration diagnostics,
  identity lookup indexes, shared database policy

Registration now checks both active normalized identifiers inside a
serializable transaction. Existing transactions must use the same isolation.
Owned transactions retry deadlocks and lock timeouts using a fresh attempt.
Composite model indexes on username or email and IsActive support the
predicate ranges without requiring a data cleanup migration.

Playlist writes acquire a transactional write lock on the existing Client
row through a typed no-op update. The row's activity field retains its value.
The command timeout remains bounded, cancellation is propagated, and writes
for different owners use different rows. All API instances sharing a
database should switch together because the old advisory lock and new row
lock do not coordinate with each other.

Migration diagnostics generate commands from the EF model or migration and
submit them through EF's migration executor. They round-trip the target
migration, then advance the disposable database to the current model
before testing operations.

Source audit found no direct query execution in the server, SDK, Windows
client or active database model. Three published database migrations still
carry legacy data transformations for existing upgrades. They remain part
of migration history. The new index migration uses typed operations and
adds no seed or backfill.

Release builds and the normal API diagnostics passed. An isolated SQL
Server exercised normalized registration conflicts, concurrent playlists,
cancellation and independent owners. The person profile and music
discussion migration diagnostics passed. The 41 database model checks
passed, and EF reported no pending model changes. The migration was not
applied to the development or production database.
