# 2026-12-08 Related tracks and nested discussion sample

- Status: complete
- Owner: Codex
- Repository: Mizon.Server.API, codex/nested-discussion-demo
- Base: 3d4abeb
- Ownership: related-track queries, their SQL regression check and opt-in discussion fixture

## Request and acceptance criteria

Exclude the active track from album and singer lists. Return at most ten distinct tracks across the lead and featured singers. Seed an example conversation with nested replies for Arezoomeh in the existing local development database.

## Implementation and decisions

Singer tracks use release time with creation time as a fallback and a stable ID tie-breaker. Card queries preserve the selected order. The existing comments API already validates and persists nested parents on the same track. The fixture inserts two root comments and five replies without changing other rows. It verifies all three reply levels before commit and checks stable sample IDs on rerun.

## Validation

| Command / environment | Result | Limits |
| --- | --- | --- |
| ApiDiagnostics Release x64 | Passed | Loopback request, validation and cache checks |
| ApiDiagnostics --related-tracks-sql and --music-discussion-sql | Passed | Isolated SQL Server databases |
| SeedStoryTestData --seed-music-discussion twice | Passed | Existing local Mizon database. Second run inserted nothing. |

## Publication and handoff

Publish to main. No schema or SDK contract change is required. The Windows app consumes the existing related and discussion operations.
