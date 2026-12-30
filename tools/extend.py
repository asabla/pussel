"""Append independent sources while preserving the original catalogue date."""

import argparse
import gzip
import json
import tempfile
from datetime import date
from pathlib import Path

import annual
from packages import ROOT, digest, encode, read_panel


def additions(current, previous):
    if any(current.get(key) != plan for key, plan in previous.items()):
        raise ValueError("Changed or removed plans need a full release build")
    delta = {key: plan for key, plan in current.items() if key not in previous}
    if not delta:
        raise ValueError("No new sources")
    return delta


def portal_links(sources):
    # A station archive can share a catalogue record with an earlier series.
    # Multi-file reports can also link records through individual parts.
    return {
        item["portalUri"]
        for source in sources
        for item in (source, *source.get("parts", []))
        if item.get("portalUri")
    }


def append(panel, cache, plans, captured, previous):
    rows = read_panel(panel)
    header = next(rows)
    if captured < date.fromisoformat(header["retrieved"]):
        raise ValueError("New inputs cannot predate the pinned catalogue")
    if {source["id"] for source in header["sources"]} != previous.keys():
        raise ValueError("Previous plan keys differ from the pinned panel")
    catalogue = {item["uri"]: item for item in header["records"]}
    extra = annual.build(cache, plans, catalogue, captured)
    if set(plans).intersection(source["id"] for source in header["sources"]):
        raise ValueError("Source already present")
    for source in extra["sources"]:
        source["retrieved"] = captured.isoformat()
    previous_links = portal_links(header["sources"])
    added_links = portal_links(extra["sources"]) - previous_links
    header["sources"].extend(extra["sources"])
    ids = {row["id"] for row in extra["series"]}
    # Keep memory bounded and finish checking the old panel before replacing it.
    with tempfile.TemporaryDirectory(dir=panel.parent) as tmp:
        target = Path(tmp) / panel.name
        with (
            target.open("wb") as stream,
            gzip.GzipFile(
                filename="", fileobj=stream, mode="wb", compresslevel=6, mtime=0
            ) as output,
        ):
            output.write(encode(header)[:-1] + b',"series":[')
            for index, row in enumerate(rows):
                if row["id"] in ids:
                    raise ValueError("Duplicate series in extension")
                if index:
                    output.write(b",")
                output.write(encode(row))
            output.write(b"," + encode(extra["series"])[1:] + b"}")
        target.replace(panel)
    print(len(extra["sources"]), "sources added,", len(ids), "series added")
    print(
        f"{len(added_links)} newly linked portal records, {len(previous_links) + len(added_links)} linked in total"
    )


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("previous", type=Path, help="Previous tools/sources.json")
    parser.add_argument("cache", type=Path, help="Reviewed raw additions")
    parser.add_argument("captured", type=date.fromisoformat)
    args = parser.parse_args()
    data = ROOT / "Data"
    panel = data / "national.json.gz"
    manifest = json.loads((data / "packages.json").read_text())
    if digest(panel) != manifest["revision"]:
        raise ValueError("Start from the pinned compiler input")
    current = json.loads((ROOT / "tools/sources.json").read_text())
    previous = json.loads(args.previous.read_text())
    append(panel, args.cache, additions(current, previous), args.captured, previous)
