# Server request validation

- Owner: Codex
- Task: 2026-11-28-api-input-validation
- Base: `4c6ae745fdbed152b80451df9ca32ee75f43d616`
- Owned areas: HTTP operation dispatch, request DTO validation, search and SignalR guards, API diagnostics, and server development guidance.
- Dependencies: the existing .NET SDK wire format and Windows auth/MCP adapter.

HTTP endpoints with typed operations use `OperationInputValidation` after
framework binding and authentication. The validated HTTP executor returns
the existing business response envelope with localized safe errors. It
returns before resolving an operation or invalidating the response cache.
Authentication and session handling still run according to their existing
policies. Lookups and database-dependent business rules run in Logic
operations for accepted inputs.

The route inventory includes 54 HTTP endpoints, including the registered
batch mood preview endpoint. Buffer and file routes preserve their HTTP
protocol responses. Search continues to return an empty NDJSON stream for
queries shorter than two trimmed characters. It returns HTTP 400 above
256 characters. SignalR rejects malformed input before changing membership
or looking up listener identity.

The validator enforces documented page sizes, cursor shape, nonempty IDs
when supplied, bounded text and collections, and nested tags and widgets.
Playlist membership accepts up to 512 IDs and story creation accepts
up to 32 widgets. Write requests with false, zero or an empty list as an
explicit action require the relevant JSON property. This avoids interpreting
omission as an unlike, vote removal, policy reset or playlist removal.
The current SDK emits those values. Missing content is accepted for
parameterless routes and existing default-filter contracts.

To add an endpoint, add the typed rule or explicitly accept a parameterless
request in the validator, use the validated executor, and extend the route
inventory in `RequestInputValidationChecks`. For streaming or file routes
that bypass the executor, validate in the handler and keep its protocol.

Release API diagnostics used real Kestrel routes and generated JSON with
reflection fallback disabled. They audited all 54 HTTP routes and sent
57 invalid requests with zero operation database resolutions and zero
cache invalidations. Checks exercised authorization, Persian and English,
SignalR membership, cancellation and explicit false, zero and empty
values. Windows Debug x64 built with the updated SDK. Headless Windows
MCP permissions, auth outcomes and controller suites passed. Live accounts,
production SQL, and physical controller hardware were outside the test run.
