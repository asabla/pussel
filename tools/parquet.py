"""Export a verified Pussel subject for columnar or geospatial analysis."""

import argparse
import gzip
import json
import os
import struct
import tempfile
from pathlib import Path

import pyarrow as pa
import pyarrow.parquet as pq
from packages import ROOT, digest


def checked(folder, package):
    path = folder / package["file"]
    if path.stat().st_size != package["bytes"] or digest(path) != package["sha256"]:
        raise ValueError(f"Unverified data package {path}")
    return gzip.open(path, "rb")


def schema(manifest, geo):
    fields = [
        ("subject", pa.string()),
        ("measure", pa.string()),
        ("series_id", pa.string()),
        ("label", pa.string()),
        ("unit", pa.string()),
        ("categories", pa.map_(pa.string(), pa.string())),
        ("source_id", pa.string()),
        ("publisher", pa.string()),
        ("url", pa.string()),
        ("licence", pa.string()),
    ]
    metadata = {
        k: manifest[k] for k in ("release", "revision", "version", "model", "schema")
    }
    if geo:
        fields.extend(
            [
                ("snapshot", pa.string()),
                ("site_id", pa.string()),
                ("site_name", pa.string()),
                ("geometry", pa.binary()),
            ]
        )
        # GeoParquet defaults to OGC:CRS84 (longitude first) when crs is omitted.
        metadata["geo"] = json.dumps(
            dict(
                version="1.0.0",
                primary_column="geometry",
                columns=dict(geometry=dict(encoding="WKB", geometry_types=["Point"])),
            )
        )
    else:
        fields.extend(
            [
                ("year", pa.int32()),
                ("value", pa.float64()),
                ("flag", pa.string()),
                ("samples", pa.int32()),
            ]
        )
    return pa.schema(fields, metadata=metadata)


def records(row, observations, dimensions, sources, geo):
    item = row["item"]
    categories = dict(zip(dimensions, item["values"], strict=True)) if item else {}
    common = dict(
        subject=row["owner"],
        measure=row["field"],
        series_id=row["id"],
        label=row["label"],
        unit=item["unit"] if item else row["unit"],
        categories=categories,
    )
    source = sources[row["sourceId"]]
    if geo:
        for site in observations.get("locations", []):
            yield dict(
                **common,
                **attribution(source),
                snapshot=row["snapshot"],
                site_id=site["id"],
                site_name=site.get("name"),
                geometry=struct.pack(
                    "<BIdd", 1, 1, site["longitude"], site["latitude"]
                ),
            )
        return
    for point in observations["points"]:
        origin = sources[point["publication"]] if point.get("publication") else source
        yield dict(
            **common,
            **attribution(origin, point["year"]),
            year=point["year"],
            value=point["value"],
            flag=point.get("flag"),
            samples=point.get("samples"),
        )


def attribution(source, year=None):
    url = next(
        (p["url"] for p in source.get("parts", []) if p["year"] == str(year)),
        source["url"],
    )
    return dict(
        source_id=source["id"],
        publisher=source["publisher"],
        url=url,
        licence=source["licence"],
    )


def select(manifest, folder, subject, measure, geo):
    package = manifest["subjects"][subject]
    with (
        checked(folder, manifest["catalogue"]) as catalogue,
        checked(folder, package) as values,
    ):
        header = json.loads(next(catalogue))
        dimensions = {
            g["field"]: g["dimensions"]
            for t in header["metadata"]["topics"]
            for g in t["groups"]
        }
        sources = {s["id"]: s for s in header["release"]["sources"]}
        rows = (json.loads(line) for line in catalogue)
        owned = (row for row in rows if row["owner"] == subject)
        for row, line in zip(owned, values, strict=True):
            data = json.loads(line)
            if row["id"] != data["id"]:
                raise ValueError("Mismatched series")
            if measure is None or row["field"] == measure:
                yield from records(row, data, dimensions[row["field"]], sources, geo)


def export(manifest, cache, subject, output, measure=None, geo=False):
    folder = cache / manifest["release"]
    layout = schema(manifest, geo)
    with tempfile.TemporaryDirectory(dir=output.parent) as tmp:
        staged = Path(tmp) / "export.parquet"
        with pq.ParquetWriter(staged, layout, compression="zstd") as writer:
            block = []
            count = 0
            for record in select(manifest, folder, subject, measure, geo):
                block.append(record)
                count += 1
                if len(block) == 32768:
                    writer.write_table(pa.Table.from_pylist(block, schema=layout))
                    block.clear()
            if block:
                writer.write_table(pa.Table.from_pylist(block, schema=layout))
            if count == 0:
                raise ValueError("No matching records")
        staged.replace(output)
    return count


if __name__ == "__main__":
    manifest = json.loads((ROOT / "Data/packages.json").read_text())
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("subject", choices=manifest["subjects"])
    parser.add_argument("output", type=Path)
    parser.add_argument(
        "--cache",
        type=Path,
        default=os.getenv("PUSSEL_DATA_DIR", Path.home() / ".local/share/pussel"),
    )
    parser.add_argument("--measure")
    parser.add_argument(
        "--geo", action="store_true", help="Export mapped sites as GeoParquet"
    )
    print(export(manifest, **vars(parser.parse_args())), "rows")
