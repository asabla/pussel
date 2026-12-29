"""Verify every record and annual observation through paged GraphQL requests."""

import gzip
import json
import os
import sys
import urllib.request
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "tools"))
from packages import digest, read_panel

root = Path(__file__).resolve().parents[1]

url = sys.argv[1] if len(sys.argv) > 1 else "http://127.0.0.1:3000/graphql"
opener = urllib.request.build_opener(urllib.request.ProxyHandler({}))


def pages(field, fields):
    query = (
        "query($after:String){"
        + field
        + "(first:100,after:$after){totalCount edges{node{"
        + fields
        + "}} pageInfo{endCursor hasNextPage}}}"
    )
    cursor = None
    count = 0
    while True:
        body = json.dumps(dict(query=query, variables=dict(after=cursor))).encode()
        with opener.open(
            urllib.request.Request(url, body, {"Content-Type": "application/json"}),
            timeout=30,
        ) as r:
            result = json.load(r)
        assert not result.get("errors"), str(result)[:500]
        page = result["data"][field]
        for edge in page["edges"]:
            count += 1
            yield edge["node"]
        if not page["pageInfo"]["hasNextPage"]:
            assert count == page["totalCount"]
            break
        assert page["pageInfo"]["endCursor"] != cursor and count <= page["totalCount"]
        cursor = page["pageInfo"]["endCursor"]
    print(field, count, flush=True)


def field_lookup():
    # Prefer the compact catalogue header when cached. The independent panel
    # remains authoritative for every source record, axis and observation.
    manifest = json.loads((root / "Data/packages.json").read_text())
    cache = Path(os.getenv("PUSSEL_DATA_DIR", Path.home() / ".local/share/pussel"))
    package = manifest["catalogue"]
    path = cache / manifest["release"] / package["file"]
    if path.exists():
        assert digest(path) == package["sha256"]
        with gzip.open(path) as stream:
            metadata = json.loads(next(stream))["metadata"]
    else:
        with gzip.open(root / "Data/semantics.json.gz") as stream:
            metadata = json.load(stream)
    return {
        key: ("sweden." + topic["field"] + "." + group["field"], group["field"])
        for topic in metadata["topics"]
        for group in topic["groups"]
        for key in group["inputs"]
    }


groups = field_lookup()
concepts = {
    m: c["key"]
    for c in json.loads((root / "Data" / "domain-model.json").read_text())
    for m in c["measures"]
}
panel = root / "Data" / "national.json.gz"
rows = read_panel(panel)
data = next(rows)

linked = {}
for source in data["sources"]:
    if uri := source.get("portalUri"):
        path, field = groups[source["id"]]
        linked.setdefault(uri, {})[path] = concepts[field]
        for part in source.get("parts", []):
            linked.setdefault(part["portalUri"], {})[path] = concepts[field]
uris = {s["id"]: s.get("portalUri") for s in data["sources"]}
for row in rows:
    for pub in {p.get("publication") for p in row["points"]} - {None}:
        path, field = groups[row["sourceId"]]
        linked[uris[pub]][path] = concepts[field]
print("Checking", len(linked), "linked portal records and their concepts", flush=True)
records = {r["uri"]: r for r in data["records"]}
for r in pages(
    "portal",
    "uri title kind publisher services endpoints formats licences hasData measures{path} concepts{key} distributions { uri service downloads accessUrls }",
):
    expected = records.pop(r["uri"])
    paths = linked.pop(r["uri"], {})
    assert r.pop("hasData") == bool(paths)
    assert {m["path"] for m in r.pop("measures")} == set(paths)
    assert {c["key"] for c in r.pop("concepts")} == set(paths.values())
    for k in r:
        if k != "distributions":
            assert r[k] == expected[k]
    assert len(r["distributions"]) == len(expected["distributions"])
    for a, b in zip(r["distributions"], expected["distributions"]):
        assert all(a[k] == b[k] for k in a)
assert not records and not linked
series = read_panel(panel)
next(series)
checked = 0
for s in pages(
    "indicators",
    "id label unit source { id } axes { dimension code label } points { year value flag samples }",
):
    expected = next(series)
    assert s["id"] == expected["id"]
    assert s["source"]["id"] == expected["sourceId"]
    for k in ("label", "unit", "axes"):
        assert s[k] == expected[k]
    assert len(s["points"]) == len(expected["points"])
    for a, b in zip(s["points"], expected["points"]):
        assert all(a[k] == b.get(k) for k in a)
        checked += a["value"] is not None
assert next(series, None) is None
print("Verified", checked, "numeric values")
