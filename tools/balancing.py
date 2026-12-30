"""Aggregate recorded reserve activations within each Swedish delivery year."""

from collections import defaultdict
from datetime import datetime
from decimal import Decimal
from zoneinfo import ZoneInfo

from annual_public import cell, table

SWEDEN = ZoneInfo("Europe/Stockholm")


def delivery(row):
    # The repeated local hour in October represents two different delivery hours.
    # Some spring clock changes mislabel the local hour. Only its date is reliable.
    local = datetime.fromisoformat(row[1])
    utc = datetime.fromisoformat(row[2] + "+00:00")
    if (
        utc.astimezone(SWEDEN).date() != local.date()
        or utc.minute
        or utc.second
        or utc.microsecond
    ):
        raise ValueError("Invalid hourly reserve delivery")
    return local.year, utc


def signed_energy(row):
    volume = Decimal(row[8])
    if (
        row[9] != "MWh"
        or not volume.is_finite()
        or volume * {"up": 1, "down": -1}[row[5]] < 0
    ):
        raise ValueError("Unexpected reserve volume or direction")
    return volume


def activations(raw, spec):
    hours = defaultdict(set)
    totals = defaultdict(Decimal)
    for row in table(raw, spec):
        year, utc = delivery(row)
        # Both hourly archives end in March 2025. Only compare complete years.
        if year > 2024:
            continue
        if row[3] not in ("SE1", "SE2", "SE3", "SE4"):
            raise ValueError("Unexpected Swedish bidding zone")
        key = year, row[3], spec["products"][row[4]], row[5]
        if utc in hours[key]:
            raise ValueError("Repeated reserve delivery")
        hours[key].add(utc)
        totals[key] += signed_energy(row)
    for key, volume in totals.items():
        year, zone, product, direction = key
        axes = dict(Zone=zone, Reserve=product, Direction=direction.capitalize())
        yield cell(dict(axes, Statistic="Energy"), year, "MWh", float(volume))
        yield cell(
            dict(axes, Statistic="Reported hours"), year, "hours", len(hours[key])
        )
