# Required API review

For every HTTP endpoint, validate all input from JSON, query, route and
feature-specific headers before resolving a business operation. Add or update
the typed rule in `OperationInputValidation`, explicitly account for empty
requests and intentional defaults, and extend the route audit in
`RequestInputValidationChecks`. Keep existence, access and integrity checks
that depend on stored data inside the operation. Preserve generated JSON,
localized envelopes and framework status codes.

Classify every route for server and SDK caching. Safe reads use a documented
business TTL and a bounded cache key with account/session isolation where
needed. A read-only POST needs explicit opt-in and body variation. A write
declares its dependent invalidations even if its response can fail after
commit. Streams, binary ranges, live security state and expiring credentials
need an explicit freshness policy. The
[cache matrix](../../Mizon.Server.API/Caching/README.md) is the server/SDK
review checklist.

Keep both projects on .NET 11 and prefer generated serialization,
allocation-conscious APIs and cancellable I/O. Enable Runtime Async in
projects where A/B measurements demonstrate a useful improvement. Validate
JIT, NativeAOT where supported, and the regular consuming build. A microbenchmark
for a hot method does not measure the whole WinUI process or SQL engine.
