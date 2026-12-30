"""Reported library activity and the coverage behind each total."""

from collections import defaultdict
from decimal import Decimal
from zipfile import ZipFile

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


def loan_counts(rows):
    # The January 2023 report omits currency, so quantity moves one column.
    header = next(rows)[1]
    columns = {name: col for col, name in header.items()}
    quantity = columns.get("Antal", columns.get("Antal lån"))
    if not quantity or "Format" not in columns:
        raise ValueError("Unexpected digital library report")
    formats = {"E-bok : Accesslån": "E-book", "Ljudbok : Accesslån": "Audiobook"}
    totals = defaultdict(int)
    for _, row in rows:
        kind = row.get(columns["Format"])
        # Footer totals and separately purchased licences are not loans.
        if not kind:
            if row.get("B") or row.get("D"):
                raise ValueError("Missing loan format")
            continue
        if kind == "E-bok : Stycklicens":
            continue
        if kind not in formats:
            raise ValueError("Unknown digital loan format")
        totals[formats[kind]] += int(row[quantity])
    if set(totals) != set(formats.values()):
        raise ValueError("Incomplete digital library report")
    return totals


def check_months(year, filenames):
    months = set(
        "januari februari mars april maj juni juli augusti september oktober november december".split()
    )
    # The published February and April filenames in the 2019 archive contain these typos.
    corrections = {"februrari": "februari", "apri": "april"} if year == "2019" else {}
    for filename in filenames:
        words = (
            filename.removeprefix(year + "/")
            .removesuffix(".xlsx")
            .lower()
            .replace("_", " ")
            .replace("-", " ")
            .split()
        )
        matches = months.intersection(corrections.get(word, word) for word in words)
        if year not in words or len(matches) != 1:
            raise ValueError("Missing or repeated loan report month")
        months.difference_update(matches)
    if months:
        raise ValueError("Incomplete loan reporting year")


def digital_loans(cache, key, spec):
    for year in spec["files"]:
        totals = defaultdict(int)
        with ZipFile(cache / f"{key}-{year}") as archive:
            files = archive.infolist()
            check_months(year, archive.namelist())
            for report in files:
                if (
                    not report.filename.startswith(year + "/")
                    or not report.filename.endswith(".xlsx")
                    or report.file_size > 2_000_000
                ):
                    raise ValueError("Unexpected monthly report")
                rows = annual_public.sheet(archive.read(report), 1)
                for kind, count in loan_counts(rows).items():
                    totals[kind] += count
        for kind, count in totals.items():
            yield annual_public.cell(
                dict(Area=spec["area"], Format=kind), year, "loans", count
            )
