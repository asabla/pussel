# Integrate a dataset or rebuild the snapshot

Use a source checkout, Python 3.11 or later and the [development setup](develop.md). Keep the raw cache outside the repository. The public projection omits contacts, free-text descriptions and links with detected credentials.

## Decide whether the question needs a new field

1. Search for the question in `discover`. Check the [domain model](../explanation/domain-model.md), definition, geography, population, unit, period and original publisher.
2. For equivalent evidence, keep the public field and add the reviewed target, publication origin and policy to `tools/bindings/evidence.json`. Check revisions and access rights. Pussel currently accepts only public observed data.
3. For a new measure, choose the canonical owner first. Maintain concept relationships, paths and membership in `Data/domain-model.json`. Each measure belongs to one concept. Different definitions, such as harmonised and national unemployment, need distinct measures.
4. Edit `schema.graphql` for public changes. Preserve existing operations and the previous contract in `tests/approved-*.graphql`. Keep labels and search terms in `tools/concepts.txt` and `tools/headlines.txt`. Add named selections by public path in `tools/named.json`.

## Bind a publication

Check the portal record, distribution, attribution and licence. Pin the publisher, request and dimensions in `tools/sources.json`. For a new host, update the allowlist in `tools/release.py`. Validate scope, dates, suppressed values and units before publishing a reading.

Keep provider identifiers in the import plans and private bindings. Map inputs to measures in `tools/bindings/concepts.json` and classifications in `tools/bindings/classifications.json`. Use `tools/bindings/labels.json` for names keyed by input, axis and code. Map direct fields in `tools/bindings/headlines.json`. Check that every combination has a unique selector. For typed annual facts, bind the expected unit in `Domains/Facts.cs` and register the field in `Graph.cs`.

Add a raw observation check in `tests/check_sources.py`, an example under `examples/` and an HTTP regression test under `tests/`. Check discovery in both English and Swedish.

## Add a dated register

After defining the measure, dimensions and units, confirm the portal distribution and licence. Bind the input with `layout.snapshot` and add a reader in `tools/registers.py`. Use the capture date for the snapshot and document the period covered by any counts. Reject duplicate keys within their reporting area. Test the reader with `tests/test_registers.py` and reconcile the released observations independently in `tests/check_sources.py`.

## Add a monitoring programme

Confirm that the catalogue links both the feature service and the programme filter. Use the reviewed projection in `tools/monitoring.py`. Check the returned CRS, date, matched count, public status and unique site IDs. Omit records with no position from the mapped total and report the exclusion count. Keep the programme name in the canonical classification. The source binding owns the service filter.

## Build and verify the snapshot

Use a **new** directory for an online import. This downloads the complete DIGG export and every reviewed request. The importer rejects redirects, oversized payloads, unexpected dimensions, missing linked records and major losses of coverage.

```sh
python3 tools/release.py ../new-inputs --output ../candidate.json.gz
```

For an existing cache, add `--offline YYYY-MM-DD` with the original retrieval date. Review scope, labels, terms, units, quality flags and counts before replacing `Data/national.json.gz`. Update coverage assertions in the tests. Keep both generated archives out of Git.

```sh
python3 tests/check_sources.py ../new-inputs
python3 tools/semantics.py
```

### Append independent inputs to a pinned catalogue

For independent additions to a pinned snapshot, save the previous `tools/sources.json` before editing the plans. Restore the pinned panel in a clean checkout. Place the new raw inputs in a separate directory under their plan keys. Supply their actual UTC capture date. Group inputs captured on the same day in each run. The date must be on or after the catalogue date.

```sh
python3 tools/restore.py
python3 tools/extend.py ../previous-sources.json ../additions YYYY-MM-DD
python3 tests/check_sources.py ../additions --since ../previous-sources.json
python3 tools/semantics.py
```

The append step replaces the local compiler panel after checking the previous revision, plan definitions, date and series identities. Use a full rebuild for changed plans or linked continuations. The catalogue retains its original retrieval date. Check each observation’s `source.retrieved` for the date of the new input. The `--since` check verifies each new observation against its raw input. Omit that option and use a complete cache to audit the full panel.

### Publish a versioned snapshot

Review the vocabulary, then generate the catalogue, per-subject archives and pin file. Choose a new immutable release tag and an empty output directory.

```sh
tag=data-YYYY-MM-DD.N
python3 tools/packages.py "../cache/$tag" --release "$tag"
cp "../cache/$tag/packages.json" Data/packages.json
export PUSSEL_DATA_DIR="$(cd ../cache && pwd)"
```

