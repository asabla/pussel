"""Reported library activity and the coverage behind each total."""

from collections import defaultdict
from decimal import Decimal

import annual_public


def report_link(year, part):
    # The portal points to KB's catalogue entry. Its open data page supplies
    # one Excel export per survey year, all under the same catalogue licence.
    return (
        part["portalUri"] == "https://data.kb.se/dataset/r5zw3frhp30w5zpx"
        and part["url"] == f"https://bibstat.kb.se/export?sample_year={year}"
    )


def readings(rows, spec):
    header = next(rows)[1]
    if [header.get(col) for col in "ABC"] != ["Bibliotek", "Sigel", "Bibliotekstyp"]:
        raise ValueError("Unexpected library directory columns")
    columns = {col: code for col, code in header.items() if code in spec["measures"]}
    if len(columns) != len(spec["measures"]) or len(set(columns.values())) != len(
        columns
    ):
        raise ValueError("Missing or repeated library measure")

    seen = set()
    for _, row in rows:
        kind = row["C"]
        if kind not in spec["types"]:
            continue
        identity = row["B"]
        if not identity or identity in seen:
            raise ValueError("Repeated or empty library identifier")
        seen.add(identity)
        for col, code in columns.items():
            if row.get(col):
                amount = Decimal(row[col])
                if not amount.is_finite() or amount < 0 or amount == 99999999:
                    raise ValueError("Invalid library observation")
                if code != "Arsverke99" and amount != int(amount):
                    raise ValueError("Fractional library count")
                yield kind, code, amount


def activity(cache, key, spec):
    for year in spec["files"]:
        raw = (cache / (key + "-" + year)).read_bytes()
        yield from annual_totals(annual_public.sheet(raw, 1), year, spec)


def annual_totals(rows, year, spec):
    reports = defaultdict(list)
    for kind, code, amount in readings(rows, spec):
        reports[kind, code].append(amount)

    for kind, library in spec["types"].items():
        for code, (indicator, unit) in spec["measures"].items():
            amounts = reports[kind, code]
            # Response coverage varies by question. A reported zero counts
            # as a response. An unanswered question contributes no value.
            axes = dict(Library=library, Indicator=indicator)
            if amounts:
                yield annual_public.cell(
                    dict(axes, Statistic="Reported total"),
                    year,
                    unit,
                    float(sum(amounts)),
                )
            yield annual_public.cell(
                dict(axes, Statistic="Reporting organisations"),
                year,
                "organisations",
                len(amounts),
            )
