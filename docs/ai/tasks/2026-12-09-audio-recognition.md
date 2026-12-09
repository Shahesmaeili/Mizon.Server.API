# Duplex acoustic recognition on the Mizon API

- Status: complete
- Owner: Codex
- Date: 2026-12-09
- Repository: Mizon.Server.API
- Base: e944d6f
- Owned areas: acoustic index, matching operation, SignalR method and indexing diagnostics

## Contract

The signed-in `RecognizeMusic` invocation receives an algorithm version
and a channel of numbered fingerprint batches. A batch has at most 384
hash/frame pairs, with monotonic frames and a total of 4,800 points. Recordings
last up to ten seconds on Windows. The API limits the invocation to fifteen
seconds and permits one recognition session per connection and up to 48 per
server. A server update gives a ranked snapshot of up to eight distinct tracks.
The same invocation returns preliminary updates and a final snapshot.
Alternate recordings rank independently when enough overlapping audio remains.
Tracks with a changed content checksum or inactive catalog entry are excluded.

The query cache policy is live. Only the read-only, immutable index is shared
between requests. SQL Server remains the source of catalog identity and metadata.
EF Core keyset reads enumerate content for indexing. At recognition time the
catalog is queried in one batch when there are new candidates. Early consistent
landmarks can start one catalog read while upload continues. The visible confidence
threshold is unchanged. The first confident snapshot can bypass the periodic
progress interval. Fingerprint
packets, positions, match results and microphone audio are never persisted.

## Index generation

Run the Windows catalog tool using .NET 11 and an adjacent checkout of
Mizon.API.DotNet in a folder named `Mizon.API`. For a checkout on another drive
pass `-p:MizonSdkRoot=<sdk-repository-directory>` to `dotnet run`. Set the
`MIZON_FINGERPRINT_CONNECTION` environment variable in the invoking process
to the intended catalog's connection string. Pass a writable output directory
and one or more approved local media roots.

```powershell
dotnet run -c Release --project Tools/MusicFingerprintIndex -- <index-directory> <media-root>
```

The Windows audio decoder transcodes locally to PCM and the tool validates the
stored SHA-256 before reading each recording. Inaccessible paths, unsupported
codecs, missing hashes and hash mismatches are skipped. Storage backends must
make an approved local copy available before indexing. The tool does not update
the database. Sorted runs bound merge memory. File-backed inverted tables can
be mapped without loading the complete catalog into managed memory.
High-frequency hashes are dropped to bound query fan-out.

By default the API looks under `App_Data/Fingerprints` in its content root.
Set `AcousticRecognition__IndexDirectory` for another local path. Keep the
generation directories together with their `current` pointer and grant the
API read access and the indexing job write access. Publishing a generation
swaps the pointer atomically. In-flight sessions hold the previous mapping.
Remove old generations after their readers have closed. Renew the index after
catalog ingestion or replacement. The index is not committed to Git.

## Validation and handoff

The indexer and matcher were tested against the real Arezoomeh MP3 with a
native-decoded instrumental to check multiple matches and unrelated synthetic
audio to check exclusion. ApiDiagnostics supports a paced Kestrel test on a
loopback port, using a synthetic authenticated session and read-only access to
the catalog. The ten noisy digital crops matched at 1.98 seconds of input
audio. With EF Core 11.0.0 and SQL Server 2025 (17.0.1165.4), the paced
loopback test dropped from 3.35 s to 2.39 s cold and from 2.34 s to 1.98 s
warm after overlapping the first catalog read and prioritizing the first
confirmed result. Upload continued for ten seconds.
The development media root yielded one indexed recording. These timings do not
include a physical microphone, remote network or a million-track index.

```powershell
dotnet run -c Release --project Tools/MusicFingerprintIndex -- --verify <master> <instrumental> <test-batches-json>
dotnet run -c Release --project Tools/ApiDiagnostics -- --music-recognition <index-directory> <test-batches-json>
```

WinUI owns microphone permission, local capture, accessible presentation,
controller input and the separate MCP scope. The server never activates capture.

The shared DSP and SDK contract were published to Mizon.API.DotNet main
at `8a0d32c662c4313a8abb1bf82ffc62af553b30c3`.
