"""Station observations with period and quality checks for each measurement."""

import csv
from calendar import monthrange
from collections import defaultdict
from datetime import date, datetime, timedelta
from decimal import Decimal

ROOT = "https://opendata-download-metobs.smhi.se/api/version"
PARAMETERS = {
    "22": ("Lufttemperatur", "medel, 1 gång per månad", "celsius"),
    "2": ("Lufttemperatur", "medelvärde 1 dygn, 1 gång/dygn, kl 00", "celsius"),
    "5": ("Nederbördsmängd", "summa 1 dygn, 1 gång/dygn, kl 06", "millimeter"),
    "10": ("Solskenstid", "summa 1 timme, 1 gång/tim", "sekund"),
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
    if parameter == "22":
        columns = [
            "Från Datum Tid (UTC)",
            "Till Datum Tid (UTC)",
            "Representativ månad",
        ]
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


def sunshine_months(rows):
    # A missing hourly total could conceal sunshine. Only complete UTC months
    # can contribute to comparisons, even when the missing hour is at night.
    seen = set()
    totals = defaultdict(int)
    counts = defaultdict(int)
    for row in rows:
        if not row:
            continue
        stamp = datetime.fromisoformat(f"{row[0]}T{row[1]}")
        if stamp.tzinfo or stamp.minute or stamp.second or stamp.microsecond:
            raise ValueError("Expected an hourly UTC sunshine reading")
        if stamp in seen:
            raise ValueError("Repeated sunshine hour")
        seen.add(stamp)

        if row[3] not in ("G", "Y", "O"):
            raise ValueError("Unknown sunshine quality")
        if row[3] != "G":
            continue
        seconds = int(row[2])
        # Some archives contain approved readings longer than one hour.
        if not 0 <= seconds <= 3600:
            continue
        month = stamp.year, stamp.month
        totals[month] += seconds
        counts[month] += 1

    for (year, month), count in sorted(counts.items()):
        if count == 24 * monthrange(year, month)[1]:
            yield year, month, totals[year, month]


def sunshine_hours(rows, station):
    years = defaultdict(list)
    for year, month, seconds in sunshine_months(rows):
        years[year].append(seconds)
        code = f"{month:02}"
        yield (station, ("Period", code, code)), "hours", year, seconds / 3600, "G"

    # Sum the original seconds before converting to hours.
    for year, months in years.items():
        if len(months) == 12:
            axes = station, ("Period", "year", "Full year")
            yield axes, "hours", year, sum(months) / 3600, "G"


def monthly_temperatures(rows, station):
    # The UTC interval can end in the following month. The reporting
    # month in the archive determines the calendar year and selection.
    seen = set()
    for row in rows:
        if not row:
            continue
        period, reading, quality = row[2:5]
        start = date.fromisoformat(period + "-01")
        if start in seen or quality not in ("G", "Y", "O"):
            raise ValueError("Repeated month or unknown temperature quality")
        seen.add(start)
        if quality == "O":
            continue
        value = Decimal(reading)
        if not value.is_finite():
            raise ValueError("Invalid monthly temperature")
        axes = station, ("Month", period[5:], period[5:])
        yield axes, "°C", start.year, float(value), quality


def observations(raw, layout):
    station = ("Station", layout["station"], layout["name"])
    rows = station_rows(raw, layout)
    if layout["parameter"] == "22":
        yield from monthly_temperatures(rows, station)
        return
    if layout["parameter"] == "10":
        yield from sunshine_hours(rows, station)
        return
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
