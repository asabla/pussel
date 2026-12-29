"""Station extremes and threshold counts with their observed-day denominators."""

import csv
from collections import defaultdict
from datetime import date, datetime, timedelta
from decimal import Decimal

ROOT = "https://opendata-download-metobs.smhi.se/api/version"
PARAMETERS = {
    "5": ("Nederbördsmängd", "summa 1 dygn, 1 gång/dygn, kl 06", "millimeter"),
    "8": ("Snödjup", "momentanvärde, 1 gång/dygn, kl 06", "meter"),
}


def archive_link(layout, url, linked):
    station = layout["station"]
    parameter = layout["parameter"]
    catalogue = f"{ROOT}/latest/parameter/{parameter}.json"
    archive = f"{ROOT}/1.0/parameter/{parameter}/station/{station}/period/corrected-archive/data.csv"
    return (
        parameter in PARAMETERS
        and station.isdecimal()
        and catalogue in linked
        and url == archive
    )


def observation_date(row, precipitation):
    if not precipitation:
        if row[1] != "06:00:00":
            raise ValueError("Unexpected snow observation time")
        return date.fromisoformat(row[0])

    # The interval ends on the following morning. Historical start times vary.
    start, end = (datetime.fromisoformat(value) for value in row[:2])
    day = date.fromisoformat(row[2])
    if start.date() != day or end - start != timedelta(days=1, seconds=-1):
        raise ValueError("Unexpected daily precipitation interval")
    return day


def daily_values(raw, layout):
    rows = csv.reader(raw.decode("utf-8-sig").splitlines(), delimiter=";")
    next(rows)
    if next(rows)[:2] != [layout["name"], layout["station"]]:
        raise ValueError("Unexpected weather station")
    next(rows)
    next(rows)
    parameter = layout["parameter"]
    if tuple(next(rows)[:3]) != PARAMETERS[parameter]:
        raise ValueError("Unexpected measurement or unit")

    # A relocation can add more than one historical coordinate row.
    header = next(row for row in rows if "Kvalitet" in row)
    precip = parameter == "5"
    columns = (
        ["Från Datum Tid (UTC)", "Till Datum Tid (UTC)", "Representativt dygn"]
        if precip
        else ["Datum", "Tid (UTC)"]
    )
    if header[: len(columns) + 2] != [*columns, PARAMETERS[parameter][0], "Kvalitet"]:
        raise ValueError("Unexpected weather observation columns")

    years = defaultdict(list)
    seen = set()
    for row in rows:
        if not row:
            continue
        quality = row[len(columns) + 1]
        if quality not in ("G", "Y", "O"):
            raise ValueError("Unknown observation quality")
        if quality != "G":
            continue
        day = observation_date(row, precip)
        value = Decimal(row[len(columns)])
        if not value.is_finite() or day in seen:
            raise ValueError("Invalid or repeated daily observation")
        seen.add(day)
        # Negative snow codes describe cover without a numeric depth.
        if not precip and value in (Decimal("-0.01"), Decimal("-0.02")):
            continue
        if value < 0:
            raise ValueError("Negative daily measurement")
        years[day.year].append(value)
    return years


def observations(raw, layout):
    station = ("Station", layout["station"], layout["name"])
    if layout["parameter"] == "5":
        threshold, label, unit = Decimal("10"), "At least 10 mm", "mm"
    else:
        threshold, label, unit = Decimal("0.1"), "At least 10 cm", "m"
    for year, values in sorted(daily_values(raw, layout).items()):
        statistics = [
            ("max", "Observed maximum", max(values), unit),
            ("threshold", label, sum(value >= threshold for value in values), "days"),
            ("days", "Observed days", len(values), "days"),
        ]
        for code, name, amount, measure_unit in statistics:
            axes = (station, ("Statistic", code, name))
            yield axes, measure_unit, year, float(amount), None
