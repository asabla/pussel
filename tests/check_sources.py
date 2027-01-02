"""Reconcile packaged annual observations with the approved raw inputs.

Run with an import directory created by tools/release.py. Independent traversal
uses flat cell order instead of the release builder's category strides.
"""

import argparse
import csv
import gzip
import hashlib
import io
import json
import re
import sqlite3
import sys
from bisect import bisect_left
from calendar import monthrange
from collections import Counter, defaultdict
from contextlib import closing
from datetime import date, timedelta
from decimal import Decimal
from itertools import product
from pathlib import Path
from xml.etree import ElementTree
from zipfile import ZipFile

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "tools"))
import annual_public
import packages
import sweref


def wildlife_counts(layout, raw):
    counts = Counter()
    for index, row in annual_public.sheet(raw, 1):
        if index == 1:
            continue
        species = (
            layout.get("singleSpecies") or layout["species"][row[layout["animal"]]]
        )
        if "identifier" in layout:
            year = int(row["C"])
        else:
            year = (
                date(1900, 1, 1) + timedelta(days=int(row[layout["date"]]) - 2)
            ).year
        if year <= 2025:
            counts[(species,), year] += 1
    for (coords, year), count in counts.items():
        yield coords, year, count


def examination_counts(layout, raw):
    counts = defaultdict(int)
    rows = csv.DictReader(io.StringIO(raw.decode("utf-8-sig")), delimiter=";")
    for record in rows:
        found = record["Date_found"]
        if not found or not 2020 <= int(found[:4]) <= 2025:
            continue

        year = int(found[:4])
        species = layout["species"][record["Species"]]
        origin = layout["origins"][record["Source"]]
        counts[("All", "All"), year] += 1
        counts[(species, "All"), year] += 1
        counts[("All", origin), year] += 1
        counts[(species, origin), year] += 1

    for (coordinates, year), total in counts.items():
        yield coordinates, year, total


def numeric(v):
    return float(Decimal(v.replace(",", ".")))


