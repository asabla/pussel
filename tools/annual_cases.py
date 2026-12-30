"""Public decisions, applications and committee directives at their published dates."""

import json
from collections import Counter
from datetime import date

from annual_public import cell, sheet, table


def directives(raw, spec):
    # A supplementary directive changes an inquiry's remit. Counting every
    # published document as a new inquiry would overstate commissioning.
    seen = set()
    counts = Counter()
    for document in json.loads(raw):
        path = document["url"]
        if not path.startswith("/rattsliga-dokument/kommittedirektiv/") or path in seen:
            raise ValueError("Unexpected or duplicate directive URL")
        seen.add(path)
        year = date.fromisoformat(document["published"]).year
        counts[year, "All"] += 1
        if document["title"].casefold().startswith("tilläggsdirektiv"):
            counts[year, "Supplementary"] += 1
    for (year, kind), total in sorted(counts.items()):
        yield cell(dict(Kind=kind), year, "documents", total)


def applications(raw, spec):
    # Some early filings have blank online counts. Preserve the reported
    # total even where a channel has no published figure.
    for year, month, sex, age, total, paper, online in table(raw, spec):
        if online and int(total) != int(paper) + int(online):
            raise ValueError("Filing channels do not reconcile")
        for channel, value in (("All", total), ("Paper", paper), ("Online", online)):
            if value:
                axes = dict(
                    Month=spec["months"][month],
                    Sex=spec["sex"][sex],
                    Age=spec["ages"][age],
                    Channel=channel,
                )
                yield cell(axes, year, "applications", int(value))


def vehicle_debts(rows, spec):
    # The workbook includes a separate subtotal and repeated unlocated rows.
    # Only named municipalities have one identifiable row per year and charge.
    seen = set()
    totals = Counter()
    for _, row in rows:
        charge = row["D"].casefold()
        if charge == "totalt fordonsrelaterade" or row["B"] == "SAKNAS":
            continue
        year = int(row["C"])
        kind = spec["charges"][charge]
        identity = (row["A"], row["B"], year, kind)
        if identity in seen:
            raise ValueError("Repeated vehicle debt entry")
        seen.add(identity)
        totals[year, kind, "Cases", "cases"] += int(row["F"])
        totals[year, kind, "Amount", "SEK"] += int(row["G"])
    for (year, kind, metric, unit), value in sorted(totals.items()):
        yield cell(dict(Charge=kind, Statistic=metric), year, unit, value)


def eviction_cells(raw, spec):
    # Applications, completed evictions and people at risk count different
    # things. Small local counts are withheld and cannot be summed reliably.
    for county, municipality, year, *counts in table(raw, spec):
        if municipality == "SAKNAS":
            continue
        place = (
            ("County", county, county.title()),
            ("Municipality", municipality, municipality.title()),
        )
        for token, (label, unit) in zip(counts, spec["outcomes"], strict=True):
            axes = (*place, ("Outcome", label, label))
            if token == "*":
                yield axes, unit, int(year), None, "Suppressed"
            elif token:
                if not token.isdecimal():
                    raise ValueError("Unexpected eviction count")
                yield axes, unit, int(year), int(token), None


def county_enforcement(raw, spec):
    # Unallocated rows can repeat within a month. Restrict comparisons to
    # named counties and keep each suppressed count independent of the amount.
    for row in table(raw, spec):
        if spec["report"] == "refunds":
            county, year, month, *values = row
            categories = ()
        else:
            year, month, county, party, sex, *values = row
            categories = (("Party", party, party), ("Sex", sex, sex))
        if county == "SAKNAS":
            continue
        period = spec["months"][month]
        base = (
            ("County", county, county.title()),
            ("Month", period, period),
            *categories,
        )
        for token, (label, unit) in zip(values, spec["metrics"], strict=True):
            axes = (*base, ("Statistic", label, label))
            if token == "*":
                yield axes, unit, int(year), None, "Suppressed"
            elif token.isdecimal():
                yield axes, unit, int(year), int(token), None
            else:
                raise ValueError("Invalid county enforcement figure")


def enforcement(raw, spec):
    if spec["report"] in ("refunds", "exempt"):
        yield from county_enforcement(raw, spec)
        return
    if spec["report"] == "evictions":
        yield from eviction_cells(raw, spec)
        return
    if spec["report"] == "applications":
        yield from applications(raw, spec)
        return
    rows = iter(sheet(raw, 1))
    if spec["report"] == "vehicleDebts":
        if next(rows)[1] != dict(zip("ABCDEFG", spec["header"], strict=True)):
            raise ValueError("Unexpected vehicle debt columns")
        yield from vehicle_debts(rows, spec)
        return
    columns = ("A", "B", "C", "D")
    if next(rows)[1] != dict(zip(columns, spec["header"], strict=True)):
        raise ValueError("Unexpected enforcement workbook headings")
    for _, row in rows:
        first, second, third, value = (row[k] for k in columns)
        if spec["report"] == "decisions":
            # The historical dash means sex was unspecified. Retain the
            # published category instead of distributing decisions by sex.
            axes = dict(Outcome=spec["outcomes"][first], Sex=spec["sex"][third])
            yield cell(axes, second, "decisions", int(value))
        elif spec["report"] == "allowance":
            axes = dict(
                Household=spec["households"][second], Period=spec["periods"][third]
            )
            yield cell(axes, first, "SEK", int(value))
        else:
            raise ValueError("Unknown enforcement report")
