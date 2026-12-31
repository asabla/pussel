"""Aggregate reserve activation and capacity reports within each Swedish delivery year."""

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


def capacity(raw, spec):
    # A missing auction hour is not a purchase at zero price. Use the same
    # observed hours for price and volume and expose their count alongside.
    hours = defaultdict(set)
    costs = defaultdict(Decimal)
    volumes = defaultdict(Decimal)
    for row in table(raw, spec):
        year, utc = delivery(row)
        zone, market, direction, price, price_unit, volume, volume_unit = row[3:10]
        if (
            zone not in ("SE1", "SE2", "SE3", "SE4")
            or market != spec["capacityMarket"]
            or direction not in ("up", "down")
            or (price_unit, volume_unit) != ("EUR-MW", "MW")
        ):
            raise ValueError("Unexpected reserve capacity product or unit")
        price, volume = Decimal(price), Decimal(volume)
        if not price.is_finite() or not volume.is_finite() or volume < 0:
            raise ValueError("Invalid reserve price or capacity")
        key = year, zone, direction
        if utc in hours[key]:
            raise ValueError("Duplicate reserve capacity hour")
        hours[key].add(utc)
        costs[key] += price
        volumes[key] += volume
    for key, times in hours.items():
        year, zone, direction = key
        axes = dict(Zone=zone, Direction=direction.capitalize())
        yield cell(dict(axes, Statistic="Reported hours"), year, "hours", len(times))
        yield cell(
            dict(axes, Statistic="Mean price"),
            year,
            "EUR/MW",
            float(costs[key] / len(times)),
        )
        yield cell(
            dict(axes, Statistic="Mean capacity"),
            year,
            "MW",
            float(volumes[key] / len(times)),
        )
