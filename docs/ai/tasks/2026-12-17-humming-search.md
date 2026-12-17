# Humming search

- Owner: Codex
- Integration branches: `codex/humming-search` in Database, Server, SDK and Windows.
- Database base: `a44b643`. Server base: `b06ae6b`. SDK base: `b45f7bb`. Windows base: `62eadce`.
- SDK also carries the existing playlist response prerequisite needed by the Windows integration build.

Deploy the database migration before enabling the new authenticated
`RecognizeMelody` hub method. The method accepts version 1 and ordered
batches of 1–40 pitch frames. A scan accepts at most 250 frames, times out
after 15 seconds and shares the existing one-scan-per-connection guard.
The server sends up to eight distinct catalog tracks, including the offset
into the original recording in milliseconds.

YIN runs on 12 kHz mono PCM at the client. The shared extractor is also used
by the offline indexer. Melody hashes nominate indexed vocal segments and
subsequence DTW aligns and ranks them. A completed index owns its segments
and postings, and is replaced atomically. The source media checksum guards
reads against stale references. The authenticated query stream is live.
Neither server nor SDK caches or persists microphone audio, pitch queries
or ranked results. Catalog workers persist only features derived from approved
reference recordings.

With `MIZON_FINGERPRINT_CONNECTION` set to the intended development catalog:

~~~powershell
dotnet run --project Tools/MusicFingerprintIndex -- --melody <music-public-id> <approved-root> --apply
dotnet run --project Tools/MusicFingerprintIndex -- --melody <music-public-id> <approved-root> --verify --fixture=<path>
dotnet run --project Tools/ApiDiagnostics -- --melody-recognition <path> <music-public-id>
~~~

Omitting `--apply` leaves the catalog unchanged. The verification fixture
is synthesized from source pitches and transposed by three semitones.
Physical microphone, Xbox/Narrator hardware and large-catalog quality need
independent validation. The separate microphone permission continues to gate
MCP read/cancel. The state includes the active search type and matched offsets.
