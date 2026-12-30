"""Annual coverage of wildlife health monitoring in published workbooks."""

from collections import Counter
from datetime import date, timedelta

from annual_public import cell, sheet


def observation_year(row, layout):
    # Seals have a visit year. The other workbooks use Excel's 1900 calendar.
    value = int(row[layout["date"]])
    if layout.get("visitYear"):
        return value
    return (date(1899, 12, 30) + timedelta(days=value)).year


def records(raw, layout):
    rows = sheet(raw, 1)
    _, header = next(rows)
    if any(header.get(k) != v for k, v in layout["columns"].items()):
        raise ValueError("Unexpected wildlife survey columns")

    seen = set()
    counts = Counter()
    for _, row in rows:
        if identity := layout.get("identifier"):
            if not row.get(identity) or row[identity] in seen:
                raise ValueError("Missing or repeated sample identifier")
            seen.add(row[identity])
        species = (
            layout.get("singleSpecies") or layout["species"][row[layout["animal"]]]
        )
        year = observation_year(row, layout)
        if not layout["first"] <= year <= layout["last"]:
            raise ValueError("Unexpected survey year")
        # A sample can have several analyses. Count rows, never infer individuals.
        if year <= 2025:
            counts[species, year] += 1

    for (species, year), count in sorted(counts.items()):
        yield cell(dict(Species=species), year, "records", count)
