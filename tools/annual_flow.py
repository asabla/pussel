"""Read monthly station means and summarise complete years of approved daily readings."""

import csv
from calendar import isleap
from collections import defaultdict
from datetime import date
from decimal import Decimal

ROOT = "https://opendata-download-hydroobs.smhi.se/api/version"


def archive_link(station, url, linked, parameter="1"):
    if parameter not in ("1", "3", "10") or not station.isdecimal():
        return False
    catalogue = f"{ROOT}/latest/parameter/{parameter}.json"
    archive = f"{ROOT}/1.0/parameter/{parameter}/station/{station}/period/corrected-archive/data.csv"
    return catalogue in linked and url == archive


def station_rows(raw, layout, period, column):
    rows = csv.reader(raw.decode("utf-8-sig").splitlines(), delimiter=";")
    next(rows)
    name, number, *_ = next(rows)
    if number != layout["station"] or name != layout["name"]:
        raise ValueError("Unexpected hydrological station")

    if layout.get("parameter") == "3":
        measurement, unit = "Vattenstånd", "cm"
    else:
        measurement, unit = f"Vattenföring ({period})", "m³/s"
    next(rows)
    next(rows)
    if next(rows)[:2] != [measurement, unit]:
        raise ValueError("Unexpected hydrological measurement")
    next(rows)
    if next(rows)[:3] != [column, measurement, "Kvalitet"]:
        raise ValueError("Unexpected hydrological columns")
    return rows


def monthly_means(raw, layout, station):
    # The gauge publishes each month independently. A provisional month
    # leaves a gap without invalidating the rest of the calendar year.
    seen = set()
    for row in station_rows(raw, layout, "Månad", "Månad"):
        if not row:
            continue
        period, amount, quality, *_ = row
        month = date.fromisoformat(period + "-01")
        if month in seen:
            raise ValueError("Duplicate discharge month")
        seen.add(month)
        value = Decimal(amount)
        if not value.is_finite() or quality not in ("G", "Y", "O"):
            raise ValueError("Invalid monthly discharge or quality code")
        if quality == "G":
            code = f"{month.month:02}"
            yield (
                (station, ("Month", code, code)),
                "m³/s",
                month.year,
                float(value),
                quality,
            )


def daily_readings(raw, layout):
    rows = station_rows(raw, layout, "Dygn", "Datum (svensk sommartid)")
    years = defaultdict(dict)
    for row in rows:
        if not row:
            continue
        day = date.fromisoformat(row[0])
        value = Decimal(row[1])
        quality = row[2]
        if not value.is_finite() or quality not in ("G", "Y", "O"):
            raise ValueError("Invalid daily reading or quality code")
        if day in years[day.year]:
            raise ValueError("Duplicate reading date")
        # A signed flow can reverse direction. Zero is also a valid observation.
        years[day.year][day] = value if quality == "G" else None
    return years


def discharge(raw, layout):
    station = ("Station", layout["station"], layout["name"].title())
    if layout.get("parameter") == "10":
        yield from monthly_means(raw, layout, station)
        return

    level = layout.get("parameter") == "3"
    unit = "cm" if level else "m³/s"
    reading = "reading" if level else "daily mean"
    for year, days in sorted(daily_readings(raw, layout).items()):
        # Missing or provisional days can change both extremes and the annual mean.
        values = days.values()
        if len(days) != 365 + isleap(year) or None in values:
            continue
        statistics = [
            ("mean", "Mean", sum(values) / len(days)),
            ("min", f"Lowest {reading}", min(values)),
            ("max", f"Highest {reading}", max(values)),
        ]
        for code, label, value in statistics:
            axes = (station, ("Statistic", code, label))
            yield axes, unit, year, float(value), None
