# Runtime and deployment

## Imports

A GraphQL operation reads each requested snapshot once and makes zero outbound calls. All 19 imports have a pinned seed, so a fresh eligible installation supports all years offline. Upgrading an existing database leaves old snapshots intact and imports the new age and movement tables under separate keys. The new schema adds fields and types without changing any revision 3 identifier.

Each transfer has a 25-second deadline and a 512,000-byte response limit. The database reserves at most 20 PxWeb requests per 10 seconds across workers sharing that database. Each age request covers up to 95,472 cells. See [SCB's live configuration](https://statistikdatabasen.scb.se/api/v2/config). Kolada requests are sequential in batches of four years, each containing 3,480 observations. The worker checks every ten minutes and refreshes the default imports after seven days. The retry interval after a failed open-data refresh is 15 minutes. Snapshot age is measured from retrieval. An observation becomes stale after seven days and unavailable after 365. A rejected import leaves the prior active row intact.

## Deployment boundaries

- This pilot exposes public metadata and reviewed open data. Production user authentication, delegated tokens, organisation entitlements and a production secret manager are outside this build. Restricted selection is tested with synthetic identities. No protected provider data is exposed.
- The private catalogue accepts up to 32 MiB of local RDF/XML with explicit resource URIs. It retains dated inputs and checksums, titles, publishers, declared profiles, service URLs and direct DCAT links. It rejects missing references, lost publishers and changes over 25% in record count. It never follows catalogue URLs. Public Dataset objects are independently allowlisted. The separate portal projection reads the full flat RDF/XML export at release time. It does not implement general RDF reasoning.
- The executable handles both process roles. Federation, generated provider clients and a separate gateway are deferred. The public SDL includes additive fields and supports introspection so Nitro and GraphQL clients can discover the available queries. GraphQL depth, cost, request size, page size and per-operation limits are enabled.
- Both processes use a shared database role in this development configuration. The default password is for local use only. Set `PUSSEL_DB_PASSWORD` before first initialization to override it, or use `PUSSEL_DATABASE` for an existing PostgreSQL connection. Use a protected gateway, separate database roles and an approved network policy before exposing this beyond local development.
- Third-party notices are in `LICENSES/` or `publish/LICENSES/` in the runtime package. Nitro is embedded and its telemetry option is disabled. Its online service indicator can show Offline while local queries work.
