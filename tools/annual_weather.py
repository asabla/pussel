"""Station extremes and threshold counts with their observed-day denominators."""

import csv
from collections import defaultdict
from datetime import date, datetime, timedelta
from decimal import Decimal

ROOT = "https://opendata-download-metobs.smhi.se/api/version"
PARAMETERS = {
    "2": ("Lufttemperatur", "medelvärde 1 dygn, 1 gång/dygn, kl 00", "celsius"),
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


def observation_date(row, interval):
    if not interval:
        if row[1] != "06:00:00":
            raise ValueError("Unexpected snow observation time")
        return date.fromisoformat(row[0])

    # The interval ends on the following morning. Historical start times vary.
    start, end = (datetime.fromisoformat(value) for value in row[:2])
    day = date.fromisoformat(row[2])
    if start.date() != day or end - start != timedelta(days=1, seconds=-1):
        raise ValueError("Unexpected daily precipitation interval")
    return day


def station_rows(raw, layout):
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
    interval = parameter in ("2", "5")
    columns = (
        ["Från Datum Tid (UTC)", "Till Datum Tid (UTC)", "Representativt dygn"]
        if interval
        else ["Datum", "Tid (UTC)"]
    )
    if header[: len(columns) + 2] != [*columns, PARAMETERS[parameter][0], "Kvalitet"]:
        raise ValueError("Unexpected weather observation columns")

    return rows


def daily_values(rows, precip):
    value_column = 3 if precip else 2
    years = defaultdict(list)
    seen = set()
    for row in rows:
        if not row:
            continue
        quality = row[value_column + 1]
        if quality not in ("G", "Y", "O"):
            raise ValueError("Unknown observation quality")
        if quality != "G":
            continue
        day = observation_date(row, precip)
        value = Decimal(row[value_column])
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


def temperature_years(rows, station):
    # The archive marks aggregated daily means Y. Preserve their quality
    # code and compare threshold counts only over complete calendar years.
    years = defaultdict(dict)
    for row in rows:
        if not row:
            continue
        if row[4] not in ("G", "Y", "O"):
            raise ValueError("Unknown temperature quality")
        if row[4] == "O":
            continue
        day = observation_date(row, True)
        value = Decimal(row[3])
        days = years[day.year]
        if day in days or not value.is_finite():
            raise ValueError("Repeated date or invalid daily mean")
        days[day] = value, row[4]

    for year, days in sorted(years.items()):
        if len(days) != date(year, 12, 31).timetuple().tm_yday:
            continue
        values, flags = zip(*days.values())
        quality = "".join(sorted(set(flags)))
        for code, label, amount, unit in [
            ("min", "Lowest daily mean", min(values), "°C"),
            ("max", "Highest daily mean", max(values), "°C"),
            ("cold", "Below 0 °C", sum(v < 0 for v in values), "days"),
            ("warm", "At least 20 °C", sum(v >= 20 for v in values), "days"),
        ]:
            axes = (station, ("Statistic", code, label))
            yield axes, unit, year, float(amount), quality


def observations(raw, layout):
    station = ("Station", layout["station"], layout["name"])
    rows = station_rows(raw, layout)
    if layout["parameter"] == "2":
        yield from temperature_years(rows, station)
        return
    if layout["parameter"] == "5":
        threshold, label, unit = Decimal("10"), "At least 10 mm", "mm"
    else:
        threshold, label, unit = Decimal("0.1"), "At least 10 cm", "m"
    for year, values in sorted(daily_values(rows, layout["parameter"] == "5").items()):
        statistics = [
            ("max", "Observed maximum", max(values), unit),
            ("threshold", label, sum(value >= threshold for value in values), "days"),
            ("days", "Observed days", len(values), "days"),
        ]
        for code, name, amount, measure_unit in statistics:
            axes = (station, ("Statistic", code, name))
            yield axes, measure_unit, year, float(amount), None
