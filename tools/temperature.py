"""Annual temperature extremes from complete station calendars."""

import csv
from calendar import isleap
from collections import defaultdict
from datetime import date
from math import isfinite

ARCHIVE = "https://opendata-download-metobs.smhi.se/api"
CATALOGUES = {
    "19": ARCHIVE + "/inspire/metobs-19.json",
    "20": ARCHIVE + "/version/latest/parameter/20.json",
}


def verify_station(source, record, parameter, station):
    archive = f"{ARCHIVE}/version/1.0/parameter/{parameter}/station/{station}"
    if (
        not station.isdecimal()
        or source["url"] != archive + "/period/corrected-archive/data.csv"
    ):
        raise ValueError("Unexpected temperature archive")

    catalogue = CATALOGUES[parameter]
    if not any(
        catalogue in distribution["downloads"] + distribution["accessUrls"]
        for distribution in record["distributions"]
    ):
        raise ValueError("Missing daily temperature catalogue")

    if source["provider"] != "SMHI" or source["publisher"] != record["publisher"]:
        raise ValueError("Unexpected station publisher")
    if "https://creativecommons.org/licenses/by/4.0/" not in record["licences"]:
        raise ValueError("Unexpected station licence")


def calendar(raw, parameter, station):
    rows = csv.reader(raw.decode("utf-8-sig").splitlines(), delimiter=";")
    next(rows)
    name, number, *_ = next(rows)
    if not name or number != station:
        raise ValueError("Unexpected station identity")

    next(rows)
    next(rows)
    kind = "min" if parameter == "19" else "max"
    if next(rows)[:3] != ["Lufttemperatur", f"{kind}, 1 gång per dygn", "celsius"]:
        raise ValueError("Unexpected daily temperature measurement")

    # Station histories have a variable number of location changes.
    for row in rows:
        if row[2:5] == ["Representativt dygn", "Lufttemperatur", "Kvalitet"]:
            break
    else:
        raise ValueError("Missing daily observations")

    years = defaultdict(dict)
    for row in rows:
        if not row:
            continue
        # The reporting day can differ from the start or end of the UTC interval.
        day = date.fromisoformat(row[2])
        value = float(row[3])
        if not isfinite(value) or row[4] not in ("G", "Y"):
            raise ValueError("Invalid daily temperature or quality code")
        if day in years[day.year]:
            raise ValueError("Duplicate reporting day")
        years[day.year][day] = value, row[4]
    return name, years


def statistics(parameter, readings):
    if parameter == "19":
        yield "Minimum", "°C", min(readings)
        yield "Frost days", "days", sum(value < 0 for value in readings)
    else:
        yield "Maximum", "°C", max(readings)
        yield "Summer days", "days", sum(value >= 25 for value in readings)
        yield "Ice days", "days", sum(value < 0 for value in readings)


def extremes(key, raw, source, record):
    parameter, station = key.removeprefix("SMHI-daily-").split("-")
    verify_station(source, record, parameter, station)
    name, years = calendar(raw, parameter, station)
    source.update(licence="CC BY 4.0", title=name + " · " + record["title"])

    series = defaultdict(list)
    for year, days in sorted(years.items()):
        if not 1950 <= year <= 2025 or len(days) != 365 + isleap(year):
            continue
        readings, flags = zip(*days.values(), strict=True)
        for label, unit, value in statistics(parameter, readings):
            series[label, unit].append(
                dict(
                    year=year,
                    value=value,
                    samples=len(days),
                    flag=",".join(sorted(set(flags))),
                )
            )

    for (label, unit), points in series.items():
        yield dict(
            id=key + ":" + label.replace(" ", "-"),
            axes=[
                dict(dimension="Station", code=station, label=name),
                dict(dimension="Statistic", code=label, label=label),
            ],
            label=name + " · " + label,
            unit=unit,
            points=points,
        )
