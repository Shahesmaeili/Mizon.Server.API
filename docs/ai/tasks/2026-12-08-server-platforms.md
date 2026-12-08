# Cross-platform API host

- Owner: Codex
- Date: 2026-12-08
- Scope: API startup, managed publishing, and HTTPS smoke coverage.
- Baseline: API `bb1b449010fefee3a55094df29ceb5cb3b24d9b2`,
  database source `aced948c0d04f727b17769f76e752221d16e3a93`.

The API reads `ConnectionStrings:Mizon` and uses a local integrated-auth
default on Windows. The portable host keeps the default HTTPS port and can
use deployment-managed Kestrel endpoints and certificates. Normal managed
publish retains the EF and SqlClient metadata.

The [running and publishing instructions](../PROJECT.md#running-the-api-on-windows-linux-and-macos)
cover the sibling checkout, local certificates, platform runtime IDs and the
requirement for a reachable SQL Server with the Mizon schema.

The `Server platforms` workflow tests the published executable with asset
initialization disabled. A verified HTTP 401 checks transport, startup, and
authentication routing. SQL-backed operations require a separate database
fixture.

Local verification used .NET 11.0.100 on Apple Silicon. API diagnostics passed.
The self-contained macOS executable accepted connections over verified HTTP/2
and HTTP/1.1. It returned HTTP 401 on the protected client endpoint and the
existing error envelope for an empty login request. The missing-connection
startup error was also verified.
