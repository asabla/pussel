"""Publish deterministic catalogue and subject archives from a reconciled build."""

import argparse
import gzip
import hashlib
import json
from collections import Counter
from contextlib import ExitStack
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def digest(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def encode(row):
    return json.dumps(
        row, ensure_ascii=False, separators=(",", ":"), allow_nan=False
    ).encode()


def read_panel(path):
    # The compiler emits the series array last. Keep only the metadata and
    # a bounded input buffer while decoding the observation panel.
    with gzip.open(path, "rt", encoding="utf-8") as stream:
        delimiter = ',"series":['
        text = ""
        while delimiter not in text:
            more = stream.read(4 << 20)
            if not more:
                raise ValueError("Missing series array")
            text += more
        header, text = text.split(delimiter, 1)
        yield json.loads(header + "}")
        decoder = json.JSONDecoder()
        start = 0
        while True:
            if text.startswith("]}", start):
                if text[start:] != "]}" or stream.read(1):
                    raise ValueError("Trailing panel data")
                return
            try:
                row, end = decoder.raw_decode(text, start)
                if end == len(text):
                    raise ValueError("Need next separator")
            except ValueError:
                more = stream.read(1 << 20)
                if not more or len(text) - start > 64 << 20:
                    raise
                text = text[start:] + more
                start = 0
                continue
            yield row
            start = end + int(text[end] == ",")


def check_measure_paths(model):
    # Several concepts may point to a shared annual view. A measure needs
    # its own field because GraphQL cannot overload it with a year argument.
    paths = Counter(path for concept in model for path in concept["paths"])
    for concept in model:
        for field in concept["measures"]:
            path = f"sweden.{concept['owner']}.{field}"
            if paths[path] > 1:
                raise ValueError(f"Measure conflicts with another path: {path}")


def partition(metadata, model):
    # Ownership follows the public concept even where a field also has
    # a historical path in another subject.
    owners = {key: c["owner"] for c in model for key in c["measures"]}
    assignments = {}
    for topic in metadata["topics"]:
        for group in topic["groups"]:
            field = group["field"]
            owner = group["owner"] = owners[field]
            items = group.pop("items")
            group["count"] = len(items)
            for position, item in enumerate(items):
                key = item.pop("id")
                if key in assignments:
                    raise ValueError("Series assigned twice: " + key)
                assignments[key] = (owner, field, position, item)
    shortcuts = json.loads((ROOT / "tools/bindings/headlines.json").read_text())
    for rule in metadata["evidence"]:
        target = assignments[shortcuts[rule["target"]]]
        for other in rule["alternatives"]:
            assignments.setdefault(other["series"], (*target[:2], -1, None))
    return assignments


def projection(row, assignment):
    owner, field, position, item = assignment
    years = [p["year"] for p in row["points"] if p["value"] is not None]
    if not years or len(set(years)) != len(years):
        raise ValueError("Missing or repeated annual observations")
    publications = sorted(
        {p["publication"] for p in row["points"] if p.get("publication")}
    )
    return dict(
        id=row["id"],
        sourceId=row["sourceId"],
        label=row["label"],
        unit=row["unit"],
        snapshot=row.get("snapshot"),
        years=years,
        publications=publications,
        owner=owner,
        field=field,
        position=position,
        item=item,
    )


class Archive:
    def __init__(self, stack, directory, name):
        self.path = directory / (name + ".jsonl.gz")
        self.output = stack.enter_context(
            gzip.GzipFile(
                filename="",
                fileobj=stack.enter_context(self.path.open("wb")),
                mode="wb",
                compresslevel=6,
                mtime=0,
            )
        )
        self.series = self.observations = 0

    def append(self, value, count):
        self.output.write(encode(value) + b"\n")
        self.series += 1
        self.observations += count

    def describe(self):
        return dict(
            file=self.path.name,
            bytes=self.path.stat().st_size,
            sha256=digest(self.path),
            series=self.series,
            observations=self.observations,
        )


def build(directory, release):
    directory.mkdir(parents=True, exist_ok=True)
    data = ROOT / "Data"
    panel = data / "national.json.gz"
    mapping = data / "semantics.json.gz"
    with gzip.open(mapping) as stream:
        metadata = json.load(stream)
    if metadata["revision"] != digest(panel):
        raise ValueError("Semantic index belongs to another panel")
    model = data / "domain-model.json"
    concepts = json.loads(model.read_text())
    check_measure_paths(concepts)
    assignments = partition(metadata, concepts)
    rows = read_panel(panel)
    header = next(rows)
    archives = {}
    with ExitStack() as stack:
        catalogue = Archive(stack, directory, "catalogue")
        catalogue.output.write(encode(dict(release=header, metadata=metadata)) + b"\n")
        for row in rows:
            summary = projection(row, assignments.pop(row["id"]))
            owner = summary["owner"]
            if owner not in archives:
                archives[owner] = Archive(stack, directory, owner)
            count = len(summary["years"])
            catalogue.append(summary, count)
            # Subject packages have no global offsets. Unrelated insertions
            # in other subjects therefore leave their checksums unchanged.
            archives[owner].append(
                {k: row[k] for k in ("id", "axes", "points", "locations") if k in row},
                count,
            )
    if assignments:
        raise ValueError("Missing observations for catalogue entries")
    manifest = dict(
        format=1,
        release=release,
        retrieved=header["retrieved"],
        model=digest(model),
        schema=digest(ROOT / "schema.graphql"),
        revision=metadata["revision"],
        version=digest(mapping),
        catalogue=catalogue.describe(),
        subjects={k: v.describe() for k, v in sorted(archives.items())},
    )
    (directory / "packages.json").write_text(json.dumps(manifest, indent=2) + "\n")
    print(
        len(archives),
        "subjects,",
        catalogue.series,
        "series,",
        catalogue.observations,
        "observations",
    )


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    parser.add_argument("--release", required=True, help="Immutable data release tag")
    args = parser.parse_args()
    build(args.directory, args.release)
