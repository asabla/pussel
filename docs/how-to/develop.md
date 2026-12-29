# Develop from source

Install mise, Python 3.11 or later and Docker Compose v2. The SDK is pinned in `global.json`. Review the local tasks before trusting the project. From the project root run

```sh
mise trust
mise install
mise run dev
```

This starts PostgreSQL on loopback port 55432, builds the project, installs [data packages](data.md) and starts both processes. For a manually installed .NET 10 SDK, use `docker compose up -d --wait db`, then `dotnet run -- data sync`, then run `dotnet run -- serve` and `dotnet run -- worker` in separate terminals. The API defaults to loopback port 3000. Use one launch method at a time.

| Command | Effect |
| --- | --- |
| `mise run test` | Tests the HTTP contract, import lifecycle, domain rules, private catalogue, quota and simulated provider. Installs all subjects in the configured development database. Uses temporary databases on the local Compose server for isolated tests. |
| `python3 tests/audit.py` | Optional integration check with Python 3.10+ and the local server running. Compares 146,160 fields and expected gaps to the pinned releases. Live revisions can legitimately differ. |
| `mise run package` | Tests and publishes the ready-to-run Compose folder in `dist/`. Requires a POSIX shell. |
| `mise run status` | Reads local provider status. In Compose use `docker compose exec worker dotnet Pussel.dll status`. |
| `dotnet run -- refresh` | Rechecks the 19 worker imports, including Kolada. Each source has a fixed request and deadline. |
| `mise run bulk` | Compatibility command to check 2008–2013. These years are now included at startup. In Compose use `docker compose exec worker dotnet Pussel.dll bulk`. |
| `dotnet run -- catalogue file.rdf` | Validates and stages a local DCAT subset. Only explicit file imports are supported. |

`GET /health` checks the HTTP process. Use the private status command to distinguish disabled, pending, degraded, expired and ready sources. `GET /graphql?sdl` exports the effective schema. The tests compare the exported types, descriptions, fields, arguments, defaults, nullability and enum values with the approved file. A second check verifies that every revision 3 field and signature is preserved. Hot Chocolate adds execution directives. An intentional schema revision also requires reviewing and updating the pinned contract checksum in the tests.

## Check changes

Run `mise run package` from the repository root before submitting changes. GitHub Actions uses the same command for pull requests and pushes to `main`. To investigate a failure, run the relevant task on its own.

| Task | Checks |
| --- | --- |
| `mise run readability` | Restores dependencies, checks Ruff formatting and lint rules across the repository, verifies both .NET projects with `dotnet format`, and builds them with warnings treated as errors. |
| `mise run architecture` | Restores the verified compiler inputs to the ignored Data files and runs the Python tests for source projections, the domain vocabulary and the schema boundary. |
| `mise run test` | Runs readability checks and the .NET tests with PostgreSQL. |

Fix layout locally with `mise x ruff@0.14.10 -- ruff format .`, `dotnet format Pussel.csproj` and `dotnet format tests/Pussel.Tests.csproj`. Review the diff before committing.

Both languages use a cyclomatic complexity limit of 15 to flag functions with many decision paths for review. Python also limits functions to 40 statements to catch long procedures with few branches. These are project thresholds. Extract an operation when it has a clear responsibility of its own.

- C# uses the SDK for braces and complexity (IDE0011 and CA1502). StyleCop checks multiline blocks and spacing after closing braces and between members (SA1502, SA1513 and SA1516). Other StyleCop categories are editor suggestions. SA0001 concerns XML documentation output, which neither project generates.
- Python uses Ruff for imports, multiple statements on a line, complexity and statement counts (I, E701, E702, C901 and PLR0915) alongside its default checks.

During [code review](https://code-intent-evidence.emilsoderling.chatgpt.site/), keep each operation beside its error check and separate independent groups with one blank line. Verify that refactoring preserves evaluation order, deferred queries, cancellation, disposal and exception handling. Cover risky changes with a behavioural test.

The repository uses SHA-256 Git object IDs. For 64-character revisions the build disables Source Link generation because the .NET 10 GitHub task expects 40 characters. The application still verifies its data and schema checksums.

For data changes, follow [Integrate a dataset](integrate.md). For database configuration and network limits, see [Runtime and deployment](../reference/runtime.md).

## Activate the optional traffic import

Trafikverket is disabled by default. After [registration](https://www.trafikverket.se/e-tjanster/trafikverkets-oppna-api-for-trafikinformation/) and approval of the intended use, put the credential in a restricted file under `secrets/traffic/reader` in a private configuration directory. Put the following in `providers.local.json` in that directory.

```json
{
  "providers": {
    "trafikverketTraffic": {
      "enabled": true,
      "credentialRef": "secrets/traffic/reader"
    }
  }
}
```

Set `PUSSEL_CONFIG` for the worker to that directory. The default is its working directory. With Compose, mount the private directory read-only into the worker only and set the variable to the path inside the container. Ensure the container user can read the files. Never commit the key. The worker checks the settings once per minute and validates a single Stockholm Central departure request before polling up to five announcements. Set enabled to false or remove the file to disable. The worker drops the active traffic cache after rejection or disablement. The public graph has no traffic field. This adapter has been exercised against a simulated HTTP service only.
