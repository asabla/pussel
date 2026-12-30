"""Regional projections use a fixed base year. Map limits use the source vintage."""

import csv
import json
from collections import Counter, defaultdict
from datetime import date
from decimal import Decimal
from itertools import product
from statistics import median


def county_vertices(geometry):
    if geometry["type"] != "MultiPolygon" or not geometry["coordinates"]:
        raise ValueError("Expected county polygons")
    for polygon in geometry["coordinates"]:
        if not polygon:
            raise ValueError("Missing polygon exterior")
        for ring in polygon:
            if len(ring) < 4 or ring[0] != ring[-1]:
                raise ValueError("Incomplete county boundary")
            for longitude, latitude in ring:
                if not (9 < longitude < 26 and 54 < latitude < 70):
                    raise ValueError("Expected Swedish longitude and latitude")
                yield longitude, latitude


def county_bounds(raw, layout):
    data = json.loads(raw)
    if data["type"] != "FeatureCollection":
        raise ValueError("Expected county feature collection")
    remaining = set(layout["counties"])
    for feature in data["features"]:
        properties = feature["properties"]
        name = properties["name"]
        if name not in remaining or properties["updated_at"] != layout["updated"]:
            raise ValueError("Unexpected county or map vintage")
        remaining.remove(name)
        longitudes, latitudes = zip(*county_vertices(feature["geometry"]), strict=True)
        for direction, value in (
            ("West", min(longitudes)),
            ("East", max(longitudes)),
            ("South", min(latitudes)),
            ("North", max(latitudes)),
        ):
            axes = (("County", name, name), ("Limit", direction, direction))
            yield axes, "degrees", int(layout["updated"][:4]), value, None
    if remaining:
        raise ValueError("Missing counties in boundary file")


def population_totals(raw, layout):
    # Each regional cell needs exactly one contribution from every municipality.
    expected = set(layout["areas"])
    contributors = defaultdict(set)
    totals = defaultdict(Decimal)
    rows = csv.DictReader(raw.decode("utf-8-sig").splitlines())
    for row in rows:
        key = row["År"], row["Åldersgrupp_klartext"], row["Kön_klartext"]
        area = row["Kommunkod"]
        if row["Aktualitet"] != layout["edition"] or area not in expected:
            raise ValueError("Unexpected projection edition or area")
        if area in contributors[key]:
            raise ValueError("Duplicate population component")
        contributors[key].add(area)
        value = Decimal(row["Folkmängd"])
        if not value.is_finite() or value < 0:
            raise ValueError("Invalid projected population")
        totals[key] += value

    cells = set(product(layout["years"], layout["ages"], layout["sexes"]))
    if totals.keys() != cells or any(
        areas != expected for areas in contributors.values()
    ):
        raise ValueError("Incomplete population projection")
    return totals


def population_projection(raw, layout):
    # The target year is a classification so future estimates never enter
    # comparisons as observations made in that year.
    for (year, age, sex), total in sorted(population_totals(raw, layout).items()):
        axes = (
            ("Target", year, year),
            ("Age", age, age.replace("-", "–")),
            ("Sex", sex, layout["sexes"][sex]),
        )
        yield axes, "persons", layout["baseYear"], float(total), None


def waste_services(raw, layout):
    """Keep local collection weights separate from percentages and missing cells."""
    rows = csv.reader(raw.decode("utf-8-sig").splitlines(), delimiter=";")
    if next(rows) != layout["columns"]:
        raise ValueError("Unexpected waste columns")
    for row in rows:
        if len(row) != len(layout["columns"]) or row[0] not in layout["areas"]:
            raise ValueError("Unexpected waste reporting area or row")
        area, year, *categories, amount = row
        indicator = layout["indicators"]["".join(categories)]
        if amount == "":
            continue
        value = Decimal(amount)
        unit = layout["unit"]
        if not value.is_finite() or value < 0 or (unit == "percent" and value > 100):
            raise ValueError("Invalid waste statistic")
        axes = (("Area", area, area), ("Indicator", indicator, indicator))
        yield axes, unit, int(year), float(value), None


def local_axes(record, layout):
    axes = [("Area", layout["area"], layout["area"])]
    for dimension, column in layout["categories"].items():
        label = record[column]
        axes.append((dimension, label, label))
    return tuple(axes)


def local_records(raw, layout):
    if "years" in layout:
        yield from branch_activity(raw, layout)
        return
    records = json.loads(raw)
    if "count" in layout:
        for record in records:
            axes = local_axes(record, layout)
            count = record[layout["count"]]
            if type(count) is not int or count < 0:
                raise ValueError("Invalid local stock count")
            yield axes, layout["unit"], int(record[layout["year"]]), count, None
        return
    yield from planning_events(records, layout)


def planning_events(records, layout):
    # A building project can generate several decisions or visits. Count each
    # published event on its own date and keep the timing samples separate.
    events = Counter()
    durations = defaultdict(list)
    for record in records:
        stamp = record[layout["date"]]
        if (
            stamp is None
            and layout.get("duration")
            and record[layout["duration"]] is None
        ):
            continue
        year = date.fromisoformat(stamp).year
        key = local_axes(record, layout), year
        events[key] += 1
        if "duration" in layout:
            days = record[layout["duration"]]
            if type(days) is not int or days < 0:
                raise ValueError("Invalid processing time")
            durations[key].append(days)
    for (axes, year), count in sorted(events.items()):
        if "duration" in layout:
            yield (
                (*axes, ("Statistic", "Median", "Median")),
                "days",
                year,
                median(durations[axes, year]),
                None,
            )
            axes = (*axes, ("Statistic", "Sample", "Sample"))
        yield axes, layout["unit"], year, count, None


def branch_activity(raw, layout):
    """Keep gaps in branch reporting distinct from published zeroes."""
    rows = csv.reader(raw.decode("utf-8-sig").splitlines(), delimiter=";")
    name, *columns = next(rows)
    years = layout["years"]
    if name != "Bibliotek" or columns != [
        f"{layout['measure']} {year}" for year in years
    ]:
        raise ValueError("Unexpected branch activity calendar")
    for branch, *values in rows:
        if not branch.strip():
            raise ValueError("Missing library branch")
        for year, value in zip(years, values, strict=True):
            if value:
                count = Decimal(value)
                if not count.is_finite() or count < 0 or count != int(count):
                    raise ValueError("Invalid library count")
                yield (
                    (("Branch", branch, branch),),
                    layout["unit"],
                    year,
                    int(count),
                    None,
                )


def data_scores(raw, layout):
    """Pillar and module scores can share a heading. Match the entire ordered header."""
    rows = csv.reader(raw.decode("utf-8-sig").splitlines())
    if next(rows) != [
        "iso",
        *layout["headings"],
        "Country Name",
        "Region Name",
        "Sub Region Name",
    ]:
        raise ValueError("Unexpected data score columns")
    expected = {"SWE": "Sweden", "AVERAGE": "AVERAGE"}
    for code, *cells in rows:
        if code not in expected or cells[-3] != expected.pop(code):
            raise ValueError("Unexpected data score population")
        for title, value in zip(layout["scores"], cells[:-3], strict=True):
            if not value.isdecimal() or not 0 <= int(value) <= 100:
                raise ValueError("Invalid data score")
            axes = (("Population", code, code), ("Score", title, title))
            yield axes, "points", layout["edition"], int(value), None
    if expected:
        raise ValueError("Incomplete score comparison")
