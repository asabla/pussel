"""Local series use the reporting calendar and geographic scope of each publication."""

import csv
from calendar import monthrange
from collections import Counter, defaultdict
from datetime import date
from decimal import Decimal
from io import StringIO


def utility_months(raw, layout):
    """Compare like months only when every calendar day is present once."""
    days = defaultdict(dict)
    for row in csv.DictReader(StringIO(raw.decode("utf-8-sig")), delimiter=";"):
        stamp = row["Tidpunkt"]
        day = date.fromisoformat(stamp[:10])
        fuel = {"EL": "Electricity", "FJV": "District heating"}[row["Förbrukningstyp"]]
        month = days[day.year, day.month, fuel]
        usage = Decimal(row["Värde"])
        if (
            row["Nyckelkod"] != layout["district"]
            or row["Enhet"] != "kWh"
            or row["Detaljnivå"] != "Dag"
            or row["Period"] != day.strftime("%Y%m")
            or stamp != day.isoformat() + "T00:00:00+00:00"
            or day in month
            or not usage.is_finite()
            or usage < 0
        ):
            raise ValueError("Invalid daily energy observation")
        month[day] = usage

    for (year, number, fuel), readings in sorted(days.items()):
        if len(readings) != monthrange(year, number)[1]:
            continue
        label = f"{number:02}"
        axes = (
            ("District", layout["district"], layout["area"]),
            ("Energy", fuel, fuel),
            ("Month", label, label),
        )
        yield axes, "kWh", year, float(sum(readings.values())), None


def population_history(raw):
    rows = csv.reader(StringIO(raw.decode("latin-1")), delimiter=";")
    if next(rows)[0].strip() != "Befolkningsutvecklingen" or any(next(rows)):
        raise ValueError("Unexpected population report")
    if next(rows)[:2] != ["År", "Invånare"]:
        raise ValueError("Unexpected population columns")
    # The change columns refer to different intervals. Only publish observed levels.
    for period, count, _, _ in rows:
        year = int(period) if len(period) == 4 else date.fromisoformat(period).year
        if not count.isdecimal():
            raise ValueError("Invalid population")
        yield (("Area", "Håbo", "Håbo"),), "persons", year, int(count), None


def packaging_history(raw):
    rows = csv.reader(StringIO(raw.decode("utf-8-sig")), delimiter=";")
    if not next(rows)[0].startswith(
        "Insamlade mängder från återvinningsstationer"
    ) or any(next(rows)):
        raise ValueError("Unexpected packaging report")
    columns = [
        "Förpackningar, totalt",
        "Glasförpackningar",
        "Pappersförpackningar",
        "Plastförpackningar",
        "Metallförpackningar",
    ]
    if [v.strip() for v in next(rows)] != ["År", *(c + " (ton)" for c in columns), ""]:
        raise ValueError("Unexpected packaging columns")
    # A separate summary below the first blank line repeats the final year.
    for row in rows:
        if not any(row):
            break
        for label, count in zip(
            ["All", "Glass", "Paper", "Plastic", "Metal"], row[1:-1], strict=True
        ):
            if not count.isdecimal():
                raise ValueError("Invalid packaging mass")
            yield (
                (("Area", "Håbo", "Håbo"), ("Material", label, label)),
                "tonnes",
                int(row[0]),
                int(count),
                None,
            )


def local_history(raw, layout):
    return {"population": population_history, "packaging": packaging_history}[
        layout["report"]
    ](raw)


def supplier_activity(cache, key, layout):
    """Keep ledger entries, negative lines and distinct voucher numbers separate."""
    for year in layout["files"]:
        report = (cache / f"{key}-{year}").read_bytes()
        rows = csv.DictReader(StringIO(report.decode("latin-1")), delimiter=";")
        lines = Counter()
        negative = Counter()
        vouchers = defaultdict(set)
        for row in rows:
            day = date.fromisoformat(row["datum"])
            amount = Decimal(row["belopp"].replace(",", "."))
            voucher = row["verifikationsnummer"].strip()
            if (
                str(day.year) != year
                or row["kopare"] != "Varberg kommun"
                or not voucher
                or not amount.is_finite()
            ):
                raise ValueError("Unexpected ledger entry")
            lines[day.month] += 1
            negative[day.month] += amount < 0
            vouchers[day.month].add(voucher)
        if not lines:
            raise ValueError("Empty supplier report")
        for number in sorted(lines):
            month = f"{number:02}"
            for label, count, unit in (
                ("All lines", lines[number], "lines"),
                ("Negative lines", negative[number], "lines"),
                ("Distinct vouchers", len(vouchers[number]), "vouchers"),
            ):
                axes = (
                    ("Area", "Varberg", "Varberg"),
                    ("Statistic", label, label),
                    ("Month", month, month),
                )
                yield axes, unit, int(year), count, None


def supplier_totals(report, year):
    """The report includes adjustments dated outside its accounting year."""
    rows = csv.DictReader(StringIO(report.decode("utf-8-sig")), delimiter=";")
    net = Decimal(0)
    lines = negative = outside = 0
    reconciled = False
    for row in rows:
        amount = Decimal(row.pop("belopp").replace(" ", "").replace(",", "."))
        if reconciled or not amount.is_finite():
            raise ValueError("Unexpected supplier report line")
        if not any(row.values()):
            if not lines or amount != net:
                raise ValueError("Supplier report total disagrees with entries")
            reconciled = True
            continue
        if (
            row["kopare(T)"] != "Landskrona stad"
            or not row["verifikationsnummer"].strip()
        ):
            raise ValueError("Unexpected buyer or missing voucher")
        outside += date.fromisoformat(row["datum"]).year != year
        net += amount
        lines += 1
        negative += amount < 0
    if not reconciled:
        raise ValueError("Missing supplier report total")
    return {
        "Net amount": float(net),
        "Lines": lines,
        "Negative lines": negative,
        "Outside report year": outside,
    }


def supplier_reports(cache, key, layout):
    for year in layout["files"]:
        report = (cache / f"{key}-{year}").read_bytes()
        for statistic, value in supplier_totals(report, int(year)).items():
            axes = (
                ("Area", "Landskrona", "Landskrona"),
                ("Statistic", statistic, statistic),
            )
            unit = "SEK" if statistic == "Net amount" else "lines"
            yield axes, unit, int(year), value, None
