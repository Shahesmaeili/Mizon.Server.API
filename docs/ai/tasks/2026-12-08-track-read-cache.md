# 2026-12-08 Track and story read cache

- Status: complete
- Owner: Codex
- Repository: Mizon.Server.API, codex/track-read-cache
- Base: 0963d39
- Related: Mizon.API.DotNet main, 6fb26eb856765f1e767474c2f4e3394be06927d5
- Ownership: response cache catalog and generation policy, API cache diagnostics and validation audit

## Request and acceptance criteria

Give story lists, story details, album cards and singer cards useful cache lifetimes in the server and SDK. Reopening a track should preserve album and singer entries even when the app records a view.

## Implementation and decisions

Album cards use five minutes and singer cards use three minutes. The payloads contain public catalog metadata, so authenticated calls share server entries by request and language. Story lists and details retain account/session isolation and use 30 and 15 seconds at most. Actual story expiration remains authoritative. View and play writes preserve album and singer responses. Music likes invalidate their counts. Story views refresh the viewer's lists through fixed generation buckets and refresh detail totals. Story likes invalidate details, and creation invalidates all story reads.

## Validation

| Command / environment | Result | Limits |
| --- | --- | --- |
| ApiDiagnostics Release x64 | Passed | Loopback Kestrel, synthetic writes, validation and deadline coverage |
| SDK managed and win-x64 NativeAOT cache diagnostics | Passed | Synthetic transport |
| Windows MCP AccessTests, Release | Passed | Synthetic track actions and consent, no physical controller or visual checks |

## Handoff and publication

Publish the server and SDK on main. Existing running processes use their loaded binaries until the next start. No migration, persistent data change or new MCP permission is needed.
