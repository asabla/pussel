"""Snapshot counts for monitoring sites, maritime certificates and road pricing."""

import calendar
import csv
from collections import Counter, defaultdict
from datetime import date, datetime
from io import BytesIO, StringIO
from xml.etree import ElementTree
from zipfile import ZipFile


def monitoring_link(layer, url, linked):
    # The portal lists the Atom feed. Its ZIP and sole GML layer share a stem.
    stem = layer.removesuffix(".gml")
    if not stem.startswith("SE_EF_StnReg_DV_") or not stem.replace("_", "").isalnum():
        return False
    root = f"https://stationsregister.miljodatasamverkan.se/docs/atom/{stem}"
    return (
        f"{root}/atomDatasetFeed-{stem}.xml" in linked and url == f"{root}/{stem}.zip"
    )


def monitoring_sites(raw, layout):
    # Monitoring routes may be generalised to the same grid centre. Count
    # identifiers even where no public point is supplied and omit coordinates.
    with ZipFile(BytesIO(raw)) as archive:
        (layer,) = archive.infolist()
        if layer.filename != layout["layer"] or layer.file_size > 72 * 1024**2:
            raise ValueError("Unexpected monitoring layer")
        with archive.open(layer) as stream:
            sites = set()
            for _, feature in ElementTree.iterparse(stream):
                if (
                    feature.tag
                    != "{http://inspire.ec.europa.eu/schemas/ef/4.0}EnvironmentalMonitoringFacility"
                ):
                    continue
                identifier = feature.findtext(
                    ".//{http://inspire.ec.europa.eu/schemas/base/3.3}localId"
                )
                if not identifier or identifier in sites:
                    raise ValueError("Missing or repeated monitoring identifier")
                sites.add(identifier)
                feature.clear()
    if not sites:
        raise ValueError("Empty monitoring register")
    return {layout.get("programme", "Birds and butterflies"): len(sites)}


def permit_counts(rows, layout):
    totals = Counter()
    seen = set()
    for row in rows:
        if len(row) != len(layout["header"]) or not row[0]:
            raise ValueError("Incomplete permit row")
        group = row[0]
        if "groups" in layout:
            identifier = tuple(row[:3])
            name = layout["groups"][group]
            value = int(row[4])
        else:
            identifier = (group,)
            name = "Unspecified" if group == "Saknas" else group.removesuffix(" län")
            value = int(row[6])
        if identifier in seen or value < 0:
            raise ValueError("Invalid or repeated permit group")
        seen.add(identifier)
        totals[name] += value
    if not totals:
        raise ValueError("Empty permit register")
    return {"All": totals.total(), **totals}


def taxable_days(rows, layout):
    days = {}
    for city, year, month, day, status in rows:
        stamp = date(int(year), list(calendar.month_name).index(month), int(day))
        if city != layout["city"] or stamp.year != layout["year"] or stamp in days:
            raise ValueError("Unexpected charging day")
        days[stamp] = {"Yes": 1, "No": 0}[status]
    if len(days) != 365 + calendar.isleap(layout["year"]):
        raise ValueError("Incomplete charging calendar")
    return {
        "All": sum(days.values()),
        **{
            calendar.month_name[m]: sum(
                value for stamp, value in days.items() if stamp.month == m
            )
            for m in range(1, 13)
        },
    }


def peak_tolls(rows, layout):
    # A charging point has several rate changes each day. Count it once at
    # its highest listed rate, irrespective of how often the rate applies.
    schedules = defaultdict(dict)
    for city, point, clock, mode, tax in rows:
        instant = datetime.strptime(clock, "%H.%M").time()
        if (
            city != layout["city"]
            or not point
            or instant in schedules[point]
            or mode not in ("Yes", "No")
            or int(tax) < 0
        ):
            raise ValueError("Invalid toll schedule")
        schedules[point][instant] = int(tax)
    return Counter(f"{max(rates.values())} SEK" for rates in schedules.values())


def register_entries(rows, layout):
    # Count published entries. Several entries may refer to one business.
    # No names, addresses or coordinates are retained in the observations.
    counts = Counter()
    category = layout["header"].index(layout["category"])
    for row in rows:
        if len(row) != len(layout["header"]):
            raise ValueError("Unexpected register row width")
        counts[row[category].strip() or "Unspecified"] += 1
    if not counts:
        raise ValueError("Empty activity register")
    return counts


def totals(raw, layout):
    report = layout["inventory"]
    if report == "monitoring":
        return monitoring_sites(raw, layout)
    rows = csv.reader(
        StringIO(raw.decode(layout["encoding"])),
        delimiter=layout["delimiter"],
        strict=True,
    )
    if report == "calendar" and next(rows) != ["sep=", ""]:
        raise ValueError("Unexpected calendar delimiter")
    if next(rows) != layout["header"]:
        raise ValueError("Unexpected inventory columns")
    reader = {
        "permits": permit_counts,
        "calendar": taxable_days,
        "tolls": peak_tolls,
        "activities": register_entries,
    }[report]
    return reader(rows, layout)
