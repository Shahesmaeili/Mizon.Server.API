# Runtime Async A/B in Mizon

- Owner: Codex
- Date: 2026-11-28
- Runtime: .NET 11.0.0, SDK 11.0.100, Windows x64 Release.
- Baseline source: server `602a646` and SDK `9ee6549`.
- Method: identical source and five alternating processes per mode.
  Only `UseRuntimeAsync` changed. Release IL confirmed 198 API, 80 Logic
  and 30 SDK methods in the enabled build and zero in the disabled build.

| Benchmark (median) | Off | On |
| --- | ---: | ---: |
| Server writer, 20 NDJSON rows | 32.23 us | 27.53 us |
| Kestrel loopback, output-cache hit | 193.63 us | 200.76 us |
| Kestrel loopback, bypass | 148.51 us | 149.43 us |
| SDK cached GET | 0.332 us | 0.306 us |
| SDK small JSON | 8.22 us | 7.47 us |
| SDK search, 200 streamed results | 223.02 us | 222.69 us |
| SQL-backed song detail | 6.61 ms | 6.45 ms |
| SQL-backed library | 3.85 ms | 3.85 ms |
| SQL-backed client profile | 1.92 ms | 2.10 ms |
| SQL-backed Persian search | 1.37 ms | 1.44 ms |

The NDJSON writer improved in all five pairs. Small JSON allocated
72 fewer bytes per SDK request. SQL tests were read-only against a local
database and produced identical response fingerprints and command counts.
Real query and network timings varied. The API and Logic DLLs together
were 398 KiB smaller, and the two SDK DLLs were 30 KiB smaller. Retain
the opt-in in those four projects for the measured footprint and transport
gains. The WinUI UI project itself was outside the runtime and memory
benchmark. The component tests are managed Release, and NativeAOT is
verified separately in the SDK diagnostics.
