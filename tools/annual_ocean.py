"""Summarise approved sea observations without mixing depths or sampling rates."""

import csv
from collections import defaultdict
from datetime import datetime
from decimal import Decimal

ROOT = "https://opendata-download-ocobs.smhi.se/api/version"
PARAMETERS = {
    "1": ("Våghöjd, signifikant 30 min", "m"),
    "4": ("Salthalt", "PSU"),
    "5": ("Havstemperatur", "°C"),
    "9": ("Vågperiod, peakvärde 30 min", "s"),
    "10": ("Vågperiod, medelvärde 30 min", "s"),
    "11": ("Våghöjd, maximal 30 min", "m"),
    "15": ("Syrehalt", "ml/l"),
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


def approved_samples(raw, layout):
    rows = csv.reader(raw.decode("utf-8-sig").splitlines(), delimiter=";")
    next(rows)
    if next(rows)[:2] != [layout["name"], layout["station"]]:
        raise ValueError("Unexpected ocean station")

    measurement, unit = PARAMETERS[layout["parameter"]]
    next(rows)
    next(rows)
    if next(rows)[:2] != [measurement, unit]:
        raise ValueError("Unexpected ocean measurement or unit")
    next(rows)
    if next(rows)[:4] != ["Datum Tid (UTC)", measurement, "Kvalitet", "Mätdjup (m)"]:
        raise ValueError("Unexpected ocean observation columns")

    samples = defaultdict(lambda: defaultdict(dict))
    for row in rows:
        if not row:
            continue
        timestamp, amount, quality, depth = row[:4]
        instant = datetime.fromisoformat(timestamp)
        if (
            instant.tzinfo is not None
            or not depth.isdecimal()
            or quality not in ("G", "Y", "O")
        ):
            raise ValueError("Unexpected time, depth or quality in ocean archive")
        if quality != "G":
            continue
        day = samples[depth, instant.year][instant.date()]
        if instant in day:
            raise ValueError("Duplicate approved ocean observation")
        value = Decimal(amount)
        if not value.is_finite():
            raise ValueError("Non-finite ocean observation")
        day[instant] = value
    return samples


def observations(raw, layout):
    station = ("Station", layout["station"], layout["name"])
    unit = PARAMETERS[layout["parameter"]][1]
    for (depth, year), days in sorted(approved_samples(raw, layout).items()):
        # Each observed UTC day has equal weight even when the sampling interval changes.
        means = [sum(day.values()) / len(day) for day in days.values()]
        statistics = [
            ("mean", "Mean of daily means", sum(means) / len(days), unit),
            (
                "min",
                "Lowest observation",
                min(min(day.values()) for day in days.values()),
                unit,
            ),
            (
                "max",
                "Highest observation",
                max(max(day.values()) for day in days.values()),
                unit,
            ),
            ("days", "Observed days", len(days), "days"),
        ]
        for code, label, value, measure_unit in statistics:
            axes = (station, ("Depth", depth, f"{depth} m"), ("Statistic", code, label))
            yield axes, measure_unit, year, float(value), None
