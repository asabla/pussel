# Install data and export a subject

GraphQL clients only need the API URL. Perform these steps on the host running Pussel or on an analysis machine that needs files. The [package manifest](../../Data/packages.json) lists the available canonical subjects, download sizes and SHA-256 digests.

## Choose a profile

The default `docker compose up --build` installs the complete release. Use this profile for existing applications and the full example suite. The first import takes several minutes. Leave room for PostgreSQL, its indexes and transaction log in addition to the download.

For a smaller installation, set the same selection on each start. For example, put the following line in the project's `.env` file.

```sh
PUSSEL_SUBJECTS=water,energy
```

Run `docker compose up --build`. Use `minimal` for catalogue and discovery only, or `all` to restore full coverage. The choice controls national observations and sites. The API still exposes the complete schema, concept map, labels, selectors, years and source links. Coverage and portal links describe the reviewed release. A reading from an omitted subject raises `SUBJECT_NOT_INSTALLED` and follows normal GraphQL null propagation. Raw axis filters search installed observations. Select packages by canonical concept owner even when a historical field path is in another subject.

Check the active packages with `docker compose exec worker dotnet Pussel.dll data status`. For a profile change on a running installation, stop the API and worker, edit the selection, then run `docker compose up --build --force-recreate`. The named database volume persists. Reusing the same version skips previously imported packages.

## Prepare an offline installation

From a source checkout with .NET 10, download a profile on a connected machine.

```sh
export PUSSEL_DATA_DIR="$PWD/state/cache"
dotnet run -- data fetch water energy
```

Copy the cache, preserving the release directory, to the offline host with the matching build and a local PostgreSQL database. For a published application use `dotnet Pussel.dll` in place of `dotnet run --`.

```sh
export PUSSEL_DATA_DIR="$PWD/state/cache"
export PUSSEL_OFFLINE=1
export PUSSEL_SUBJECTS=water,energy
dotnet run --no-build -- data sync
dotnet run --no-build -- serve
```

The offline switch prevents package and compiler downloads. Leave the live provider worker stopped for a fully disconnected deployment. Compose uses a named cache volume. To prefill it from a connected host, run `docker compose run --rm --no-deps data data fetch water energy` before setting `PUSSEL_OFFLINE=1`. The Docker images must also be available locally.

## Update or roll back

1. Deploy the reviewed manifest alongside a matching model and schema. Stop workers using older manifests. Back up PostgreSQL before upgrading.
2. Run `dotnet run -- data update` to retain the current selection, or `data sync` to use the configured profile. Only missing digests are imported. An invalid archive or interrupted transaction leaves the previous selection active.
3. Check `data status`, restart the API and start the matching worker. A running API pins one set of package IDs until restart. A failed import should be investigated before restarting the API with a new manifest.
4. To roll back, restore the previous application, manifest and selection, run `data sync` and restart. Keep the corresponding release available. Deactivating a package retains its database rows for existing readers and rollback.

## Reclaim space after an upgrade

After confirming the new release, retire **all** readers and workers that reference older packages. Back up the database. Run `dotnet run -- data prune --retired` against the intended database to delete inactive packages, including subjects removed from the profile. This is an explicit maintenance operation. Running it while an old API instance is serving queries can break those queries. PostgreSQL can reuse the freed space internally. The operation leaves cached archives alone. Remove obsolete release directories from the cache only when they are no longer needed for offline recovery.

## Export Parquet without a running API

Install Python 3.11 or later and PyArrow in a virtual environment. From the repository root, use a local cache prepared with the same manifest.

```sh
python3 -m pip install pyarrow==22.0.0
export PUSSEL_DATA_DIR="$PWD/state/cache"
dotnet run -- data fetch water environment
python3 tools/parquet.py water water.parquet
python3 tools/parquet.py environment sites.parquet --measure monitoringSites --geo
```

Use `--cache` to override the cache directory. Each annual row has a series ID, measure field, classification map, year, value, flag, sample count, unit and publication credit. The export preserves publisher markers and null values. It includes published rows only. GraphQL can also fill gaps across a requested year range. Both formats carry the manifest revision and schema and model digests in file metadata.

The second command produces GeoParquet point features in longitude, latitude order (OGC CRS84). A site can appear under multiple programmes. Use the series and site IDs together and keep the snapshot date. The export works without a database or spatial extension.

## Enable spatial indexes

Use a fresh Compose installation or a different project name with the original stack stopped.

```sh
docker compose -p pussel-map -f compose.yaml -f compose.spatial.yaml up --build
```

The override uses PostGIS 3.5 with PostgreSQL 17 and a separate volume. It does not migrate an existing PostgreSQL volume. For an existing installation with PostGIS available, run `dotnet run -- data spatial` as a role allowed to enable the extension, then restart the API. The same [map query](../../examples/MonitoringSites.graphql) runs on plain PostgreSQL using coordinate ranges. Both paths include points on the boundary.
