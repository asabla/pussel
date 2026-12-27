"""Cross-check a local Pussel instance against its bundled SCB and Kolada snapshots.

Run with Python 3.10+ while the local server is listening on port 3000.
A newer release from a live refresh can legitimately differ from the bundle.
"""

import json
import sys
import urllib.request
from collections import defaultdict
from itertools import product
from pathlib import Path

DATA = Path(__file__).resolve().parents[1] / "Data"
POPULATION = ["population", "children", "adults", "seniors"]
MOVEMENTS = {
    "110": "growth",
    "115": "births",
    "130": "deaths",
    "135": "naturalChange",
    "140": "inMigration",
    "150": "outMigration",
    "175": "immigration",
    "220": "emigration",
    "230": "netMigration",
    "260": "netInternationalMigration",
    "270": "adjustment",
}
TAXES = {"N00900": "total", "N00901": "municipal", "N00902": "regional"}


def reference_data():
    rows = defaultdict(dict)
    for path in DATA.glob("TAB*.json"):
        table = json.loads(path.read_bytes())
        axes = []
        for name in table["id"]:
            codes = table["dimension"][name]["category"]["index"]
            axes.append(sorted(codes, key=codes.get))

        for fields, count in zip(product(*axes), table["value"], strict=True):
            code, year = fields[0], int(fields[-1])
            if len(code) != 4 or (code == "0330" and year < 2003):
                continue
            row = rows[code, year]
            if "Forandringar" in table["id"]:
                row[MOVEMENTS[fields[1]]] = count
            elif year == 2025:
                row[POPULATION[["TotSA", "0-17", "18-64", "65+"].index(fields[1])]] = (
                    count
                )
            elif code == "0380" and year == 2002:
                # The published count uses Uppsala's post-split boundary.
                continue
            elif fields[1] == "tot":
                row["population"] = count
            else:
                age = int(fields[1].strip("+"))
                group = (
                    "children" if age <= 17 else "seniors" if age >= 65 else "adults"
                )
                row[group] = row.get(group, 0) + count

    for path in DATA.glob("Kolada-*.json"):
        for cell in json.loads(path.read_bytes())["values"]:
            row = rows[cell["municipality"], cell["period"]]
            row[TAXES[cell["kpi"]]] = cell["values"][0]["value"]
    return rows


QUERY = """
query Audit($cursor: String) {
  municipalities(on: "2026-01-01", first: 20, after: $cursor) {
    edges {
      node {
        profile(on: "2026-01-01") { code }
        annualStatistics(fromYear: 1999, toYear: 2026) {
          year
          population { count }
          children: population(group: AGE_0_17) { count }
          adults: population(group: AGE_18_64) { count }
          seniors: population(group: AGE_65_PLUS) { count }
          populationChange { METRICS }
          taxRates { total municipal regional }
        }
      }
    }
    pageInfo { endCursor hasNextPage }
  }
}
""".replace("METRICS", " ".join(MOVEMENTS.values()))


def audit(port):
    expected = reference_data()
    opener = urllib.request.build_opener(urllib.request.ProxyHandler({}))
    cursor = None
    seen = set()
    compared = 0
    while True:
        body = {"query": QUERY, "variables": {"cursor": cursor}}
        request = urllib.request.Request(
            f"http://127.0.0.1:{port}/graphql",
            data=json.dumps(body).encode(),
            headers={"Content-Type": "application/json"},
        )
        with opener.open(request, timeout=25) as response:
            result = json.load(response)
        if result.get("errors"):
            raise ValueError(result["errors"][0])
        page = result["data"]["municipalities"]
        for edge in page["edges"]:
            node = edge["node"]
            code = node["profile"]["code"]
            if code in seen:
                raise ValueError(f"Duplicate municipality {code}")
            seen.add(code)
            years = node["annualStatistics"]
            for row, year in zip(years, range(1999, 2027), strict=True):
                if row["year"] != year:
                    raise ValueError(f"Unexpected year for {code}")
                actual = {name: row[name]["count"] for name in POPULATION}
                actual.update(row["populationChange"] or {})
                actual.update(row["taxRates"] or {})
                for key in [*POPULATION, *MOVEMENTS.values(), *TAXES.values()]:
                    value = expected[code, year].get(key)
                    if actual.get(key) != value:
                        raise ValueError(
                            f"{code} {year} {key} expected {value}, got {actual.get(key)}"
                        )
                    compared += 1
        if not page["pageInfo"]["hasNextPage"]:
            break
        cursor = page["pageInfo"]["endCursor"]

    registry = json.loads((DATA / "identities.json").read_bytes())
    if seen != {code for code in registry if len(code) == 4}:
        raise ValueError("Unexpected municipality coverage")
    print(
        f"Verified {len(seen)} municipalities and {compared:,} cells, including known gaps."
    )


if __name__ == "__main__":
    audit(int(sys.argv[1]) if len(sys.argv) > 1 else 3000)
