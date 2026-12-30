"""Keep national case counts separate from the food-chain monitoring denominator."""

import csv
from io import StringIO

from annual_public import cell


def campylobacter(raw):
    rows = csv.DictReader(StringIO(raw.decode("utf-8-sig")), delimiter=";")
    years = set()
    for row in rows:
        activity = row["Surveillance Activity"]
        if not activity.startswith("campy_sweden_people_"):
            continue
        year = int(row["Year"])
        total = int(row["Total cases"])
        domestic = int(row["Domestic cases"])
        imported = int(row["Imported cases"])
        if (
            activity != f"campy_sweden_people_{year}"
            or year in years
            or min(domestic, imported) < 0
            or total != domestic + imported
        ):
            raise ValueError("Inconsistent national case counts")
        years.add(year)
        for origin, count in (
            ("All", total),
            ("Domestic", domestic),
            ("Imported", imported),
        ):
            yield cell(dict(Origin=origin), year, "cases", count)
    if not years:
        raise ValueError("Missing human case reports")
