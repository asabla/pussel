"""Summarise complete years of approved daily discharge at a gauging station."""

import csv
from calendar import isleap
from collections import defaultdict
from datetime import date
from decimal import Decimal

ROOT = "https://opendata-download-hydroobs.smhi.se/api/version"


def archive_link(station, url, linked):
    catalogue = f"{ROOT}/latest/parameter/1.json"
    archive = (
        f"{ROOT}/1.0/parameter/1/station/{station}/period/corrected-archive/data.csv"
    )
    return station.isdecimal() and catalogue in linked and url == archive


def daily_readings(raw, layout):
    rows = csv.reader(raw.decode("utf-8-sig").splitlines(), delimiter=";")
    next(rows)
    name, number, *_ = next(rows)
    if number != layout["station"] or name != layout["name"]:
        raise ValueError("Unexpected discharge station")

    next(rows)
    next(rows)
    if next(rows)[:2] != ["Vattenföring (Dygn)", "m³/s"]:
        raise ValueError("Unexpected discharge measurement")
    next(rows)
    if next(rows)[:3] != [
        "Datum (svensk sommartid)",
        "Vattenföring (Dygn)",
        "Kvalitet",
    ]:
        raise ValueError("Unexpected discharge columns")

    years = defaultdict(dict)
    for row in rows:
        if not row:
            continue
        day = date.fromisoformat(row[0])
        value = Decimal(row[1])
        quality = row[2]
        if not value.is_finite() or quality not in ("G", "Y", "O"):
            raise ValueError("Invalid daily discharge or quality code")
        if day in years[day.year]:
            raise ValueError("Duplicate discharge date")
        # A signed flow can reverse direction. Zero is also a valid observation.
        years[day.year][day] = value if quality == "G" else None
    return years


def discharge(raw, layout):
    station = ("Station", layout["station"], layout["name"].title())
    for year, days in sorted(daily_readings(raw, layout).items()):
        # Missing or provisional days can change both extremes and the annual mean.
        values = days.values()
        if len(days) != 365 + isleap(year) or None in values:
            continue
        statistics = [
            ("mean", "Mean", sum(values) / len(days)),
            ("min", "Lowest daily mean", min(values)),
            ("max", "Highest daily mean", max(values)),
        ]
        for code, label, value in statistics:
            axes = (station, ("Statistic", code, label))
            yield axes, "m³/s", year, float(value), None
