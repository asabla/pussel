"""Count public framework agreements and qualification records at capture time."""

import csv
import json
from collections import Counter, defaultdict
from datetime import date
from io import StringIO
from itertools import product
from uuid import UUID

COLUMNS = [
    "Avtalsnummer",
    "Leverantör",
    "Organisationsnummer",
    "Ramavtalsområde",
    "Delområde",
    "Giltig från",
    "Giltig till",
    "Max förl. till",
]
FACETS = {
    "status": "status",
    "nivaseqf": "niva_seqf",
    "kvalifikationstypNamn": "kvalifikationstyp_namn",
}


def agreement_index(raw, captured):
    # Supplier names can contain unescaped quotes. Use the organisation number for identity.
    rows = csv.reader(StringIO(raw.decode("utf-8-sig")))
    heading = f"Giltiga ramavtal {captured.isoformat()}"
    if next(rows, []) != [heading] * len(COLUMNS) or next(rows, []) != COLUMNS:
        raise ValueError("Unexpected agreement date or columns")

    numbers = defaultdict(set)
    suppliers = defaultdict(set)
    for row in rows:
        number, _, supplier, area, _, start, end, _ = map(str.strip, row)
        if not number or not supplier or not area or area == "All":
            raise ValueError("Missing or reserved agreement identifier")
        if not date.fromisoformat(start) <= captured <= date.fromisoformat(end):
            raise ValueError("Agreement outside its validity interval")

        # Subareas repeat identifiers. Some agreements span multiple areas.
        for scope in (area, "All"):
            numbers[scope].add(number)
            suppliers[scope].add(supplier)

    if not numbers:
        raise ValueError("Empty agreement register")
    return numbers, suppliers


def agreements(raw, captured):
    numbers, suppliers = agreement_index(raw, captured)
    for area in sorted(numbers):
        yield (
            dict(Area=area, Statistic="Agreement numbers"),
            "agreements",
            len(numbers[area]),
        )
        yield (
            dict(Area=area, Statistic="Supplier organisations"),
            "organisations",
            len(suppliers[area]),
        )


def qualification_index(data):
    rows = data["kvalifikationer"]
    if (
        not rows
        or len(rows) != data["total_items"]
        or data["page"] != 1
        or data["total_pages"] != 1
    ):
        raise ValueError("Incomplete qualification register")
    if len({UUID(row["id"]) for row in rows}) != len(rows):
        raise ValueError("Duplicate qualification identifier")

    # A total alone cannot detect an incorrect breakdown in a paged response.
    for facet, field in FACETS.items():
        (published,) = data["facets"][facet]
        counts = {option["value"]: int(option["count"]) for option in published["data"]}
        actual = Counter(str(row[field]) for row in rows)
        if actual != Counter(counts) or not actual.keys() <= counts.keys():
            raise ValueError("Qualification totals disagree with the register")
        if "" in counts or "All" in counts or "None" in counts:
            raise ValueError("Invalid qualification category")
        yield sorted(counts)


def qualifications(raw):
    data = json.loads(raw)
    states, levels, types = qualification_index(data)
    totals = Counter()
    for row in data["kvalifikationer"]:
        choices = [(str(row[field]), "All") for field in FACETS.values()]
        totals.update(product(*choices))

    for state, level, kind in product(
        ["All", *states], ["All", *levels], ["All", *types]
    ):
        categories = dict(Status=state, Level=level, Type=kind)
        yield categories, "qualifications", totals[state, level, kind]
