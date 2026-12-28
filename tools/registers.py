"""Observations of public listings on the retrieval date."""

import csv
import json
from collections import defaultdict
from datetime import date
from math import isfinite
from statistics import median
from urllib.parse import quote

RIDE_COLUMNS = [
    "Län",
    "Kommun",
    "Erbjudna resor",
    "Efterfrågade resor",
    "Erbjudna platser",
    "Efterfrågade platser",
    "Km totalt",
    "Km / resa",
]


def reading(key, choices, captured, unit, value):
    return dict(
        id=":".join([key, *(quote(label, safe="") for label in choices.values())]),
        axes=[dict(dimension=k, code=v, label=v) for k, v in choices.items()],
        label=" · ".join(choices.values()),
        unit=unit,
        points=[dict(year=captured.year, value=value)],
    )


def county_totals(raw):
    rows = csv.reader(raw.decode("utf-8-sig").splitlines())
    if next(rows) != ["Statistik"] or next(rows) != RIDE_COLUMNS:
        raise ValueError("Unexpected ridesharing columns")

    # The publisher interleaves county totals and their constituent rows.
    totals = {}
    for county, municipality, *values in rows:
        if municipality:
            continue
        if not county or county in totals or len(values) != 6:
            raise ValueError("Invalid county total")
        if not all(value.isdecimal() for value in values):
            raise ValueError("Invalid ridesharing count")
        totals[county] = list(map(int, values))
    if len(totals) != 21:
        raise ValueError("Incomplete county coverage")
    return totals


def rides(key, raw, captured):
    measures = [
        ("Offered trips", "trips"),
        ("Requested trips", "trips"),
        ("Offered seats", "seats"),
        ("Requested seats", "seats"),
        ("Distance", "km"),
        ("Distance per trip", "km/trip"),
    ]
    for county, values in sorted(county_totals(raw).items()):
        for (statistic, unit), value in zip(measures, values, strict=True):
            choices = dict(County=county, Statistic=statistic)
            yield reading(key, choices, captured, unit, value)


def pouch_contents(raw, captured):
    products = csv.DictReader(raw.decode("utf-8-sig").splitlines())
    seen = set()
    groups = defaultdict(list)
    for product in products:
        url = product["url"]
        if not url or url in seen or date.fromisoformat(product["date"]) > captured:
            raise ValueError("Invalid or repeated product listing")
        seen.add(url)
        content = float(product["mg_per_pouch"])
        if not isfinite(content) or content < 0:
            raise ValueError("Invalid nicotine content")
        size = product["format"].strip() or "Unspecified"
        if size == "All":
            raise ValueError("Reserved format label")
        groups[size].append(content)
        groups["All"].append(content)
    return groups


def pouches(key, raw, captured):
    for size, amounts in sorted(pouch_contents(raw, captured).items()):
        # Each listing contributes once, including explicit zeroes.
        count = dict(Format=size, Statistic="Listings")
        content = dict(Format=size, Statistic="Median content")
        yield reading(key, count, captured, "listings", len(amounts))
        yield reading(key, content, captured, "mg/pouch", median(amounts))


def recycling(key, raw, captured):
    sites = {}
    for row in json.loads(raw):
        # Station numbers can be reused by different local registers.
        area = row["municipalityCode"]
        if len(area) != 4 or not area.isdecimal() or not row["id"].strip():
            raise ValueError("Invalid recycling station identity")
        identity = area + ":" + row["id"]
        lon, lat = row["longitude"], row["latitude"]
        if identity in sites or not (10 < lon < 25 and 55 < lat < 70):
            raise ValueError("Duplicate or invalid recycling station")
        sites[identity] = dict(
            id=identity, name=row["name"] or None, longitude=lon, latitude=lat
        )
    if not sites:
        raise ValueError("Empty recycling register")
    series = reading(
        key, dict(Network="Recycling stations"), captured, "sites", len(sites)
    )
    series.update(
        locations=[sites[s] for s in sorted(sites)], snapshot=captured.isoformat()
    )
    yield series


def snapshot(key, raw, source, captured):
    if captured.year != 2026:
        raise ValueError("Review register coverage before extending the calendar")
    source["licence"] = "CC BY 4.0" if source["provider"] == "Snusjakten" else "CC0 1.0"
    readers = {"Skjutsgruppen": rides, "Snusjakten": pouches, "CivicTech": recycling}
    return readers[source["provider"]](key, raw, captured)
