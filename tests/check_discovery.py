"""Check public field paths, every projected category and every numeric observation over GraphQL."""

import gzip
import json
import sys
import urllib.request
from pathlib import Path

root = Path(__file__).resolve().parents[1]
url = sys.argv[1] if len(sys.argv) > 1 else "http://127.0.0.1:3000/graphql"
opener = urllib.request.build_opener(urllib.request.ProxyHandler({}))


def fetch(query, **variables):
    body = json.dumps(dict(query=query, variables=variables)).encode()
    with opener.open(
        urllib.request.Request(url, body, {"Content-Type": "application/json"}),
        timeout=30,
    ) as r:
        result = json.load(r)
    assert "errors" not in result, str(result.get("errors"))[:450]
    return result["data"]


def matching_measures(owner, term):
    query = """
        query($subject: String!, $search: String!, $after: String) {
          discover(topic: $subject, search: $search, first: 100, after: $after) {
            edges { node { path concept { key owner { field } } } }
            pageInfo { hasNextPage endCursor }
          }
        }
    """
    after = None
    while True:
        page = fetch(query, subject=owner, search=term, after=after)["discover"]
        yield from (edge["node"] for edge in page["edges"])
        if not page["pageInfo"]["hasNextPage"]:
            return
        cursor = page["pageInfo"]["endCursor"]
        assert cursor and cursor != after
        after = cursor


def check_vocabulary(topics):
    model = json.loads((root / "Data" / "domain-model.json").read_text())
    concepts = {field: c for c in model for field in c["measures"]}
    for topic in topics:
        for group in topic["groups"]:
            field = group["field"]
            concept = concepts[field]
            owner = concept["owner"]
            path = f"sweden.{topic['field']}.{field}"
            # Confirm both the public name and a search synonym lead to the
            # canonical owner, even when other subjects also expose the concept.
            title = " ".join(group["name"].split()[:5])
            for term in (title, group["aliases"].split()[0]):
                matches = [
                    measure["concept"]
                    for measure in matching_measures(owner, term)
                    if measure["path"] == path
                ]
                expected = dict(key=concept["key"], owner=dict(field=owner))
                assert matches == [expected], (path, term, matches)


with gzip.open(root / "Data" / "national.json.gz") as f:
    original = {s["id"]: s for s in json.load(f)["series"]}
with gzip.open(root / "Data" / "semantics.json.gz") as f:
    topics = json.load(f)["topics"]
check_vocabulary(topics)
shortcuts = {
    h["id"]: "sweden." + t["field"] + "." + h["field"]
    for t in topics
    for h in t["headlines"]
}
groups = {}
cursor = None
while True:
    available = fetch(
        "query($after:String){discover(first:100,after:$after){totalCount edges{node{path seriesCount}} pageInfo{hasNextPage endCursor}}}",
        after=cursor,
    )["discover"]
    for edge in available["edges"]:
        node = edge["node"]
        assert node["path"] not in groups
        groups[node["path"]] = node["seriesCount"]
    if not available["pageInfo"]["hasNextPage"]:
        break
    cursor = available["pageInfo"]["endCursor"]
assert len(groups) == available["totalCount"]
seen = set()
checked = 0
selectors = set()
for t in topics:
    topic = t["field"]
    for h in t["headlines"]:
        field = h["field"]
        row = fetch("{sweden{" + topic + "{" + field + "{path latest{year value}}}}}")[
            "sweden"
        ][topic][field]
        latest = next(
            p for p in reversed(original[h["id"]]["points"]) if p["value"] is not None
        )
        assert row["latest"] == dict(year=latest["year"], value=latest["value"])
        assert row["path"] == shortcuts[h["id"]]
    for group in t["groups"]:
        field = group["field"]
        path = "sweden." + topic + "." + field
        index = {tuple(x["values"]): x for x in group["items"]}
        assert len(index) == len(group["items"]) == groups.pop(path)
        after = None
        query = (
            "query($after:String){sweden{"
            + topic
            + "{"
            + field
            + """{
            series(first:100,after:$after){
                pageInfo{endCursor hasNextPage}
                edges{node{topic measure selector unit path categories{dimension value}
                    observations{year value status flag samples}
                }}
            }
        }}}}"""
        )
        while True:
            page = fetch(query, after=after)["sweden"][topic][field]["series"]
            literals = [e["node"]["selector"] for e in page["edges"]]
            for start in range(0, len(literals), 20):
                batch = literals[start : start + 20]
                # Feed the exact GraphQL literals back as a client would, including enum choices.
                comparison = fetch(
                    "{sweden{compare(fromYear:2024,toYear:2024,series:["
                    + ",".join(batch)
                    + "]){columns{series{selector}}}}}"
                )["sweden"]["compare"]
                assert batch == [c["series"]["selector"] for c in comparison["columns"]]
                selectors.update(batch)
            for edge in page["edges"]:
                series = edge["node"]
                assert (
                    series["topic"] == t["name"] and series["measure"] == group["name"]
                )
                assert group["dimensions"] == [
                    a["dimension"] for a in series["categories"]
                ]
                spec = index.pop(tuple(a["value"] for a in series["categories"]))
                key = spec["id"]
                assert (
                    key not in seen
                    and series["unit"] == spec["unit"]
                    and series["path"] == shortcuts.get(key)
                )
                seen.add(key)
                points = {p["year"]: p for p in original[key]["points"]}
                years = [y for y, p in points.items() if p["value"] is not None]
                assert [p["year"] for p in series["observations"]] == list(
                    range(min(years), max(years) + 1)
                )
                for cell in series["observations"]:
                    expected = points.get(cell["year"], {})
                    assert all(
                        cell[k] == expected.get(k) for k in ("value", "flag", "samples")
                    ), (key, cell)
                    assert cell["status"] == (
                        "NO_OBSERVATION" if cell["value"] is None else "AVAILABLE"
                    )
                    checked += cell["value"] is not None
            if not page["pageInfo"]["hasNextPage"]:
                break
            after = page["pageInfo"]["endCursor"]
        assert not index
    print(topic, len(seen), checked, flush=True)
assert not groups and seen == original.keys() and len(selectors) == len(seen)
print(
    "Verified",
    len(shortcuts),
    "shortcuts,",
    available["totalCount"],
    "groups,",
    len(seen),
    "series and selectors,",
    checked,
    "observations",
)