def comparison_cells(layout, raw):
    pages = json.loads(raw)
    assert len(pages) == 12
    by_year = defaultdict(dict)
    for page in pages:
        assert page["count"] == len(page["values"])
        assert not page["next_url"] and not page["previous_url"]
        for row in page["values"]:
            if row["kpi"] != layout["indicator"]:
                continue
            for point in row["values"]:
                if point["gender"] != "T" or point["status"] or point["isdeleted"]:
                    continue
                if point["value"] is None:
                    continue
                reports = by_year[row["period"]]
                assert row["municipality"] not in reports
                reports[row["municipality"]] = point["value"]

    for year, reports in by_year.items():
        values = sorted(reports.values())
        size = len(values)
        yield ("reports",), year, size
        if layout["comparison"] == "availability":
            yield ("yes",), year, values.count(1)
        else:
            yield ("median",), year, (values[(size - 1) // 2] + values[size // 2]) / 2
            if layout["comparison"] == "facilities":
                yield ("total",), year, sum(values)


def kolada_cells(layout, raw):
    if "comparison" in layout:
        yield from comparison_cells(layout, raw)
        return
    for row in json.loads(raw)["values"]:
        assert row["municipality"] == "0000"
        if row["kpi"] != layout["indicator"]:
            continue
        for v in row["values"]:
            if layout.get("totalOnly") and v["gender"] != "T":
                continue
            if not v["status"] and not v["isdeleted"]:
                yield (v["gender"],), row["period"], v["value"]


def broadband_cells(layout, raw):
    if "mobile" in layout:
        (national,) = [
            row
            for _, row in annual_public.sheet(raw, 2)
            if row.get("A") == "Hela landet"
        ]
        assert national["B"] == "riket"
        for col, (service, loss) in layout["mobile"].items():
            yield (service, loss), 2025, round(float(Decimal(national[col]) * 100), 6)
    else:
        for index in (2, 5):
            rows = iter(annual_public.sheet(raw, index))
            _, header = next(rows)
            columns = {title: col for col, title in header.items()}
            for _, row in rows:
                assert (
                    row[columns["Sverige"]] == "Sverige"
                    and row[columns["Aggregerat på"]] == "riksnivå"
                )
                year = int(row[columns["Årtal"]])
                population = {"hushåll": "Households", "företag": "Workplaces"}[
                    row[columns["Bas"]]
                ]
                area = {
                    "glesbyggt": "Sparsely built",
                    "tätbyggt": "Densely built",
                    "total": "All",
                }[row[columns["Område"]]]
                for col, label in layout["metrics"].items():
                    if row.get(col) not in ("n.a.", None, ""):
                        yield (
                            (population, area, label),
                            year,
                            round(float(Decimal(row[col]) * 100), 6),
                        )


def senior_survey_cells(layout, raw):
    from collections import Counter

    rows = csv.reader(io.StringIO(raw.decode("utf-8-sig")), delimiter=";")
    assert next(rows) == layout["header"]
    responses = list(rows)
    for group, ages in [
        ("All", None),
        ("65–74", ["65-74 år"]),
        ("75–84", ["75-84 år"]),
        ("85+", ["85-94 år", "95 år eller äldre"]),
    ]:
        for col, (item, labels) in layout["questions"].items():
            counts = Counter(
                r[int(col)] for r in responses if ages is None or r[38] in ages
            )
            counts.pop("", None)
            yield (item, group, "Answered"), 2022, sum(counts.values())
            for answer, count in counts.items():
                yield (item, group, labels[answer]), 2022, count


def distribution_cells(layout, raw):
    # Recount the local names directly, independent of geometry and row order.
    names = [
        e.text for e in ElementTree.fromstring(raw).iterfind(".//{*}localSpeciesName")
    ]
    assert set(names) == {layout["localName"]}
    yield (layout["name"],), 2019, len(names)


def insurance_cells(layout, raw):
    for row in json.loads(raw):
        dims = row["dimensions"]
        if layout.get("diagnosisPath"):
            for level, code in zip(
                ("diagnoskapitel_kod", "diagnosavsnitt_kod", "diagnos_kod"),
                dims["kap_avs_dia"].split("/"),
                strict=True,
            ):
                assert dims[level].split("_")[0] == code
        if not layout["fixed"].items() <= dims.items():
            continue
        if "followUpYear" in layout:
            year = int(dims["ar"])
            last = 2 * (layout["followUpYear"] - year) + 1
            if int(dims["alder"]) > (min(16, last) if year <= 2013 else last):
                continue
        for metric in layout["measures"]:
            obs = row["observations"][metric]
            if obs["rojd"] is False:
                yield (
                    tuple(dims[k] for k in layout["axes"]) + (metric,),
                    int(
                        dims.get("ar") or dims.get("fod_ar") or dims["tidsperiod"][-4:]
                    ),
                    obs["value"],
                )


def worksheet_cells(layout, raw):
    if layout.get("housingTransfers"):
        for index, row in annual_public.sheet(raw, 3):
            if 5 <= index <= 17:
                for column, label in layout["amounts"].items():
                    yield (
                        (label,),
                        int(row["A"][:4]),
                        int(row[column].split("[")[0].replace(" ", "")),
                    )
        return
    yield from worksheet_blocks(layout, raw)


def worksheet_blocks(layout, raw):
    # Check the selected coordinates directly against cached worksheet values.
    for spec in layout["sheets"]:
        for index, row in annual_public.sheet(raw, spec["index"]):
            if "rows" in spec:
                if str(index) not in spec["rows"]:
                    continue
                for col, year, metric, unit in spec["periods"]:
                    if row.get(col):
                        yield (
                            (spec["rows"][str(index)], metric),
                            year,
                            numeric(row[col]),
                        )
            elif index >= spec["start"] and row.get(spec["year"]):
                name = spec.get("names", {}).get(row["A"], row["A"])
                if name in spec.get("ambiguous", []):
                    name += " (" + row["B"] + ")"
                for col, metric, unit in spec["columns"]:
                    if row.get(col):
                        yield (name, metric), int(row[spec["year"]]), numeric(row[col])


def research_cells(layout, raw):
    rows = csv.reader(io.StringIO(raw.decode("utf-16")), delimiter=";")
    next(rows)
    groups = defaultdict(list)
    for row in rows:
        if "purposes" in layout:
            if row[7]:
                groups[int(row[7][:4]), layout["purposes"][row[23]]].append(row[9])
                groups[int(row[7][:4]), "All"].append(row[9])
        else:
            allocation = row[1], Decimal(row[10])
            groups[int(row[9]), layout["sectors"][row[5]]].append(allocation)
            groups[int(row[9]), "All"].append(allocation)
    for (year, label), entries in groups.items():
        if "purposes" in layout:
            approved = entries.count("Beviljad")
            declined = entries.count("Avslagen")
            assert approved + declined == len(entries)
            yield (label, "Decisions"), year, len(entries)
            yield (label, "Approved"), year, approved
            yield (label, "Declined"), year, declined
            yield (
                (label, "Approval rate"),
                year,
                round(approved * 100 / len(entries), 6),
            )
        else:
            yield (label, "Projects"), year, len({project for project, _ in entries})
            yield (
                (label, "Allocated amount"),
                year,
                float(sum(amount for _, amount in entries)),
            )


def temperature_cells(station, rows):
    daily = defaultdict(dict)
    for row in rows:
        if row["Kvalitet"] in ("Y", "G"):
            day = date.fromisoformat(row["Representativt dygn"])
            assert day not in daily[day.year]
            daily[day.year][day] = float(row["Lufttemperatur"])
    for year, days in daily.items():
        first = date(year, 1, 1)
        length = (date(year + 1, 1, 1) - first).days
        if all(first + timedelta(days=i) in days for i in range(length)):
            values = sorted(days.values())
            yield (station, "min"), year, values[0]
            yield (station, "max"), year, values[-1]
            yield (station, "cold"), year, bisect_left(values, 0)
            yield (station, "warm"), year, length - bisect_left(values, 20)


def sunshine_cells(station, rows):
    daily = defaultdict(list)
    for row in rows:
        if row["Kvalitet"] == "G":
            seconds = int(row["Solskenstid"])
            if 0 <= seconds <= 3600:
                daily[date.fromisoformat(row["Datum"])].append(seconds)

    totals = defaultdict(list)
    for day, samples in daily.items():
        if len(samples) == 24:
            totals[day.year, day.month].append(sum(samples))

    years = defaultdict(list)
    for (year, month), days in totals.items():
        if len(days) == monthrange(year, month)[1]:
            yield (station, f"{month:02}"), year, sum(days) / 3600
            years[year].extend(days)
    for year, days in years.items():
        if len(days) == (date(year + 1, 1, 1) - date(year, 1, 1)).days:
            yield (station, "year"), year, sum(days) / 3600


def weather_cells(layout, raw):
    lines = raw.decode("utf-8-sig").splitlines()
    start = next(i for i, line in enumerate(lines) if ";Kvalitet;" in line)
    if layout["parameter"] == "22":
        for row in csv.DictReader(lines[start:], delimiter=";"):
            if row["Kvalitet"] in ("G", "Y"):
                year, month = row["Representativ månad"].split("-")
                yield (
                    (layout["station"], month),
                    int(year),
                    float(row["Lufttemperatur"]),
                )
        return
    if layout["parameter"] == "10":
        rows = csv.DictReader(lines[start:], delimiter=";")
        yield from sunshine_cells(layout["station"], rows)
        return
    if layout["parameter"] == "2":
        yield from temperature_cells(
            layout["station"], csv.DictReader(lines[start:], delimiter=";")
        )
        return
    snow = layout["parameter"] == "8"
    dates = defaultdict(list)
    for row in csv.DictReader(lines[start:], delimiter=";"):
        if row["Kvalitet"] != "G":
            continue
        value = float(row["Snödjup" if snow else "Nederbördsmängd"])
        day = row["Datum" if snow else "Representativt dygn"]
        if value >= 0:
            dates[int(day[:4])].append(value)
    station = layout["station"]
    for year, values in dates.items():
        limit = 0.1 if snow else 10
        yield (station, "days"), year, len(values)
        yield (station, "max"), year, max(values)
        yield (station, "threshold"), year, len([v for v in values if v >= limit])


def ocean_cells(layout, raw):
    samples = defaultdict(lambda: defaultdict(list))
    for line in raw.decode("utf-8-sig").splitlines()[7:]:
        if not line:
            continue
        stamp, amount, quality, depth, *_ = line.split(";")
        if quality == "G":
            samples[int(stamp[:4]), depth][stamp[:10]].append(Decimal(amount))

    for (year, depth), dates in samples.items():
        key = layout["station"], depth
        values = [value for readings in dates.values() for value in readings]
        daily = [sum(group) / len(group) for group in dates.values()]
        yield (*key, "days"), year, len(dates)
        yield (*key, "min"), year, float(min(values))
        yield (*key, "max"), year, float(max(values))
        yield (*key, "mean"), year, float(sum(daily) / len(dates))


def discharge_cells(layout, raw):
    if layout.get("parameter") == "10":
        lines = raw.decode("utf-8-sig").splitlines()
        for row in csv.DictReader(lines[6:], delimiter=";"):
            if row["Kvalitet"] == "G":
                year, month = row["Månad"].split("-")
                yield (
                    (layout["station"], month),
                    int(year),
                    float(row["Vattenföring (Månad)"]),
                )
        return

    by_year = defaultdict(dict)
    rows = raw.decode("utf-8-sig").splitlines()
    for row in rows[7:]:
        if not row:
            continue
        day, amount, quality, *_ = row.split(";")
        if quality == "G":
            by_year[int(day[:4])][day] = Decimal(amount)

    for year, calendar in by_year.items():
        if len(calendar) != 337 + monthrange(year, 2)[1]:
            continue
        station = layout["station"]
        daily = calendar.values()
        yield (station, "min"), year, float(min(daily))
        yield (station, "max"), year, float(max(daily))
        yield (station, "mean"), year, float(sum(daily) / len(daily))


def marine_cells(layout, raw):
    with ZipFile(io.BytesIO(raw)) as archive:

        def records(name):
            text = archive.read(name).decode("utf-8-sig").splitlines()
            return csv.DictReader(text, delimiter="\t", quoting=csv.QUOTE_NONE)

        dates = {row["id"]: row["eventDate"] for row in records("event.txt")}
        by_year = defaultdict(list)
        for row in records("occurrence.txt"):
            year = int(dates[row["eventID"]][:4])
            by_year[year].append(row)

    for year, rows in by_year.items():
        names = defaultdict(int)
        for row in rows:
            if row["occurrenceStatus"] in ("present", "detected"):
                names[row["scientificName"].strip()] += 1
        yield ("records", "all"), year, len(rows)
        yield ("samples", "all"), year, len({r["eventID"] for r in rows})
        yield ("names", "all"), year, len(names)
        yield ("positive", "all"), year, sum(names.values())
        for name, count in names.items():
            yield ("positive", name), year, count


def patent_cells(layout, raw):
    counts = defaultdict(int)
    with ZipFile(io.BytesIO(raw)) as archive:
        for name in archive.namelist():
            if "-documents_" not in name:
                continue
            with archive.open(name) as stream:
                for line in stream:
                    if b"<authority-file-entry>" not in line:
                        continue
                    entry = ElementTree.fromstring(line)
                    if entry.findtext("exception-code") not in {"", "M"}:
                        continue
                    reference = entry.find("publication-reference/document-id")
                    stamp = reference.findtext("date")
                    if stamp:
                        counts[reference.findtext("kind").strip(), int(stamp[:4])] += 1
    for (kind, year), total in counts.items():
        yield (kind,), year, total


def prize_cells(layout, raw):
    for prize in json.loads(raw)["nobelPrizes"]:
        category = prize["category"]["en"]
        year = int(prize["awardYear"])
        recipients = prize.get("laureates", [])
        yield (category, "Recipients"), year, len(recipients)
        yield (category, "Awards"), year, int(bool(recipients))
        if recipients:
            yield (category, "Prize amount"), year, prize["prizeAmount"]


def innovation_cells(raw):
    calls = defaultdict(set)
    for row in json.loads(raw):
        year = int(row["Publiceringsdatum"][:4])
        for label in ("All", ("Other", "Public")[row["Publik"]]):
            calls[year, label].add(row["Diarienummer"])
    for (year, label), ids in calls.items():
        yield (label,), year, len(ids)


def purchasing_cells(layout, raw, source, cache, key):
    assert source["parts"] == json.loads(raw)
    for part in source["parts"]:
        year = part["year"]
        report = (cache / (key + "-" + year)).read_bytes()
        assert hashlib.sha256(report).hexdigest() == part["sha256"]
        rows = csv.reader(
            io.StringIO(report.decode(layout["files"][year]["encoding"])), delimiter=";"
        )
        next(rows)
        responses = []
        for row in rows:
            if any(row):
                assert row[0] == year
                values = [row[i].replace(" ", "") for i in [4, 5, 7]]
                if all(v.isdigit() for v in values):
                    responses.append(list(map(int, values)))
        yield ("Respondents",), int(year), len(responses)
        for name, col in zip(
            ["Supplier invoices", "Electronic invoices", "Electronic orders"],
            zip(*responses),
            strict=True,
        ):
            yield (name,), int(year), sum(col)


def reserve_or_price_cells(layout, raw):
    if "capacityMarket" in layout:
        yield from capacity_cells(raw)
    elif "products" in layout:
        yield from activation_cells(layout, raw)
    else:
        yield from electricity_prices_cells(layout, raw)


def capacity_cells(raw):
    groups = defaultdict(list)
    for row in csv.DictReader(io.StringIO(raw.decode("utf-8-sig"))):
        year = int(row["start_time_sweden"][:4])
        group = row["bidding_zone"], row["reserve_direction"].capitalize()
        groups[year, group].append((Decimal(row["price"]), Decimal(row["volume"])))
    for (year, group), values in groups.items():
        prices, capacities = zip(*values, strict=True)
        yield (*group, "Reported hours"), year, len(values)
        yield (*group, "Mean price"), year, float(sum(prices) / len(values))
        yield (*group, "Mean capacity"), year, float(sum(capacities) / len(values))


def activation_cells(layout, raw):
    deliveries = defaultdict(list)
    for row in csv.DictReader(io.StringIO(raw.decode("utf-8-sig"))):
        year = int(row["start_time_sweden"][:4])
        if year <= 2024:
            axes = (
                row["bidding_zone"],
                layout["products"][row["reserve_product"]],
                row["reserve_direction"].capitalize(),
            )
            deliveries[year, axes].append(Decimal(row["volume"]))
    for (year, axes), values in deliveries.items():
        yield (*axes, "Energy"), year, float(sum(values))
        yield (*axes, "Reported hours"), year, len(values)


def electricity_prices_cells(layout, raw):
    import calendar

    prices = defaultdict(list)
    for row in csv.reader(io.TextIOWrapper(io.BytesIO(raw), encoding="utf-8-sig")):
        if row[3] in layout["zones"] and row[1].endswith(":00:00"):
            prices[int(row[1][:4]), layout["zones"][row[3]]].append(Decimal(row[4]))
    for (year, area), values in prices.items():
        n = len(values)
        yield (area, "Observed hours"), year, n
        yield (
            (area, "Coverage"),
            year,
            round(100 * n / (8784 if calendar.isleap(year) else 8760), 6),
        )
        yield (area, "Average price"), year, round(float(sum(values) / n), 6)
        yield (
            (area, "Negative prices"),
            year,
            round(100 * len([v for v in values if v < 0]) / n, 6),
        )
        yield (area, "Highest price"), year, float(max(values))
        yield (area, "Lowest price"), year, float(min(values))


def balance_cells(report, year):
    groups = {
        "Fysiska personer:": "Individuals",
        "varav för Löntagare": "Employees",
        "varav för Näringsidkare": "Business owners",
        "Offentliga myndigheter:": "Public authorities",
        "Juridiska personer:": "Legal entities",
        "Samtliga:": "All",
    }
    metrics = {"Överskott": "Surplus", "Underskott": "Deficit", "Netto": "Net"}
    for _, row in annual_public.sheet(report, 1):
        label = row["A"]
        if label in groups:
            category = groups[label]
        elif label in metrics:
            yield (
                (category, metrics[label]),
                int(year),
                round(Decimal(row["B"]).scaleb(6)),
            )


def schedule_cells(report, year, encoding):
    rows = csv.reader(
        io.StringIO(report.decode(encoding)),
        delimiter=";",
    )
    next(rows)
    for period, column, lower, upper, rate in rows:
        if period == year:
            yield (
                (column, lower + ("–" + upper if upper else "+")),
                int(year),
                int(rate),
            )


def relief_cells(report, year, part):
    groups = {"Alla": "All", "Kvinnor": "Women", "Män": "Men"}
    fields = {
        "Belopp före nedsättning": "Before",
        "Belopp efter nedsättning": "After",
        "Nedsatt belopp": "Reduction",
        "Antal": "People",
    }
    text = report.decode(part["encoding"])
    for row in csv.DictReader(io.StringIO(text), delimiter=";"):
        if row["Typ av skattebetalare"] == "Fysiska personer":
            if row["Avgift"] in part.get("excludedFees", []):
                continue
            fee = part["fees"][row["Avgift"]]
            for label, metric in fields.items():
                if row[label]:
                    yield (
                        (fee, groups[row["Genus"]], metric),
                        int(year),
                        int(row[label]),
                    )


def national_tax_cells(report, year, part, lines):
    rows = csv.DictReader(io.StringIO(report.decode(part["encoding"])), delimiter=";")
    assert rows.fieldnames == part["header"]
    for row in rows:
        if row["Län"] != "Hela riket" or row[part["category"]] not in lines:
            continue
        if (
            row.get("Typ av skattebetalare (fysiker)", "Fysiska personer (samtliga)")
            != "Fysiska personer (samtliga)"
        ):
            continue
        assert not row["Kommun"] and not row.get("Församling")
        assert row.get("År", year) == year
        assert row.get("Körningstillfälle", "Slutligt") == "Slutligt"
        sex = {"Alla": "All", "Män": "Men", "Kvinnor": "Women"}[row["Genus"]]
        item = lines[row[part["category"]]]
        yield (item, sex, "Count"), int(year), int(row["Antal"])
        yield (item, sex, "Amount"), int(year), numeric(row["Belopp, kr"])


def tax_base_cells(report, year, layout):
    text = report.decode(layout["files"][year]["encoding"])
    for row in csv.DictReader(io.StringIO(text), delimiter=";"):
        if row["Län"] in layout["areas"]:
            area = layout["areas"][row["Län"]]
            for label, field in [
                ("Third forecast", "Prognos 3"),
                ("Final assessment", "Slutligt utfall"),
            ]:
                amount = row["Beskattningsbar inkomst " + field]
                yield (
                    (area, label),
                    int(row["År"]),
                    float(
                        amount.removesuffix(" kr").replace(" ", "").replace(",", ".")
                    ),
                )


def valuation_cells(report, year, part):
    rows = csv.reader(
        io.StringIO(report.decode(part["encoding"])), delimiter=part["delimiter"]
    )
    header = next(rows)
    if part.get("quotedHeader"):
        header = next(csv.reader([header[0]]))
    assert header == part["header"]
    records = list(rows)
    assert len(records) == part["areas"]
    for name, index in part["columns"].items():
        values = sorted(
            Decimal(row[index].replace(" ", "").replace(",", ".")) for row in records
        )
        n = len(values)
        middle = (values[(n - 1) // 2] + values[n // 2]) / 2
        yield (name, "Areas"), int(year), n
        yield (name, "Median"), int(year), float(middle)
        yield (name, "Minimum"), int(year), float(values[0])
        yield (name, "Maximum"), int(year), float(values[-1])


def tax_reports_cells(layout, raw, source, cache, key):
    assert source["parts"] == json.loads(raw)
    for part in source["parts"]:
        year = part["year"]
        report = (cache / (key + "-" + year)).read_bytes()
        assert hashlib.sha256(report).hexdigest() == part["sha256"]
        if "valuation" in layout:
            yield from valuation_cells(report, year, layout["files"][year])
            continue
        if lines := layout.get("taxLines"):
            yield from national_tax_cells(report, year, layout["files"][year], lines)
            continue
        if layout.get("contributionRelief"):
            yield from relief_cells(report, year, layout["files"][year])
            continue
        if layout.get("accountBalances"):
            yield from balance_cells(report, year)
            continue
        if layout.get("schedules"):
            yield from schedule_cells(report, year, layout["files"][year]["encoding"])
            continue
        if layout.get("taxBase"):
            yield from tax_base_cells(report, year, layout)
            continue
        for row in csv.reader(
            io.StringIO(report.decode(layout["files"][year]["encoding"])), delimiter=";"
        ):
            if layout.get("travel"):
                if row[3].isdigit():
                    assert row[0] == year
                    yield (" ".join(row[1].split()),), int(year), int(row[3])
                continue
            if (
                row[1] == "Hela riket"
                and row[4] == "Fysiska personer (samtliga)"
                and row[3] in layout["items"]
            ):
                assert row[0] == year and not row[2]
                for col, name in [(7, "Taxpayers"), (8, "Amount")]:
                    if row[col]:
                        yield (
                            (layout["items"][row[3]], layout["sex"][row[6]], name),
                            int(year),
                            numeric(row[col]),
                        )


def tax_groups_cells(layout, raw):
    if layout.get("amounts"):
        rows = csv.reader(io.StringIO(raw.decode(layout["encoding"])), delimiter=";")
        next(rows)
        for label, value, *_ in rows:
            for year in layout["years"]:
                yield (layout["amounts"][label],), int(year), int(value.split()[0])
        return
    if layout.get("lumpSum"):
        rows = csv.reader(io.StringIO(raw.decode(layout["encoding"])), delimiter=";")
        next(rows)
        for year, lower, upper, rate in rows:
            yield (lower + ("–" + upper if upper else "+"),), int(year), int(rate)
        return
    for row in csv.reader(io.StringIO(raw.decode(layout["encoding"]))):
        if row[4] == "År" and row[0] in layout["groups"]:
            group, categories = layout["groups"][row[0]]
            yield (
                (group, categories[row[7]], layout["metrics"][row[5]][0]),
                int(row[2]),
                numeric(row[8]),
            )


def tourism_cells(layout, raw, overrides, key):
    for row in csv.reader(io.StringIO(raw.decode(layout["encoding"])), delimiter=";"):
        if row[layout["national"]] != "Riket":
            continue
        year = int(row[layout["year"]])
        kind = layout["kinds"][row[layout["kind"]]]
        if "continuation" in layout and layout["since"] <= year <= 2025:
            series_id = layout["continuation"][row[layout["kind"]]]
            assert overrides.pop((series_id, year)) == (key, int(row[layout["column"]]))
        labels = (kind,)
        if "month" in layout:
            period = date.fromisoformat(row[18] + "-01")
            assert period.year == year and period.month == int(row[17])
            labels += (f"{period.month:02}",)
        if "residence" in layout:
            labels += (layout["residence"][row[8]][1],)
        if "days" in layout:
            labels += (layout["days"][row[13]],)
        for name, _, col in layout["metrics"]:
            if not row[col]:
                continue
            if kind in ("Camping", "Private rentals") and name.split()[-1] in (
                "beds",
                "rooms",
            ):
                continue
            if year < 2019 and (
                (kind == "Hostels" and name.endswith("rooms"))
                or (kind == "Camping" and name == "Revenue")
            ):
                continue
            yield labels + (name,), year, numeric(row[col])


def grid_cells(layout, raw):
    for file in json.loads(raw):
        header, row = csv.reader(file.splitlines(), delimiter=";")
        assert row[1] == "Sweden"
        for field, (metric, scope, unit) in layout["measures"].items():
            token = row[header.index(field)]
            if token:
                factor = 100 if field.startswith("CEMI_") else 1
                yield (
                    (metric, scope),
                    int(row[0]),
                    float(Decimal(token.replace(",", ".")) * factor),
                )


def county_cells(layout, raw):
    rows = list(csv.reader(io.StringIO(raw.decode("latin1")), delimiter=";"))
    header = rows.pop(0)
    for area in layout["areas"]:
        for year in layout["years"]:
            activity = [r for r in rows if r[2] == area and int(r[1]) == year]
            assert len(activity) == len({r[0] for r in activity}) == 21
            for field in layout["stages"]:
                col = header.index(field)
                yield (area, field), year, sum(int(r[col]) for r in activity)


def patient_cells(layout, raw):
    clinics = list(csv.DictReader(io.StringIO(raw.decode("utf-8-sig"))))
    year = layout["year"]
    surveyed = [r for r in clinics if r["measurement_period"] == str(year)]
    assert len({r["hsa_id"] for r in surveyed}) == len(surveyed)
    for group in ["all", *layout["operators"]]:
        rows = [r for r in surveyed if group == "all" or r["huvudman"] == group]
        if rows:
            yield (group, "clinics"), year, len(rows)
            for column in ("invited", "answered"):
                yield (group, column), year, sum(int(r[column]) for r in rows)


def seat_cells(layout, raw):
    products = json.loads(raw)["products"]
    for year in {int(p["testDate"][:4]) for p in products}:
        tests = [p for p in products if p["testDate"].startswith(str(year))]
        for group in ["all", *layout["groups"]]:
            rows = [p for p in tests if group == "all" or p["ageGroup"] == group]
            if rows:
                yield (group, "all"), year, len(rows)
                for grade in layout["grades"]:
                    yield (
                        (group, grade),
                        year,
                        sum(p["descriptor"] == grade for p in rows),
                    )


def poll_cells(layout, raw):
    rows = list(csv.DictReader(io.StringIO(raw.decode("utf-8"))))
    for party in layout["parties"]:
        for scope in ["all", *layout["houses"]]:
            years = defaultdict(list)
            for row in rows:
                if scope != "all" and scope != row["house"]:
                    continue
                if row[party] != "NA":
                    years[int(row["PublYearMonth"].split("-")[0])].append(
                        Decimal(row[party])
                    )
            for year, values in years.items():
                mean = sum(values) / len(values)
                yield (
                    (scope, party, "mean"),
                    year,
                    float(mean.quantize(Decimal("0.0001"))),
                )
                yield (scope, party, "reports"), year, len(values)


def staffing_cells(layout, raw):
    for entry in json.loads(raw).values():
        agency = entry.get("esv", {})
        for metric in layout["measures"]:
            for year, amount in agency.get(metric, {}).items():
                yield (str(agency["id"]), metric), int(year), amount


def digital_loan_cells(layout, raw, source, cache, key):
    assert json.loads(raw) == source["parts"]
    for part in source["parts"]:
        year = part["year"]
        path = cache / f"{key}-{year}"
        assert hashlib.sha256(path.read_bytes()).hexdigest() == part["sha256"]
        totals = Counter()
        with ZipFile(path) as archive:
            for filename in archive.namelist():
                rows = annual_public.sheet(archive.read(filename), 1)
                quantity = "F" if "Valuta" in next(rows)[1].values() else "E"
                for _, row in rows:
                    if row.get("C", "").endswith("Accesslån"):
                        totals[row["C"].split()[0]] += int(row[quantity])
        for media, label in [("E-bok", "E-book"), ("Ljudbok", "Audiobook")]:
            yield (layout["area"], label), int(year), totals[media]


def library_cells(layout, raw, source, cache, key):
    assert json.loads(raw) == source["parts"]
    for part in source["parts"]:
        year = int(part["year"])
        report = (cache / f"{key}-{year}").read_bytes()
        assert hashlib.sha256(report).hexdigest() == part["sha256"]
        rows = annual_public.sheet(report, 1)
        header = next(rows)[1]
        records = [
            {header[col]: value for col, value in row.items() if col in header}
            for _, row in rows
        ]
        for kind, library in layout["types"].items():
            group = [r for r in records if r["Bibliotekstyp"] == kind]
            assert group and len({r["Sigel"] for r in group}) == len(group)
            for code, (indicator, _) in layout["measures"].items():
                amounts = [Decimal(r[code]) for r in group if r.get(code)]
                yield (
                    (library, indicator, "Reporting organisations"),
                    year,
                    len(amounts),
                )
                if amounts:
                    yield (
                        (library, indicator, "Reported total"),
                        year,
                        float(sum(amounts)),
                    )


def airport_cells(layout, raw, source, cache, key):
    assert source["parts"] == json.loads(raw)
    for part in source["parts"]:
        year = part["year"]
        report = (cache / (key + "-" + year)).read_bytes()
        assert hashlib.sha256(report).hexdigest() == part["sha256"]
        rows = csv.reader(io.StringIO(report.decode("latin1")), delimiter=";")
        assert next(rows) == layout["header"]
        totals = defaultdict(int)
        for row in rows:
            assert row[0] == year
            if row[4] in {"Linjefart", "Charter"}:
                airport = layout["airports"][row[3]]
                route = layout["markets"][row[6].lower()]
                movement = {"Ankomst": "Arrival", "Avgång": "Departure"}[row[10]]
                for metric, value in [("Passengers", row[11]), ("Seats", row[15])]:
                    totals[airport, route, movement, metric] += int(value)
        # Reconstruct the aggregate series from the individual airport totals.
        output = defaultdict(int)
        for (airport, route, movement, metric), amount in totals.items():
            for location in [airport, "All airports"]:
                for market in [route, "All routes"]:
                    output[location, market, movement, metric] += amount
        for coords, amount in output.items():
            yield coords, int(year), amount


def check_extremes(raw, series, key):
    rows = csv.reader(io.StringIO(raw.decode("utf-8-sig")), delimiter=";")
    days = {}
    for row in rows:
        if len(row) < 5 or len(row[2]) != 10 or row[2][4] != "-":
            continue
        assert row[2] not in days
        days[row[2]] = Decimal(row[3]), row[4]

    # Walk the expected dates independently, including 29 February.
    observed = {
        (item["axes"][1]["label"], p["year"]): p
        for item in series
        for p in item["points"]
    }
    count = len(observed)
    for year in range(1950, 2026):
        dates = [
            f"{year}-{month:02}-{day:02}"
            for month in range(1, 13)
            for day in range(1, monthrange(year, month)[1] + 1)
        ]
        if not days.keys() >= set(dates):
            continue
        values = sorted(days[day][0] for day in dates)
        flags = sorted({days[day][1] for day in dates})
        below_zero = bisect_left(values, 0)
        if key.startswith("SMHI-daily-19-"):
            expected = {"Minimum": float(values[0]), "Frost days": below_zero}
        else:
            expected = {
                "Maximum": float(values[-1]),
                "Ice days": below_zero,
                "Summer days": len(values) - bisect_left(values, 25),
            }

        for label, value in expected.items():
            point = observed.pop((label, year))
            assert point["value"] == value
            assert point["samples"] == len(dates)
            assert point["flag"] == ",".join(flags)
    assert not observed
    return count


def check_precipitation(raw, series):
    rows = csv.reader(raw.decode("utf-8-sig").splitlines(), delimiter=";")
    months = {
        row[2]: (Decimal(row[3]), row[4])
        for row in rows
        if len(row) >= 5 and len(row[2]) == 7 and row[2][4] == "-"
    }
    (station,) = series
    observed = {point["year"]: point for point in station["points"]}
    for year in range(1950, 2026):
        keys = [f"{year}-{month:02}" for month in range(1, 13)]
        if all(key in months for key in keys):
            point = observed.pop(year)
            assert point["samples"] == 12
            assert point["value"] == float(sum(months[k][0] for k in keys))
            flags = {months[k][1] for k in keys if months[k][1]}
            assert point["flag"] == (",".join(sorted(flags)) or None)
    assert not observed
    return len(station["points"])


def lake_status_cells(raw):
    rows = dict(annual_public.sheet(raw, 1))
    grades = dict(H="High", G="Good", M="Moderate", O="Poor", D="Bad")
    for start in (7, 27, 47):
        index = rows[start - 2]["D"].split("-")[0]
        for col, year in rows[start - 1].items():
            if not year.isdigit():
                continue
            values = [rows[n].get(col, "").upper() for n in range(start, start + 15)]
            assessed = sum(bool(v) for v in values)
            if assessed:
                yield (index, "Assessed"), int(year), assessed
                for code, label in grades.items():
                    yield (index, label), int(year), values.count(code)


def groundwater_cells(raw):
    rows = dict(annual_public.sheet(raw, 1))
    for column, label in rows[4].items():
        if column == "A":
            continue
        values = []
        year = int(label)
        for index, row in rows.items():
            if index < 5 or not row.get(column):
                continue
            value = float(row[column])
            yield ("Site " + row["A"], "Reading"), year, value
            values.append(value)

        if values:
            values.sort()
            middle = len(values) // 2
            center = (values[middle] + values[(len(values) - 1) // 2]) / 2
            yield ("Reporting sites", "Median"), year, center
            yield ("Reporting sites", "Site count"), year, len(values)


def medicine_cells(cache, key, raw):
    checksums = json.loads(raw)
    assert set(checksums) == {"current", "historic"}
    reports = defaultdict(set)
    for name, digest in checksums.items():
        path = cache / f"{key}-{name}"
        assert hashlib.sha256(path.read_bytes()).hexdigest() == digest
        for _, record in ElementTree.iterparse(path):
            if not record.tag.endswith("}MedicineShortage"):
                continue
            kind = record.findtext("{*}TypeOfShortage")
            year = int(record.findtext("{*}DateOfFirstPublication")[:4])
            notice = record.findtext("{*}MedicineShortageId")
            reports[kind, year, "All"].add(notice)
            for medicine in record.findall("{*}MedicinalProducts/{*}MedicinalProduct"):
                code = medicine.findtext("{*}ATC")
                reports[kind, year, code[0]].add(notice)
            record.clear()

    for kind, year in {(kind, year) for kind, year, _ in reports}:
        for group in ["All", *"ABCDGHJLMNPQRSV"]:
            yield (kind, group), year, len(reports[kind, year, group])


def waste_cells(layout, raw):
    rows = csv.DictReader(io.StringIO(raw.decode("utf-8-sig")), delimiter=";")
    columns = layout["columns"]
    for row in rows:
        if value := row[columns[-1]]:
            category = row[columns[2]] if len(columns) == 4 else ""
            yield (
                (row[columns[0]], layout["indicators"][category]),
                int(row["År"]),
                float(value),
            )


def boundary_cells(layout, raw):
    for feature in json.loads(raw)["features"]:
        county = feature["properties"]["name"]
        year = int(feature["properties"]["updated_at"][:4])
        points = [
            point
            for part in feature["geometry"]["coordinates"]
            for ring in part
            for point in ring
        ]
        for axis, low, high in ((0, "West", "East"), (1, "South", "North")):
            ordered = sorted(point[axis] for point in points)
            yield (county, low), year, ordered[0]
            yield (county, high), year, ordered[-1]


def projection_cells(layout, raw):
    rows = csv.reader(io.StringIO(raw.decode("utf-8-sig")))
    next(rows)
    groups = defaultdict(list)
    for _, _, year, _, age, _, sex, population, edition in rows:
        assert edition == "Prognos 2026-2035"
        groups[year, age, sex].append(Decimal(population))
    assert len(groups) == 11 * 19 * 2
    for cell, values in groups.items():
        assert len(values) == 33
        yield cell, 2025, float(sum(values))


def score_cells(layout, raw):
    header, *rows = csv.reader(io.StringIO(raw.decode("utf-8-sig")))
    assert header[1:-3] == layout["headings"]
    assert sorted(row[0] for row in rows) == ["AVERAGE", "SWE"]
    for column, score in enumerate(layout["scores"], 1):
        for row in rows:
            yield (row[0], score), layout["edition"], int(row[column])


def city_cells(layout, raw):
    if "years" in layout:
        yield from branch_cells(layout, raw)
        return
    groups = defaultdict(list)
    for row in json.loads(raw):
        labels = (
            layout["area"],
            *(row[name] for name in layout["categories"].values()),
        )
        if "count" in layout:
            yield labels, int(row[layout["year"]]), row[layout["count"]]
            continue
        if stamp := row[layout["date"]]:
            groups[labels, int(stamp[:4])].append(row.get("handlaggningstid_i_dagar"))
    for (labels, year), values in groups.items():
        size = len(values)
        if "duration" in layout:
            values.sort()
            middle = (values[(size - 1) // 2] + values[size // 2]) / 2
            yield (*labels, "Median"), year, middle
            yield (*labels, "Sample"), year, size
        else:
            yield labels, year, size


def branch_cells(layout, raw):
    for row in csv.DictReader(io.StringIO(raw.decode("utf-8-sig")), delimiter=";"):
        name = row.pop("Bibliotek")
        for heading, count in row.items():
            label, year = heading.split()
            assert label == layout["measure"]
            if count:
                yield (name,), int(year), Decimal(count)


def check_work_register(raw, series, layout, captured):
    document = json.loads(raw)
    data = document["data"].values()
    if layout["report"] == "routes":
        published = document["metadata"]["generated_at"]
        expected = {
            (area["preferred_label"], target["preferred_label"]): target["commuters"]
            for area in data
            for target in area["destinations"]
        }
    else:
        published = document["metadata"]["source_date"]
        occupations = {
            item["id"]: item
            for profile in data
            for item in profile["analysis_occupations"]
        }
        recruitment = {
            "Shortage": "brist",
            "Balance": "balans",
            "Surplus": "överskott",
            "Recruitment difficulties despite available labour": "paradox",
            "Unassessed": None,
        }
        demand = {
            "Rising": "öka",
            "Stable": "vara oförändrad",
            "Falling": "minska",
            "Unassessed": None,
        }
        expected = Counter(
            (row["recruitment_situation"], row["forecast"])
            for job in occupations.values()
            for row in job["analyses"]
            if row["region"]["name"] == "Sverige"
        )
    for item in series:
        pair = tuple(axis["code"] for axis in item["axes"])
        if layout["report"] == "outlook":
            pair = recruitment[pair[0]], demand[pair[1]]
        assert item["snapshot"] == published <= captured
        assert item["points"] == [
            dict(year=int(published[:4]), value=expected.pop(pair))
        ]
    assert not expected
    return len(series)


def check_mapped_listings(layout, raw, series, captured):
    expected = []
    if layout["format"] == "geojson":
        if "archiveMember" in layout:
            with ZipFile(io.BytesIO(raw)) as archive:
                assert archive.namelist() == [layout["archiveMember"]]
                raw = archive.read(layout["archiveMember"])
        for feature in json.loads(raw)["features"]:
            geometry = feature["geometry"]
            if geometry["type"] == "MultiPoint":
                ((lon, lat),) = geometry["coordinates"]
            else:
                lon, lat, *extra = geometry["coordinates"]
                assert extra == ([0] if layout.get("zeroElevation") else [])
            name = feature["properties"][layout["name"]] if layout.get("name") else ""
            expected.append((lat, lon, (name or "").strip()))
    else:
        records = (
            json.loads(raw)
            if layout["format"] == "json"
            else csv.DictReader(
                io.StringIO(raw.decode(layout.get("encoding", "utf-8-sig"))),
                delimiter=layout["delimiter"],
            )
        )
        for row in records:
            if not any(row.values()):
                continue
            if "point" in layout:
                pair = row[layout["point"]].split(",")
            else:
                pair = [row[layout[axis]] for axis in ("latitude", "longitude")]
            if layout.get("allowMissingPair") and pair == ["", ""]:
                continue
            if layout.get("decimalComma"):
                pair = [value.replace(",", ".") for value in pair]
            lat, lon = map(float, pair)
            if layout.get("grid") == "EPSG:3006":
                lat, lon = sweref.geographic(lat, lon)
            name = row[layout["name"]].strip() if layout.get("name") else ""
            expected.append((lat, lon, name))
    (item,) = series
    assert item["snapshot"] == captured
    assert [a["code"] for a in item["axes"]] == [layout["area"], layout["feature"]]
    assert sorted(
        (p["latitude"], p["longitude"], p["name"] or "") for p in item["locations"]
    ) == sorted(expected)
    assert item["points"] == [dict(year=int(captured[:4]), value=len(expected))]
    return 1


def utility_cells(layout, raw):
    totals = defaultdict(Decimal)
    dates = defaultdict(set)
    for row in csv.DictReader(io.StringIO(raw.decode("utf-8-sig")), delimiter=";"):
        y, m, d = map(int, row["Tidpunkt"][:10].split("-"))
        fuel = "Electricity" if row["Förbrukningstyp"] == "EL" else "District heating"
        index = y, m, fuel
        dates[index].add(d)
        totals[index] += Decimal(row["Värde"])
    for (year, month, fuel), days in dates.items():
        if days == set(range(1, monthrange(year, month)[1] + 1)):
            yield (
                (layout["district"], fuel, f"{month:02}"),
                year,
                float(totals[year, month, fuel]),
            )


def local_cells(layout, raw):
    if layout["report"] == "population":
        rows = csv.reader(io.StringIO(raw.decode("latin-1")), delimiter=";")
        for row in rows:
            if row[0][:4].isdecimal():
                yield ("Håbo",), int(row[0][:4]), int(row[1])
    else:
        rows = list(csv.reader(io.StringIO(raw.decode("utf-8-sig")), delimiter=";"))
        for index, material in enumerate(
            ("All", "Glass", "Paper", "Plastic", "Metal"), 1
        ):
            for row in rows[3:8]:
                yield ("Håbo", material), int(row[0]), int(row[index])


def supplier_report_cells(layout, raw, source, cache, key):
    assert json.loads(raw) == source["parts"]
    for part in source["parts"]:
        year = int(part["year"])
        report = (cache / f"{key}-{year}").read_bytes()
        assert hashlib.sha256(report).hexdigest() == part["sha256"]
        rows = list(
            csv.DictReader(io.StringIO(report.decode("utf-8-sig")), delimiter=";")
        )
        total = Decimal(rows.pop()["belopp"].replace(" ", "").replace(",", "."))
        amounts = [
            Decimal(r["belopp"].replace(" ", "").replace(",", ".")) for r in rows
        ]
        assert sum(amounts) == total
        yield ("Landskrona", "Net amount"), year, float(total)
        yield ("Landskrona", "Lines"), year, len(rows)
        yield ("Landskrona", "Negative lines"), year, sum(n < 0 for n in amounts)
        yield (
            ("Landskrona", "Outside report year"),
            year,
            sum(int(r["datum"][:4]) != year for r in rows),
        )


def ledger_cells(layout, raw, source, cache, key):
    assert json.loads(raw) == source["parts"]
    for part in source["parts"]:
        year = part["year"]
        report = (cache / f"{key}-{year}").read_bytes()
        assert hashlib.sha256(report).hexdigest() == part["sha256"]
        months = defaultdict(list)
        for row in csv.DictReader(io.StringIO(report.decode("latin-1")), delimiter=";"):
            assert row["datum"].startswith(year + "-")
            months[row["datum"][5:7]].append(
                (row["verifikationsnummer"], Decimal(row["belopp"].replace(",", ".")))
            )
        for month, entries in months.items():
            yield ("Varberg", "All lines", month), int(year), len(entries)
            yield (
                ("Varberg", "Negative lines", month),
                int(year),
                sum(v < 0 for _, v in entries),
            )
            yield (
                ("Varberg", "Distinct vouchers", month),
                int(year),
                len({n for n, _ in entries}),
            )


def check_local_services(raw, series, layout, captured):
    rows = list(csv.DictReader(io.StringIO(raw.decode("utf-8-sig")), delimiter=";"))
    expected = {"All": len(rows)}
    assert len({r["OBJECTID"] for r in rows}) == len(rows)
    for row in rows:
        if "skoltyp" in row:
            group = "Independent" if row["huvudman"] == "Fristående" else "Municipal"
        else:
            group = "Open" if row["Status"] == "oppen" else "Unspecified"
        expected[group] = expected.get(group, 0) + 1
    for item in series:
        area, service, group = [a["code"] for a in item["axes"]]
        assert area == "Helsingborg" and service == layout["service"]
        assert item["points"] == [
            dict(year=int(captured[:4]), value=expected.pop(group))
        ]
    assert not expected
    return len(series)


def human_case_cells(raw):
    rows = csv.reader(io.StringIO(raw.decode("utf-8-sig")), delimiter=";")
    header = next(rows)
    columns = {
        "All": "Total cases",
        "Domestic": "Domestic cases",
        "Imported": "Imported cases",
    }
    for row in rows:
        if row and row[0] == "campy_sweden_people_" + row[1]:
            for origin, field in columns.items():
                yield (origin,), int(row[1]), int(row[header.index(field)])


def vintage_cells(layout, raw):
    rows = csv.reader(io.StringIO(raw.decode("utf-8-sig")), delimiter=";")
    (national,) = (row for row in rows if row[:2] == ["00", "Riket"])
    for column, period in enumerate(
        ("All", "Before 1951", "1951–1960", "1961–1980"), 2
    ):
        yield (period, "Flats"), layout["year"], int(national[column])
    yield ("1961–1980", "Share"), layout["year"], float(national[-1])


def check_heritage(raw, series, layer, captured):
    with closing(sqlite3.connect(":memory:")) as db:
        db.deserialize(raw)
        db.execute("PRAGMA trusted_schema = OFF")
        db.execute("PRAGMA query_only = ON")
        if layer == "world":
            rows = db.execute(
                "SELECT sitename_eng, min(legalfoundationyear), count(*) FROM varldsarv_sverige_polygon GROUP BY sitename_eng"
            ).fetchall()
            expected = {
                ("All", "Sites"): len(rows),
                ("All", "Mapped parts"): sum(row[2] for row in rows),
            }
            for name, year, count in rows:
                expected[name, "Inscription year"] = year
                expected[name, "Mapped parts"] = count
        else:
            areas = db.execute(
                "SELECT skyddstyp_id,havt_skydd,count(distinct bebyggelsenummer) FROM byggnadsminnen_skyddsomraden_sverige_polygon GROUP BY 1,2"
            )
            expected = {
                (
                    "State" if kind.startswith("STATLIGT") else "Individual",
                    "Former" if former else "Current",
                ): count
                for kind, former, count in areas
            }
    for item in series:
        assert item["snapshot"] == captured
        value = expected.pop(tuple(a["code"] for a in item["axes"]))
        assert item["points"] == [dict(year=int(captured[:4]), value=value)]
    assert not expected
    return len(series)


def emission_cells(layout, raw):
    text = re.sub("<[^>]+>", "\n", raw.decode()).replace("&nbsp;", " ")
    lines = [" ".join(line.split()) for line in text.splitlines() if line.strip()]
    for year in range(2020, layout["through"] + 1):
        title = f"Statistik över koldioxidutsläpp från personbilstrafiken {year}"
        start = next(i for i, line in enumerate(lines) if line.rstrip(".") == title)
        index = start + 4
        while lines[index] in layout["fuels"]:
            fuel = layout["fuels"][lines[index]]
            yield (fuel, "Registrations"), year, int(lines[index + 1].replace(" ", ""))
            grams, unit = lines[index + 2].split()
            assert unit == "gram/km"
            yield (fuel, "Mean CO₂"), year, float(grams.replace(",", "."))
            index += 3


def vehicle_cells(layout, raw):
    if layout.get("report") == "newCarEmissions":
        yield from emission_cells(layout, raw)
        return
    body = raw.decode().split("<tbody>")[1].split("</tbody>")[0]
    for row in re.findall(r"<tr[^>]*>(.*?)</tr>", body, re.S):
        numbers = re.findall(r"<t[dh][^>]*>([^<]*)</t[dh]>", row)
        assert len(numbers) == len(layout["header"])
        year = int(numbers[0])
        if year <= layout["through"]:
            yield (layout["record"],), year, int("".join(numbers[-1].split()))


def vehicle_debt_cells(spec, raw):
    totals = Counter()
    for index, row in annual_public.sheet(raw, 1):
        if index == 1 or row["B"] == "SAKNAS" or row["D"] == "Totalt fordonsrelaterade":
            continue
        category = spec["charges"][row["D"].lower()]
        for column, metric in [("F", "Cases"), ("G", "Amount")]:
            totals[(category, metric), int(row["C"])] += int(row[column])
    for (axes, year), total in totals.items():
        yield axes, year, total


def monthly_enforcement_cells(spec, raw):
    for row in csv.DictReader(io.StringIO(raw.decode("cp1252")), delimiter=";"):
        if row["Län"] == "SAKNAS":
            continue
        axes = (row["Län"], spec["months"][row["Månad"]])
        columns = {"Decisions": "Antal beslut", "Amount": "Belopp i kronor"}
        if "Persontyp" in row:
            axes += (row["Persontyp"], row["Kön"])
            columns = {
                "Debtors": "Summa av Antal gäldenärer",
                "Cases": "Summa av Antal A-mål",
                "Amount": "Summa av Skuldbelopp",
            }
        for metric, column in columns.items():
            if row[column] != "*":
                yield (*axes, metric), int(row["År"]), int(row[column])


def monthly_totals(spec, raw):
    totals = Counter()
    for row in csv.DictReader(io.StringIO(raw.decode(spec["encoding"])), delimiter=";"):
        if spec["report"] == "publicClaims":
            respondent = spec["respondents"][row["Svarandets Typ"].lower()]
            labels = spec["months"][row["Månad"]], respondent
            year = int(row["År"])
            totals[labels + ("Cases",), year] += int(row["Antal mål"])
            totals[labels + ("Total claimed",), year] += int(
                row["Sammanlagt totalt belopp"]
            )
            totals[labels + ("Principal",), year] += int(
                row["Sammanlagt kapital belopp"]
            )
        else:
            year, month, _ = map(int, row["Försäljningsslut"].split("-"))
            label = spec["months"][str(month)]
            totals[(label, "Sales"), year] += 1
            totals[(label, "Amount paid"), year] += int(row["Betalat belopp (kr)"])
    for (labels, year), total in totals.items():
        yield labels, year, total


def enforcement_cells(spec, raw):
    if spec["report"] in ("publicClaims", "auctionSales"):
        yield from monthly_totals(spec, raw)
        return
    if spec["report"] in ("refunds", "exempt"):
        yield from monthly_enforcement_cells(spec, raw)
        return
    yield from enforcement_outcomes(spec, raw)


def enforcement_outcomes(spec, raw):
    if spec["report"] == "evictions":
        for row in csv.DictReader(io.StringIO(raw.decode("cp1252")), delimiter=";"):
            if row["Kommun"] == "SAKNAS":
                continue
            for heading, outcome in [
                ("Antal ansökningar om vräkning", "Applications"),
                ("Antal genomförda vräkningar", "Completed"),
                (" Antal personer som riskerar vräkning", "At risk"),
            ]:
                value = row.get(heading)
                if value and value != "*":
                    yield (
                        (row["Län"], row["Kommun"], outcome),
                        int(row["År"]),
                        int(value),
                    )
        return
    if spec["report"] == "vehicleDebts":
        yield from vehicle_debt_cells(spec, raw)
        return
    if spec["report"] == "applications":
        rows = csv.DictReader(io.StringIO(raw.decode("cp1252")), delimiter=";")
        for r in rows:
            axes = (
                spec["months"][r["Månad"]],
                spec["sex"][r["Kön"]],
                spec["ages"][r["Ålder"]],
            )
            for heading, channel in [
                ("Antal ansökningar", "All"),
                ("varav blankett", "Paper"),
                ("varav e-tjänst", "Online"),
            ]:
                if r[heading]:
                    yield (*axes, channel), int(r["År"]), int(r[heading])
        return
    for number, row in annual_public.sheet(raw, 1):
        if number == 1:
            continue
        if spec["report"] == "decisions":
            yield (
                (spec["outcomes"][row["A"]], spec["sex"][row["C"]]),
                int(row["B"]),
                int(row["D"]),
            )
        else:
            yield (
                (spec["households"][row["B"]], spec["periods"][row["C"]]),
                int(row["A"]),
                int(row["D"]),
            )


def directive_cells(layout, raw):
    documents = defaultdict(set)
    for row in json.loads(raw):
        year = int(row["published"][:4])
        documents[year, "All"].add(row["url"])
        if row["title"].lower().startswith("tilläggsdirektiv"):
            documents[year, "Supplementary"].add(row["url"])
    for (year, kind), urls in documents.items():
        yield (kind,), year, len(urls)


def check_nature_archive(raw, series, captured):
    with ZipFile(io.BytesIO(raw)) as z:
        (layer,) = z.infolist()
        assert layer.file_size <= 72 * 1024**2
        with z.open(layer) as stream:
            ids = {
                line.split(b'gml:id="')[1].split(b'"')[0]
                for line in stream
                if b"<ef:EnvironmentalMonitoringFacility " in line
            }
    programme = {
        "Grundvatten": "Groundwater",
        "Oceanografi_marinbiologi": "Oceanography and marine biology",
        "Provfiske": "Fish surveys",
        "Sjoar_vattendrag": "Lakes and streams",
        "Naturdata_faglar_fjarilar": "Birds and butterflies",
    }[layer.filename.removeprefix("SE_EF_StnReg_DV_").removesuffix(".gml")]
    return check_snapshot_counts(series, captured, {programme: len(ids)})


def check_local_activities(raw, series, captured):
    rows = csv.DictReader(io.StringIO(raw.decode("utf-8-sig")), delimiter=";")
    field = "typ" if "typ" in rows.fieldnames else "ServeringTill"
    counts = Counter(row[field].strip() or "Unspecified" for row in rows)
    return check_snapshot_counts(series, captured, dict(counts))


def check_transport_inventory(raw, series, captured):
    source = series[0]["sourceId"]
    totals = Counter()
    if source == "Transportstyrelsen-calendar":
        for line in raw.decode("ascii").splitlines()[2:]:
            city, year, month, day, tax = line.split(";")
            totals[month] += int(tax == "Yes")
    elif source == "Transportstyrelsen-tolls":
        rates = defaultdict(list)
        for line in raw.decode("cp1252").splitlines()[1:]:
            city, point, clock, mode, tax = line.split(";")
            rates[point].append(int(tax))
        peaks = Counter(str(max(values)) + " SEK" for values in rates.values())
        return check_snapshot_counts(series, captured, peaks)
    else:
        groups = {
            "Fartygsbefäl": "Deck officers",
            "Maskinbefäl": "Engineering officers",
            "Manskapsbehörighet": "Ratings",
        }
        for row in csv.DictReader(io.StringIO(raw.decode("utf-8-sig"))):
            if "Tillståndsgrupp" in row:
                totals[groups[row["Tillståndsgrupp"]]] += int(row["giltiga tillstånd"])
            else:
                county = row["Län"].split(" län")[0]
                totals["Unspecified" if county == "Saknas" else county] += int(
                    row["Antal Förarbevis"]
                )
    totals["All"] = sum(totals.values())
    return check_snapshot_counts(series, captured, totals)


def service_cells(plan, raw, source, cache, overrides):
    key = source["id"]
    layout = plan["layout"]
    counts = {
        "CivicTech": staffing_cells,
        "SwedishPolls": poll_cells,
        "Lansstyrelserna": county_cells,
        "Vardbetyg": patient_cells,
        "Barnsakert": seat_cells,
        "Nobel": prize_cells,
        "HydroObs": discharge_cells,
        "OceanObs": ocean_cells,
        "SMHI": weather_cells,
        "UmeaEnergi": utility_cells,
        "Habo": local_cells,
        "Umea": city_cells,
        "OpenKnowledge": score_cells,
        "Vakin": waste_cells,
        "VGR": boundary_cells,
        "Anslutna": vintage_cells,
        "Kronofogden": enforcement_cells,
        "GovernmentDocuments": directive_cells,
        "RegionSkane": projection_cells,
        "SHARK": marine_cells,
        "PRV": patent_cells,
        "Kolada": kolada_cells,
        "PTS": broadband_cells,
        "PRO": senior_survey_cells,
        "InvasiveSpecies": distribution_cells,
        "Svk": reserve_or_price_cells,
        "FK": insurance_cells,
        "SVA": examination_counts,
    }
    if plan["provider"] == "MPA":
        yield from medicine_cells(cache, key, raw)
    elif plan["provider"] == "SVA" and layout.get("survey") == "campylobacter":
        yield from human_case_cells(raw)
    elif plan["provider"] == "SVA" and layout.get("survey") == "wildlife":
        yield from wildlife_counts(layout, raw)
    elif plan["provider"] in counts:
        yield from counts[plan["provider"]](layout, raw)
    elif plan["provider"] == "HaV" and layout.get("survey") == "lakeFish":
        yield from lake_status_cells(raw)
    elif plan["provider"] == "HaV" and "heading" in layout:
        yield from groundwater_cells(raw)
    elif plan["provider"] in ("HaV", "Boverket"):
        yield from worksheet_cells(layout, raw)
    elif plan["provider"] == "Formas":
        yield from research_cells(layout, raw)
    elif plan["provider"] == "Vinnova":
        yield from innovation_cells(raw)
    elif "files" in layout:
        reports = {
            "Varberg": ledger_cells,
            "Landskrona": supplier_report_cells,
            "KB": library_cells,
            "Heby": digital_loan_cells,
            "Transportstyrelsen": airport_cells,
            "Skatteverket": tax_reports_cells,
            "Digg": purchasing_cells,
        }
        yield from reports[plan["provider"]](layout, raw, source, cache, key)
    elif plan["provider"] == "Transportstyrelsen":
        yield from vehicle_cells(layout, raw)
    elif plan["provider"] == "Skatteverket":
        yield from tax_groups_cells(layout, raw)
    elif plan["provider"] == "Tillvaxtverket":
        yield from tourism_cells(layout, raw, overrides, key)
    else:
        assert plan["provider"] == "EI"
        yield from electricity_market_cells(layout, raw)


def regional_grid_cells(layout, raw):
    for report in json.loads(raw):
        counts = Counter()
        for unit, _, _, code, year, value in list(
            csv.reader(io.StringIO(report), delimiter=";")
        )[1:]:
            if (
                code in layout["indicators"]
                and unit.startswith("RER")
                and value.strip()
            ):
                name = layout["indicators"][code]
                counts[(name, "Reporting"), int(year)] += 1
                counts[(name, "Positive"), int(year)] += int(
                    float(value.replace(",", ".")) > 0
                )
        for (labels, year), count in counts.items():
            yield labels, year, count


def electricity_market_cells(layout, raw):
    if "indicators" in layout:
        yield from regional_grid_cells(layout, raw)
        return
    if "counts" in layout:
        for report in json.loads(raw):
            columns, *rows = csv.reader(io.StringIO(report), delimiter=";")
            totals = Counter()
            for row in rows:
                scope = layout.get("network") or layout["categories"][row[4]]
                for field, name in layout["counts"].items():
                    totals[(scope, name), int(row[0])] += int(row[columns.index(field)])
            for (labels, year), total in totals.items():
                yield labels, year, total
        return
    if "contracts" not in layout:
        yield from grid_cells(layout, raw)
        return
    for index, row in annual_public.sheet(raw, 1):
        if index == 1:
            continue
        for col, contract in layout["contracts"].items():
            yield (
                ("SE" + row["A"], row["C"], row["D"], contract),
                int(row["B"]),
                float(row[col]),
            )


def csv_cells(plan, raw):
    layout = plan["csv"]
    rows = csv.reader(
        io.StringIO(raw.decode(layout["encoding"])), delimiter=layout["delimiter"]
    )
    assert next(rows) == layout["header"]
    groups = defaultdict(list)
    for row in rows:
        year = int(row[layout["year"]])
        if year > layout.get("through", 2025):
            continue
        for metric in layout["metrics"]:
            coords = []
            for axis, column in metric["labels"].items():
                name = row[column].strip() if type(column) is int else column
                coords.append(layout.get("aliases", {}).get(axis, {}).get(name, name))
            groups[tuple(coords), year].append("".join(row[metric["column"]].split()))
    for (coords, year), values in groups.items():
        if "" not in values and "*" not in values:
            yield coords, year, float(sum(map(Decimal, values)))


def migration_cells(by_source, overrides):
    # Reconcile continued all-age cells against the successor table even though
    # the public series retains the original identifier and measure codes.
    migration = {}
    for row in by_source["TAB6039"]:
        axes = {a["dimension"]: a for a in row["axes"]}
        sex = {"1+2": "TotSa", "1": "1", "2": "2"}[axes["Kon"]["code"]]
        metric = {
            "Immigrations": "0000087C",
            "Emigrations": "0000087B",
            "Net Migration": "0000087D",
        }[axes["ContentsCode"]["label"]]
        if pair := overrides.pop((row["id"], 2025), None):
            assert pair[0] == "TAB6656"
            key = (
                axes["UtInFlyttnLand"]["code"],
                "SAMT2",
                "TotSA",
                sex,
                metric,
                "2025",
            )
            assert key not in migration
            migration[key] = (
                pair[1],
                next(p["flag"] for p in row["points"] if p["year"] == 2025),
            )
    assert len(migration) == 1836
    return migration


def check_measurements(key, series, cells):
    checked = 0
    actual = {
        (tuple(a["code"] for a in s["axes"]), p["year"]): p["value"]
        for s in series
        for p in s["points"]
        if p["value"] is not None
    }
    for coords, year, value in cells:
        if 1950 <= year <= 2025 and value is not None:
            assert actual.pop((coords, year)) == value, (key, coords, year)
            checked += 1
    assert not actual, key
    return checked


def check_register_counts(raw, series, key, year):
    actual = {}
    for item in series:
        (point,) = item["points"]
        assert point["year"] == year
        actual[tuple(a["label"] for a in item["axes"])] = point["value"]
    assert len(actual) == len(series)

    if key.startswith("JobTech-"):
        relation = (
            "related"
            if key in ("JobTech-skills", "JobTech-international")
            else "narrower"
        )
        for concept in json.loads(raw)["data"]["concepts"]:
            assert actual.pop((concept["preferred_label"],)) == len(concept[relation])
        assert not actual
        return len(series)

    records = json.loads(raw)
    for (status, band), count in actual.items():
        subset = [
            row for row in records if ("Avregistrerad" in row) == (status == "Removed")
        ]
        weights = [
            Decimal(row["Max startvikt (kg)"].replace(",", ".")) for row in subset
        ]
        assert (
            count
            == {
                "All": len(weights),
                "Reported zero": weights.count(0),
                "Under 1 tonne": sum(0 < kg < 1000 for kg in weights),
                "1 to under 5.7 tonnes": sum(1000 <= kg < 5700 for kg in weights),
                "5.7 tonnes or more": sum(kg >= 5700 for kg in weights),
            }[band]
        )
    assert sum(v for (_, band), v in actual.items() if band != "All") == len(records)
    return len(series)


def check_design_temperatures(raw, series, captured):
    lines = raw.decode("utf-8-sig").splitlines()
    places = list(csv.DictReader(lines[1:], delimiter=";"))
    expected = {
        (place["Ort"], str(days)): (place, float(place[f"{days}-dygn"]))
        for place in places
        for days in range(1, 31)
    }
    assert len(places) == 310
    for row in series:
        place, value = expected.pop(tuple(axis["label"] for axis in row["axes"]))
        assert row["points"] == [dict(year=2022, value=value)]
        assert row["unit"] == "°C" and row["snapshot"] == captured
        assert row["locations"] == [
            dict(
                id=place["Ortnr"],
                name=place["Ort"],
                longitude=float(place["Longitud"]),
                latitude=float(place["Latitud"]),
            )
        ]
    assert not expected
    return len(series)


def check_biographies(raw, series):
    articles = csv.reader(io.StringIO(raw.decode("latin-1")), delimiter=";")
    next(articles)
    groups = defaultdict(list)
    for row in articles:
        for volume in ("All", row[3] or "Unassigned"):
            groups[volume].append((row[2], row[7].lower()))

    expected = {}
    for volume, entries in groups.items():
        people = [gender for kind, gender in entries if kind == "Person article"]
        totals = {
            "All persons": len(people),
            "Families": len(entries) - len(people),
            "Women": people.count("f"),
            "Men": people.count("m"),
            "Gender unspecified": people.count("-"),
        }
        for category, count in totals.items():
            if count:
                expected[volume, category] = count

    for item in series:
        selection = tuple(axis["code"] for axis in item["axes"])
        assert item["points"] == [dict(year=2023, value=expected.pop(selection))]
    assert not expected
    return len(series)


def check_school_units(raw, series, captured):
    extracts = json.loads(raw)
    forms = {
        "All": "All forms",
        "FKLASS": "Preschool class",
        "FTH": "School-age childcare",
        "OPPFTH": "Open leisure activities",
        "GR": "Compulsory school",
        "GRAN": "Adapted compulsory school",
        "SP": "Special school",
        "SAM": "Sami school",
        "GY": "Upper secondary school",
        "GYAN": "Adapted upper secondary school",
        "VUX": "Municipal adult education",
    }
    states = {
        "AKTIV": "Active",
        "VILANDE": "Dormant",
        "UPPHORT": "Closed",
        "PLANERAD": "Planned",
    }
    expected = {}
    assert extracts.keys() == forms.keys()
    for code, extract in extracts.items():
        assert extract["meta"]["extractDate"][:10] == captured
        units = extract["data"]["attributes"]
        for state, label in states.items():
            ids = {u["schoolUnitCode"] for u in units if u["status"] == state}
            expected[forms[code], label] = len(ids)
        assert sum(expected[forms[code], label] for label in states.values()) == len(
            units
        )

    for row in series:
        choices = tuple(axis["label"] for axis in row["axes"])
        assert row["unit"] == "school units"
        assert row["points"] == [
            dict(year=int(captured[:4]), value=expected.pop(choices))
        ]
    assert not expected
    return len(series)


def check_agreements(raw, series, captured):
    rows = csv.DictReader(io.StringIO(raw.decode("utf-8-sig").split("\n", 1)[1]))
    contracts = list(rows)
    areas = {item["Ramavtalsområde"].strip() for item in contracts}
    assert len(series) == 2 * (1 + len(areas))
    for row in series:
        area, statistic = (axis["label"] for axis in row["axes"])
        subset = [
            r
            for r in contracts
            if area == "All" or r["Ramavtalsområde"].strip() == area
        ]
        field, unit = {
            "Agreement numbers": ("Avtalsnummer", "agreements"),
            "Supplier organisations": ("Organisationsnummer", "organisations"),
        }[statistic]
        assert row["unit"] == unit
        assert all(r["Giltig från"] <= captured <= r["Giltig till"] for r in subset)
        count = len({r[field].strip() for r in subset})
        assert row["points"] == [dict(year=int(captured[:4]), value=count)]
    return len(series)


def check_qualifications(raw, series, captured):
    data = json.loads(raw)
    qualifications = data["kvalifikationer"]
    assert len({q["id"] for q in qualifications}) == data["total_items"]
    for row in series:
        status, level, kind = (axis["label"] for axis in row["axes"])
        matches = {
            item["id"]
            for item in qualifications
            if status in ("All", item["status"])
            and level in ("All", str(item["niva_seqf"]))
            and kind in ("All", item["kvalifikationstyp_namn"])
        }
        assert row["unit"] == "qualifications"
        assert row["points"] == [dict(year=int(captured[:4]), value=len(matches))]
    return len(series)


def check_accreditations(raw, series, captured):
    result = json.loads(raw)
    hits = result["hits"]
    disclosed = [hit["orgNumber"] for hit in hits if hit["orgNumber"]]
    total = len({hit["accNo"] for hit in hits})
    assert total == len(hits) == result["totalCount"]
    expected = {
        "Accreditations": ("accreditations", total),
        "Identified organisations": ("organisations", len(set(disclosed))),
        "Undisclosed organisation number": ("accreditations", total - len(disclosed)),
    }
    for row in series:
        unit, value = expected.pop(row["label"])
        assert row["unit"] == unit
        assert row["points"] == [dict(year=int(captured[:4]), value=value)]
    assert not expected
    return len(series)


def check_collection(raw, series, captured):
    (row,) = series
    result = ElementTree.fromstring(raw)
    assert row["label"] == result.findtext(".//{*}serviceOrganizationFull")
    assert row["unit"] == "records"
    assert row["points"] == [
        dict(year=int(captured[:4]), value=int(result.findtext("totalHits")))
    ]
    return 1


def check_specifications(raw, series, captured):
    rdf = "{http://www.w3.org/1999/02/22-rdf-syntax-ns#}"
    areas = defaultdict(set)
    for record in ElementTree.fromstring(raw):
        if record.findtext("{*}dataSpecification") == "true":
            uri = record.attrib[rdf + "about"]
            areas["All"].add(uri)
            for tag in record.findall("{*}hslomr"):
                areas[tag.attrib[rdf + "resource"].split("/")[-1]].add(uri)
    for row in series:
        assert row["unit"] == "specifications"
        assert row["points"] == [
            dict(year=int(captured[:4]), value=len(areas.pop(row["label"])))
        ]
    assert not areas
    return len(series)


def check_transit(raw, series, captured):
    identifiers = defaultdict(set)
    dates = set()
    for feature in json.loads(raw)["features"]:
        record = feature["properties"]
        identifiers[record["service_type"]].add(record["service_id"])
        dates.add(record["date_processed"])
    for row in series:
        area, mode = row["axes"]
        assert area["code"] == "Malmö" and dates == {row["snapshot"]}
        assert row["points"] == [
            dict(year=int(captured[:4]), value=len(identifiers.pop(mode["code"])))
        ]
    assert not identifiers
    return len(series)


def check_recycling(raw, series, captured):
    (row,) = series
    sites = {
        site["municipalityCode"] + ":" + site["id"]: (
            site["name"] or None,
            site["longitude"],
            site["latitude"],
        )
        for site in json.loads(raw)
    }
    assert row["snapshot"] == captured
    assert len(row["locations"]) == len(sites)
    for site in row["locations"]:
        assert sites.pop(site["id"]) == (
            site["name"],
            site["longitude"],
            site["latitude"],
        )
    assert row["points"] == [dict(year=int(captured[:4]), value=len(row["locations"]))]
    return 1


def check_food(raw, series, captured):
    codes = set(
        "PROT FAT CHO FIBT NACL WATER SUGAD SUGFR FAPU FE CA K MG NA ZN P VITC VITE VITB6 VITB12 VITD FOL SE ID ENERC".split()
    )
    expected = {}
    for entry in json.loads(raw):
        for row in entry["nutrients"]:
            if (
                row["euroFIRkod"] in codes
                and row["enhet"] != "kJ"
                and row.get("matrisenhet") == "100 g ätlig del"
                and row.get("vardetypkod") in {"LZ", "BE", "AV", "MN", "W", "MD"}
                and row.get("varde") is not None
            ):
                expected[entry["food"]["namn"], row["namn"]] = (
                    row["enhet"],
                    row["varde"],
                )
    for item in series:
        pair = tuple(axis["label"] for axis in item["axes"])
        unit, value = expected.pop(pair)
        assert item["unit"] == unit
        assert item["points"] == [dict(year=int(captured[:4]), value=value)]
    assert not expected
    return len(series)


def check_climate_factors(raw, series, captured):
    columns = {
        "Production typical": "J",
        "Production conservative": "F",
        "Transport": "G",
        "Construction waste conservative": "H",
        "Energy typical": "K",
    }
    products = {
        (row["C"], row["B"]): row
        for index, row in annual_public.sheet(raw, 1)
        if index > 1
    }
    for item in series:
        category, product, stage = (axis["label"] for axis in item["axes"])
        row = products[category, product]
        assert item["unit"] == row["I"] and item["snapshot"] == captured
        value = numeric(row.pop(columns[stage]))
        assert item["points"] == [dict(year=int(captured[:4]), value=value)]
    assert not any(row.get(c) for row in products.values() for c in columns.values())
    return len(series)


def check_training(raw, series, captured):
    pairs = {
        (
            " ".join(course["utbildningsnamn"].split()).casefold(),
            " ".join(row["modulnamn"].split()).casefold(),
        )
        for row in json.loads(raw)
        for course in row["arbetsmarknadsutbildningar_där_modulen_förekommer"]
    }
    counts = Counter(name for name, _ in pairs)
    for item in series:
        (programme,) = item["axes"]
        assert item["snapshot"] == captured
        assert item["points"] == [
            dict(
                year=int(captured[:4]), value=counts.pop(programme["label"].casefold())
            )
        ]
    assert not counts
    return len(series)


def check_snapshot_counts(series, captured, expected):
    for item in series:
        (axis,) = item["axes"]
        assert item["snapshot"] == captured
        count = expected.pop(axis["label"])
        assert item["points"] == [dict(year=int(captured[:4]), value=count)]
    assert not expected
    return len(series)


def check_art(raw, series, captured):
    records = csv.DictReader(io.StringIO(raw.decode("utf-8-sig")))
    totals = Counter(row["artform"] for row in records)
    totals["All"] = totals.total()
    return check_snapshot_counts(series, captured, totals)


def check_register(raw, series, plan, captured):
    if plan["provider"] == "HeritageBoard":
        return check_heritage(raw, series, plan["layout"]["layer"], captured)
    if plan["provider"] == "MPA":
        documents = ElementTree.fromstring(raw)
        expected = {
            "Letters": len({row.text for row in documents.iter("DokumentLänk")}),
            "Products": len({row.text for row in documents.iter("NplId")}),
            "Product links": len(documents),
        }
        return check_snapshot_counts(series, captured, expected)
    if plan["provider"] == "JobTech" and "category" in plan["layout"]:
        spec = plan["layout"]
        rows = json.loads(raw)["data"]["concepts"]
        expected = {"All": len(rows)}
        for prefix, label in spec.get("prefixes", {}).items():
            matches = sum(row[spec["code"]].startswith(prefix) for row in rows)
            if matches:
                expected[label] = expected.get(label, 0) + matches
        return check_snapshot_counts(series, captured, expected)
    if plan["layout"].get("report") == "training":
        return check_training(raw, series, captured)
    if plan["provider"] == "Arbetsformedlingen":
        return check_work_register(raw, series, plan["layout"], captured)
    if plan["provider"] == "Helsingborg":
        return check_local_services(raw, series, plan["layout"], captured)
    if "feature" in plan["layout"]:
        return check_mapped_listings(plan["layout"], raw, series, captured)
    provider = plan["provider"]
    audits = {
        "WestRegion": check_art,
        "Goteborg": check_local_activities,
        "NatureArchive": check_nature_archive,
        "Transportstyrelsen": check_transport_inventory,
        "KSamsok": check_collection,
        "EHealth": check_specifications,
        "Swedac": check_accreditations,
        "Avropa": check_agreements,
        "MYH": check_qualifications,
        "Skolverket": check_school_units,
        "FoodAgency": check_food,
        "CivicTech": check_recycling,
        "Malmo": check_transit,
    }
    if series[0]["sourceId"] == "Boverket-climate":
        return check_climate_factors(raw, series, captured)
    if series[0]["sourceId"] == "CivicTech-aircraft":
        return check_register_counts(
            raw, series, "CivicTech-aircraft", int(captured[:4])
        )
    if provider in audits:
        return audits[provider](raw, series, captured)
    if provider == "Riksarkivet":
        return check_biographies(raw, series)

    key = series[0]["sourceId"]
    if provider == "JobTech":
        return check_register_counts(raw, series, key, int(captured[:4]))

    return check_csv_register(raw, series, provider, captured)


def check_csv_register(raw, series, provider, captured):
    actual = {}
    for item in series:
        (point,) = item["points"]
        assert point["year"] == int(captured[:4])
        actual[tuple(a["code"] for a in item["axes"])] = point["value"]
    assert len(actual) == len(series)
    rows = raw.decode("utf-8-sig").splitlines()
    if provider == "Skjutsgruppen":
        measures = (
            "Offered trips",
            "Requested trips",
            "Offered seats",
            "Requested seats",
            "Distance",
            "Distance per trip",
        )
        for county, local, *values in list(csv.reader(rows))[2:]:
            if not local:
                for measure, value in zip(measures, values, strict=True):
                    assert actual.pop((county, measure)) == int(value)
    else:
        assert provider == "Snusjakten"
        groups = defaultdict(list)
        for product in csv.DictReader(rows):
            for size in {"All", product["format"].strip() or "Unspecified"}:
                groups[size].append(Decimal(product["mg_per_pouch"]))
        for size, amounts in groups.items():
            amounts.sort()
            middle = len(amounts) // 2
            center = (amounts[middle] + amounts[~middle]) / 2
            assert actual.pop((size, "Median content")) == float(center)
            assert actual.pop((size, "Listings")) == len(amounts)
    assert not actual
    return len(series)


def check_sites(raw, series, host):
    collection = json.loads(raw)
    assert collection["numberMatched"] == len(collection["features"])
    expected = {}
    for feature in collection["features"]:
        properties = feature["properties"]
        assert properties["datahost_id"] == host and properties["classified"] is False
        if feature["geometry"] is not None:
            identity = properties["uuid"]
            assert identity not in expected
            expected[identity] = (
                feature["geometry"]["coordinates"],
                properties["name"],
            )

    (row,) = series
    assert row["snapshot"] == collection["timeStamp"][:10]
    assert row["points"] == [dict(year=int(row["snapshot"][:4]), value=len(expected))]
    for site in row["locations"]:
        assert expected.pop(site["id"]) == (
            [site["longitude"], site["latitude"]],
            site["name"],
        )
    assert not expected
    return 1


def check_averages(source, raw, series):
    samples = {}
    if source["provider"] == "SMHI":
        for row in csv.reader(raw.decode("utf-8-sig").splitlines(), delimiter=";"):
            if len(row) >= 5 and len(row[2]) == 7 and row[2][4] == "-":
                samples[row[2]] = float(row[3])
    else:
        samples = {r["date"]: r["value"] for r in json.loads(raw)}

    checked = 0
    assert len(series) == 1
    for p in series[0]["points"]:
        values = [
            value for dt, value in samples.items() if dt.startswith(str(p["year"]))
        ]
        assert (
            len(values) == p["samples"]
            and abs(p["value"] - sum(values) / len(values)) <= 0.00000051
        )
        checked += 1
    return checked


def calendar_year(axis, labels, code, provider, period=None):
    if axis == "Skuldberäkningsdatum":
        year, month, day = labels[code].split("-")
        expected = ("12", "31") if period == "repaymentReview" else ("01", "01")
        assert (month, day) == expected
        return int(year)

    if axis == "Läsår":
        start, end = labels[code].split("/")
        assert provider == "CSN" and int(end) == int(start) + 1
        return int(end)

    if axis == "Period":
        start, end = code.split("-")
        assert provider == "FOHM" and int(end) == int(start) + 1
        if period == "decemberToNovember":
            assert labels[code] == f"1 dec {start} - 30 nov {end}"
        else:
            assert period == "julyToJune"
            assert labels[code] == f"1 juli {start} - 30 juni {end}"
        return int(end)

    if period in ("incomeTransition", "incomeRetention"):
        separator = "/" if period == "incomeTransition" else "-"
        end = int(labels[code].split(separator)[1])
        assert code == labels[code] == f"{end - 5}{separator}{end}"
        return end
    if provider == "SCB" and "/" in labels[code]:
        if period == "calendarSuffix":
            year = int(code.split("/")[0])
            assert labels[code] == f"{year}/{year % 100:02d}"
            return year
        start, end = labels[code].split("/")
        assert str(int(start) + 1)[-len(end) :] == end and len(end) in (2, 4)
        return int(start) + 1
    if provider in ("FOHM", "SCB") and "-" in labels[code]:
        start, end = labels[code].split("-")
        spans = (1, 3, 4) if provider == "FOHM" else (0, 1, 2)
        expected = {
            "fourYear": (3,),
            "fiveYear": (4,),
            "sevenYear": (6,),
            "singleYearInterval": (0,),
        }
        assert int(end) - int(start) in expected.get(period, spans)
        return int(end)
    if provider in ("Courts", "SLU"):
        return int(labels[code])
    return int(code)


def published_periods(key, time_labels):
    periods = {label.upper(): code for code, label in time_labels.items()}
    if key == "CSN-SURGSVA01a" and "2021 HÁLVÅR 2" in periods:
        assert "2021 HALVÅR 2" not in periods
        periods["2021 HALVÅR 2"] = periods.pop("2021 HÁLVÅR 2")
    return periods


def source_period(time, period, year, coords, periods, years):
    """Reconstruct the original column independently of the importer's offsets."""
    if period == "halfYear":
        separator = "H" if time == "Tid" else " HALVÅR "
        return periods[f"{year}{separator}{coords['Half']}"]
    if time == "År och kvartal":
        return periods[f"{year} KVARTAL {coords['Quarter']}"]
    if period == "quarterly":
        return periods[f"{year}K{coords['Quarter']}"]
    if time == "Dag":
        day = coords["CalendarDay"]
        return periods[f"{year}-{day[:2]}-{day[2:]}"]
    if period == "daily":
        return f"{year}D{coords['CalendarDay']}"
    if time == "Vecka":
        code = periods[f"V {int(coords['Week'])}"]
        assert code == f"{year}W{coords['Week']}"
        return code
    if time == "År och vecka":
        return periods[f"{year} V {int(coords['Week'])}"]
    if period == "weekly":
        return f"{year}V{coords['Week']}"
    if period == "monthly":
        return f"{year}M{coords['Month']}"
    return years[year]


def check_table(source, raw, series, plan, migration):
    key = source["id"]
    table = json.loads(raw)
    dims = table["id"]
    time = next(
        k
        for k in dims
        if k
        in (
            "Tid",
            "time",
            "Kalenderår",
            "Kalenderhalvår",
            "Studiehalvår",
            "Studieår",
            "Läsår",
            "Skuldberäkningsdatum",
            "Dag",
            "Säsong",
            "År och vecka",
            "År och kvartal",
            "År och månad",
            "Månad",
            "År",
            "Betalningsår",
            "Inbetalningsår",
            "Barnets födelseår",
        )
        # In citizenship tables Period selects a part of the year given by Tid.
        or (k == "Period" and source["provider"] == "FOHM")
        or (k == "Vecka" and key == "FOHM-zPCRtestVhist")
        or k.startswith("År (")
    )
    time_labels = table["dimension"][time]["category"]["label"]
    subannual = plan.get("period") in (
        "monthly",
        "quarterly",
        "halfYear",
        "weekly",
        "daily",
    )
    periods = published_periods(key, time_labels)
    years = (
        {}
        if subannual
        else {
            calendar_year(
                time, time_labels, code, source["provider"], plan.get("period")
            ): code
            for code in time_labels
        }
    )
    indexes = [table["dimension"][dim]["category"]["index"] for dim in dims]

    actual = migration.copy() if key == "TAB6656" else {}
    for item in series:
        coords = {a["dimension"]: a["code"] for a in item["axes"]}
        for p in item["points"]:
            if "publication" in p:
                continue
            coords[time] = source_period(
                time, plan.get("period"), p["year"], coords, periods, years
            )
            location = tuple(coords[d] for d in dims)
            assert location not in actual
            actual[location] = p["value"], p["flag"]

    checked = 0
    values = table["value"]
    for i, coords in enumerate(
        product(*(sorted(index, key=index.get) for index in indexes))
    ):
        code = coords[dims.index(time)]
        year = (
            int(code[:4] if time == "Vecka" else time_labels[code][:4])
            if subannual
            else calendar_year(
                time, time_labels, code, source["provider"], plan.get("period")
            )
        )
        if not 1950 <= year <= plan.get("throughYear", 2025) or any(
            coords[dims.index(a)] not in accepted
            for a, accepted in plan.get("slice", {}).items()
        ):
            continue
        value = values[i] if isinstance(values, list) else values.get(str(i))
        if value is not None or coords in actual:
            assert actual.pop(coords) == (value, table.get("status", {}).get(str(i))), (
                key,
                coords,
            )
            checked += value is not None
    assert not actual
    return checked


def movement_totals(series, measure):
    totals = defaultdict(int)
    for row in series:
        codes = {axis["dimension"]: axis["code"] for axis in row["axes"]}
        if codes["ContentsCode"] != measure:
            continue
        population = codes["Kon"], codes["Alder"], codes["NationellBakgrund"]
        for point in row["points"]:
            if point["value"] is not None:
                totals[population, point["year"]] += point["value"]
    return totals


def check_migration_histories(by_source):
    # The all-fields option in the history tables returns zeros. The detailed
    # education fields must account for the moves in each population and year.
    if "TAB4003" not in by_source:
        return
    for direction, histories in [
        ("UF0506M7", [("TAB4004", "UF0506IE"), ("TAB4005", "UF0506I1")]),
        ("UF0506M8", [("TAB4006", "UF0506UE"), ("TAB4007", "UF0506U1")]),
    ]:
        expected = movement_totals(by_source["TAB4003"], direction)
        assert sum(expected.values()) > 0, direction
        for key, measure in histories:
            if key in by_source:
                assert movement_totals(by_source[key], measure) == expected, key


def check_occupation_alignment(root, cache):
    """Ensure every shared occupation label represents the same SSYK code."""
    labels = json.loads((root / "tools/bindings/labels.json").read_text())
    titles = labels["JobTech-titles"]["Occupation"]
    assert titles == labels["JobTech-skills"]["Occupation"]
    assert titles == labels["JobTech-international"]["Occupation"]

    occupations = json.loads((cache / "JobTech-titles").read_bytes())["data"][
        "concepts"
    ]
    codes = {
        titles[row["preferred_label"]]: row["ssyk_code_2012"] for row in occupations
    }
    assert len(codes) == len(occupations)
    pay = labels["TAB5696"]["Yrke2012"]
    for title, code in codes.items():
        # Management levels differ. Never infer a salary from a similar title.
        if code in pay:
            assert pay[code] == title
        else:
            assert title not in pay.values()


def read_additions(path, previous, plans):
    # Skip historical rows in a streaming pass. A missing input must fail
    # reconciliation even when the candidate contains no rows for it.
    rows = packages.read_panel(path)
    header = next(rows)
    assert all(plans.get(key) == plan for key, plan in previous.items())
    assert {source["id"] for source in header["sources"]} == plans.keys()
    keys = plans.keys() - previous.keys()
    assert keys
    sources = [s for s in header["sources"] if s["id"] in keys]
    series = [row for row in rows if row["sourceId"] in keys]
    assert {row["sourceId"] for row in series} == keys
    return dict(retrieved=header["retrieved"], sources=sources, series=series)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("cache", type=Path)
    parser.add_argument(
        "--since",
        type=Path,
        help="Reconcile independent additions since this previous sources.json",
    )
    args = parser.parse_args()
    cache = args.cache
    root = Path(__file__).resolve().parents[1]
    plans = json.loads((root / "tools" / "sources.json").read_text())
    path = root / "Data" / "national.json.gz"
    if args.since:
        data = read_additions(path, json.loads(args.since.read_text()), plans)
    else:
        with gzip.open(path) as f:
            data = json.load(f)
        assert (
            hashlib.sha256((cache / "all.rdf").read_bytes()).hexdigest()
            == data["sha256"]
        )
        check_occupation_alignment(root, cache)

    reconcile(data, plans, cache, additions_only=bool(args.since))


def reconcile(data, plans, cache, *, additions_only):
    overrides = {
        (s["id"], p["year"]): (p["publication"], p["value"])
        for s in data["series"]
        for p in s["points"]
        if "publication" in p
    }
    by_source = defaultdict(list)
    for row in data["series"]:
        by_source[row["sourceId"]].append(row)
    check_migration_histories(by_source)
    migration = {} if additions_only else migration_cells(by_source, overrides)

    checked = len(overrides)
    for source in data["sources"]:
        key = source["id"]
        raw = (cache / key).read_bytes()
        assert hashlib.sha256(raw).hexdigest() == source["sha256"]
        series = by_source[key]
        plan = plans[key]

        if source["provider"] == "NV":
            checked += check_sites(raw, series, plan["layout"]["host"])
        elif key == "Boverket-winter":
            checked += check_design_temperatures(raw, series, data["retrieved"])
        elif plan.get("layout", {}).get("snapshot"):
            checked += check_register(
                raw, series, plan, source.get("retrieved", data["retrieved"])
            )
        elif "layout" in plan:
            cells = service_cells(plan, raw, source, cache, overrides)
            checked += check_measurements(key, series, cells)
        elif "csv" in plan:
            checked += check_measurements(key, series, csv_cells(plan, raw))
        elif key.startswith("SMHI-daily-"):
            checked += check_extremes(raw, series, key)
        elif key.startswith("SMHI-rain-"):
            checked += check_precipitation(raw, series)
        elif source["provider"] in ("SMHI", "Riksbank"):
            checked += check_averages(source, raw, series)
        else:
            checked += check_table(source, raw, series, plan, migration)

    assert not overrides
    assert checked == sum(
        p["value"] is not None for s in data["series"] for p in s["points"]
    )
    print(
        "Reconciled",
        checked,
        "numeric observations from",
        len(data["sources"]),
        "inputs",
    )


if __name__ == "__main__":
    main()
