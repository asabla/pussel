"""Reviewed annual projections for funding, public administration and electricity markets."""

import json
from collections import Counter, defaultdict
from datetime import datetime
from decimal import Decimal

from annual_public import cell, table


def decisions(raw, spec):
    # Use the dated decision, not application status, project start or scheduled payment year.
    counts = defaultdict(Counter)
    applications = set()
    for row in table(raw, spec):
        if not row[1] or row[1] in applications:
            raise ValueError("Missing or duplicate application")
        applications.add(row[1])
        if not row[7] and not row[9]:
            continue
        if row[8] != "BeslutFinansiering":
            raise ValueError("Unknown funding decision")
        year = int(row[7][:4])
        outcome = {"Beviljad": "Approved", "Avslagen": "Declined"}[row[9]]
        for purpose in ("All", spec["purposes"][row[23]]):
            counts[year, purpose][outcome] += 1
    for (year, purpose), values in counts.items():
        total = sum(values.values())
        for metric, value in [
            ("Decisions", total),
            ("Approved", values["Approved"]),
            ("Declined", values["Declined"]),
        ]:
            yield cell(
                dict(Purpose=purpose, Metric=metric), year, "applications", value
            )
        yield cell(
            dict(Purpose=purpose, Metric="Approval rate"),
            year,
            "percent",
            round(100 * values["Approved"] / total, 6),
        )


def commitments(raw, spec):
    totals = defaultdict(Decimal)
    projects = defaultdict(set)
    for row in table(raw, spec):
        if row[2] != "FinansieradOrganisation" or not row[1]:
            raise ValueError("Unknown funding allocation")
        for sector in ("All", spec["sectors"][row[5]]):
            key = int(row[9]), sector
            totals[key] += Decimal(row[10])
            projects[key].add(row[1])
    for (year, sector), amount in totals.items():
        yield cell(
            dict(Recipient=sector, Metric="Allocated amount"),
            year,
            "SEK",
            float(amount),
        )
        yield cell(
            dict(Recipient=sector, Metric="Projects"),
            year,
            "projects",
            len(projects[year, sector]),
        )


def calls(raw, spec):
    counts = Counter()
    seen = set()
    for call in json.loads(raw):
        key = call["Diarienummer"]
        if not key or key in seen or call["Publik"] not in (0, 1):
            raise ValueError("Invalid funding call")
        seen.add(key)
        year = datetime.fromisoformat(call["Publiceringsdatum"]).year
        counts[year, "All"] += 1
        counts[year, "Public" if call["Publik"] else "Other"] += 1
    for (year, visibility), count in counts.items():
        yield cell(dict(Visibility=visibility), year, "calls", count)


def prize_recipients(prize):
    # The publisher lists a budget even in years when the prize was withheld.
    if "laureates" not in prize:
        if not prize["topMotivation"]["en"].startswith("No Nobel Prize was awarded"):
            raise ValueError("Unconfirmed absence of an award")
        return 0

    recipients = prize["laureates"]
    identities = {recipient["id"] for recipient in recipients}
    if not recipients or not all(identities) or len(identities) != len(recipients):
        raise ValueError("Invalid prize recipients")
    return len(recipients)


def prizes(raw, spec):
    page = json.loads(raw)
    records = page["nobelPrizes"]
    if page["meta"]["offset"] != 0 or len(records) != page["meta"]["count"]:
        raise ValueError("Incomplete prize history")

    seen = set()
    for prize in records:
        year = int(prize["awardYear"])
        category = prize["category"]["en"]
        if year < 1950 or year > 2025:
            continue
        if category not in spec["categories"] or (year, category) in seen:
            raise ValueError("Unexpected or duplicate prize category")
        seen.add((year, category))
        recipients = prize_recipients(prize)
        axes = dict(Category=category)
        yield cell(dict(**axes, Metric="Recipients"), year, "recipients", recipients)
        yield cell(dict(**axes, Metric="Awards"), year, "awards", int(recipients > 0))
        if recipients:
            amount = prize["prizeAmount"]
            if type(amount) is not int or amount <= 0:
                raise ValueError("Invalid prize amount")
            yield cell(dict(**axes, Metric="Prize amount"), year, "SEK", amount)

    expected = {
        (year, category)
        for category, first in spec["categories"].items()
        for year in range(first, 2026)
    }
    if seen != expected:
        raise ValueError("Missing or unexpected prize years")


def procurement(cache, key, spec):
    for year, part in spec["files"].items():
        seen = set()
        totals = Counter()
        for row in table(
            (cache / (key + "-" + year)).read_bytes(),
            dict(spec, encoding=part["encoding"]),
        ):
            if not any(row):
                continue
            if row[0] != year or not row[1] or row[1] in seen:
                raise ValueError("Unexpected survey year or duplicate agency")
            seen.add(row[1])
            # Compare the same set of respondents across all three counts within each year.
            values = [row[i].replace(" ", "") for i in (4, 5, 7)]
            if any(v in ("", "ejsvarat", "n/a") for v in values):
                continue
            totals["Respondents"] += 1
            for metric, v in zip(
                ("Supplier invoices", "Electronic invoices", "Electronic orders"),
                values,
                strict=True,
            ):
                totals[metric] += int(v)
        if not totals:
            raise ValueError("No responding agencies")
        for metric, unit in spec["units"].items():
            yield cell(dict(Metric=metric), year, unit, totals[metric])


def power_prices(raw, spec):
    # Use the same sampling rule before and after the switch to quarter-hour prices.
    samples = defaultdict(dict)
    for row in table(raw, spec):
        zone = row[3]
        if zone not in spec["zones"] or row[1][14:] != "00:00":
            continue
        year = int(row[1][:4])
        if year > 2025:
            continue
        hourly = samples[year, spec["zones"][zone]]
        # Two identically named hours on the autumn clock change have distinct UTC times.
        if row[5] != "EUR-MWh" or row[2] in hourly:
            raise ValueError("Unexpected price unit or duplicate delivery time")
        hourly[row[2]] = Decimal(row[4])
    for (year, zone), hourly in samples.items():
        hours = (datetime(year + 1, 1, 1) - datetime(year, 1, 1)).days * 24
        n = len(hourly)
        if not 0 < n <= hours:
            raise ValueError("Invalid hourly coverage")
        values = hourly.values()
        for metric, unit, value in [
            ("Average price", "EUR/MWh", round(float(sum(values) / n), 6)),
            ("Lowest price", "EUR/MWh", float(min(values))),
            ("Highest price", "EUR/MWh", float(max(values))),
            (
                "Negative prices",
                "percent",
                round(100 * sum(v < 0 for v in values) / n, 6),
            ),
            ("Observed hours", "hours", n),
            ("Coverage", "percent", round(100 * n / hours, 6)),
        ]:
            yield cell(dict(Zone=zone, Metric=metric), year, unit, value)
