# Runtime Async in the server

- Owner: Codex
- Task: 2026-11-28-runtime-async
- Base: `6c087e25e725b07e9bca4b0a068104dc26c323ba`
- Owned files: the API and Logic project files and this task note.
- Companion repository: `Mizon.API.DotNet`, with an independent opt-in and no wire dependency.

With .NET SDK 11.0.100, the API and Logic projects opt in to
`runtime-async=on`. The compiler continues to select eligible methods.
MSBuild can disable the opt-in throughout a project graph with
`-p:UseRuntimeAsync=false`. See [Microsoft's Runtime Async documentation](https://learn.microsoft.com/en-us/dotnet/core/whats-new/dotnet-11/runtime#runtime-async).

Release metadata contained 198 Runtime Async methods in the API and 80 in
Logic, including HTTP middleware, SignalR and search writers. The server
abstractions and database projects forward tasks directly and have no
eligible async bodies. The Release API diagnostics passed generated JSON,
auth, NDJSON cancellation and backpressure, SignalR lifecycle, output cache,
localization and authenticated media-range tests. The diagnostics used
isolated fixtures. Production SQL timings and a full server NativeAOT
publish were outside the verified matrix.