Check the manifest diff for ownership, coverage and changed digests. The compiler assigns data to the concept owner and keeps equivalent evidence with the primary measure. It preserves the original public paths and stable series order. Update the contract checksum in `tests/Pilot.cs` only for an intentional schema change. Run `mise run package` to test and publish. The architecture tests verify that adding a new category or equivalent publication leaves the schema intact.

After review, create a draft GitHub release with the new tag. Attach `packages.json`, `Data/national.json.gz` and `Data/semantics.json.gz`. The last two are compiler inputs for independent checks. Run **Publish reviewed data** on main with the draft tag to rebuild the archives and publish only on a byte-for-byte manifest match. For a change that also requires new compiler code or schema, build with the target checkout, upload the verified archives directly to the draft and publish the data before pushing its pin. Commit the manifest alongside the matching application files.

Restart the API with the new release. Run the following checks against that process.

```sh
python3 tests/check_facts.py http://127.0.0.1:3000/graphql
python3 tests/check_national_api.py http://127.0.0.1:3000/graphql
python3 tests/check_discovery.py http://127.0.0.1:3000/graphql
```

The discovery check searches each measure by name and by an alias under its canonical subject. It also reuses every returned selector in a comparison and reconciles the results against the pinned observations.

## Export for analysis

Use [Parquet or GeoParquet](data.md#export-parquet-without-a-running-api) for individual subjects. For the complete CSV export, run `python3 tools/restore.py` once, then `python3 tools/export.py ../Pussel-analysis.zip` from the source checkout. Cached compiler inputs are verified locally.

Use `living-conditions.csv` for the long-running living conditions surveys. To reproduce [LivingConditionsHistory](../../examples/LivingConditionsHistory.graphql), filter `path` to `sweden.health.healthSurveyHistory` and choose the indicator `Smoke daily`, age `16+ years` and sex `All` in `categories`. Read `share_pct` with `margin_pp`. Multiply both `people_thousands` and `margin_thousands` by 1,000 for person counts. Join `sourceId` to `sources.csv` for wave dates.

Use `digital-participation.csv` for internet use, digital skills and online shopping. Filter the population, sex, question and year together. The `people` and `margin_people` columns count individuals. Pair `share_pct` with `margin_pp`.

Use `participation.csv` to analyse living conditions and disability at work. Filter by `path` and inspect the population labels in `categories`. Pair `share_pct` with `margin_pp` and `people_thousands` with `margin_thousands`. Leave empty values missing.

Open `sites.geojson` in a GIS. Each feature has a WGS 84 point and a `seriesId` that joins to `id` in `series.csv`. Use the `snapshot` property for the register date. Filter `path` to `sweden.environment.recyclingNetwork` for recycling stations. Preserve the full feature ID, including leading zeroes and the local code.

Open `school-health.csv` to compare survey waves for pupils aged 11, 13 and 15. Select a `path`, then one `breakdown` before filtering by `group` and `sex`. For weight status, also select a `category`. Each row shows the school year ending in `year`. The confidence limits are percentages. Blank cells mean the statistic is unavailable. Use `sourceId` to check the published period in `sources.csv`.

Open `adult-environment.csv` for the adult survey by group. Match the path, categories, breakdown, group, sex and year before comparing estimates. Blank response counts or confidence limits indicate unpublished values.

Open `environmental-health.csv` for the adult environmental health survey. Filter by `path`, then use `categories`, `age`, `sex` and `year` to select a population and response. Each row aligns the estimate and confidence limits in percent with the response count. Empty cells indicate missing values. Use `sourceId` to find the question wording and eligibility notes in `sources.csv`.

Open `occupation-profiles.csv` to compare 400 occupational profiles with mean monthly salaries in SEK for 2023–2025. The `snapshotYear` applies only to counts of linked skills, titles and international groups. Use the four ID columns to join `series.csv` and follow each source separately. Keep blank pay cells missing.

Open `child-environment.csv` to compare survey waves. Choose one `path`, `category`, `breakdown`, `group` and `sex`. Each row pairs the percentage with the published lower and upper confidence limits for that wave.

Open `survey-intervals.csv` to compare work environment, traffic noise, indoor heat, other environmental exposures and living habits. Filter by `path` and the complete `categories` value before comparing years. The estimate and both confidence limits are percentages. The response count belongs to that same group. Keep blank cells missing.

Start with `sweden.csv` for 719 selected series aligned by year. The file `health-survey.csv` places estimates, bounds and response counts alongside each other for each survey population. Use `series.csv` to look up subjects, concepts, measures, GraphQL paths and labels for every series. Join `observations.csv` by series ID. Use the observation’s publication when present, otherwise the series’ source ID, to look up credits in `sources.csv`.
