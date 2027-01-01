"""Reviewed CSV and workbook layouts for the national statistics release."""

import calendar
import csv
import hashlib
import io
import json
import re
from decimal import Decimal
from statistics import median
from xml.etree import ElementTree
from zipfile import ZipFile


def number(token):
    value = Decimal(token.strip().replace(",", "."))
    if not value.is_finite():
        raise ValueError("Non-finite observation")
    return int(value) if value == int(value) else float(value)


def table(raw, spec):
    text = io.TextIOWrapper(io.BytesIO(raw), encoding=spec["encoding"], newline="")
    reader = csv.reader(text, delimiter=spec.get("delimiter", ";"), strict=True)
    if next(reader) != spec["header"]:
        raise ValueError("Unexpected public table columns")
    for row in reader:
        if len(row) != len(spec["header"]):
            raise ValueError("Truncated row")
        yield row


def cell(axes, year, unit, value):
    coords = tuple((name, label, label) for name, label in axes.items())
    return coords, unit, int(year), value, None


def accommodation(raw, spec):
    for row in table(raw, spec):
        if row[spec["national"]] != "Riket":
            continue
        year = int(row[spec["year"]])
        kind = spec["kinds"][row[spec["kind"]]]
        axes = dict(Accommodation=kind)
        if "month" in spec:
            month = row[spec["month"]]
            # A shifted month would silently move observations between seasonal series.
            if (
                not re.fullmatch(r"0[1-9]|1[0-2]", month)
                or row[spec["period"]] != f"{year}-{month}"
            ):
                raise ValueError("Inconsistent accommodation month")
            axes["Month"] = month
        if "residence" in spec:
            label = spec["residence"][row[8]]
            if row[9] != label[0]:
                raise ValueError("Residence label changed")
            axes["Residence"] = label[1]
        if "days" in spec:
            axes["Days"] = spec["days"][row[13]]
        for metric, unit, column in spec["metrics"]:
            # Structural zero placeholders outside the reported series.
            if metric == "Revenue" and kind == "Camping" and year < 2019:
                continue
            if "rooms" in metric.lower() and kind == "Hostels" and year < 2019:
                continue
            if ("rooms" in metric.lower() or "beds" in metric.lower()) and kind in (
                "Camping",
                "Private rentals",
            ):
                continue
            if row[column]:
                yield cell(dict(axes, Metric=metric), year, unit, number(row[column]))


def vat(raw, spec):
    for row in table(raw, spec):
        if row[4] != "År" or row[0] not in spec["groups"]:
            continue
        if row[6] != "Antal momsdeklarationer" or row[3]:
            raise ValueError("Unexpected VAT reporting period")
        metric, unit = spec["metrics"][row[5]]
        group, labels = spec["groups"][row[0]]
        yield cell(
            dict(Breakdown=group, Category=labels[row[7]], Metric=metric),
            row[2],
            unit,
            number(row[8]),
        )


def build_index(files, cache, key):
    """Fingerprint each annual report without loading all reports simultaneously."""
    parts = []
    for year, item in files.items():
        if not re.fullmatch(r"20[0-9]{2}", year):
            raise ValueError("Invalid reporting year")
        sha = hashlib.sha256((cache / (key + "-" + year)).read_bytes()).hexdigest()
        parts.append(
            dict(year=year, sha256=sha, portalUri=item["portalUri"], url=item["url"])
        )
    return json.dumps(parts, sort_keys=True).encode()


def assessments(cache, key, spec):
    for year, part in spec["files"].items():
        raw = (cache / (key + "-" + year)).read_bytes()
        found = set()
        for row in table(raw, dict(spec, encoding=part["encoding"])):
            if (
                row[1:3] != ["Hela riket", ""]
                or row[4] != "Fysiska personer (samtliga)"
                or row[3] not in spec["items"]
            ):
                continue
            if row[0] != year:
                raise ValueError("Tax report year mismatch")
            found.add(row[3])
            axes = dict(Item=spec["items"][row[3]], Sex=spec["sex"][row[6]])
            for i, metric, unit in [(7, "Taxpayers", "persons"), (8, "Amount", "SEK")]:
                if row[i]:
                    yield cell(dict(axes, Metric=metric), year, unit, number(row[i]))
        if found != set(spec["items"]):
            raise ValueError("Tax item missing in " + year)


def sheet(raw, index):
    """Read only cached cells from a fixed XLSX part. Never follow workbook links."""
    with ZipFile(io.BytesIO(raw)) as archive:

        def xml(path):
            if archive.getinfo(path).file_size > 16 * 1024**2:
                raise ValueError("Oversized worksheet")
            content = archive.read(path)
            if b"<!DOCTYPE" in content:
                raise ValueError("Unexpected document type")
            return ElementTree.fromstring(content)

        strings = [
            "".join(t.text or "" for t in entry.findall(".//{*}t"))
            for entry in (
                xml("xl/sharedStrings.xml")
                if "xl/sharedStrings.xml" in archive.namelist()
                else []
            )
        ]
        for r in xml(f"xl/worksheets/sheet{index}.xml").findall(".//{*}row"):
            values = {}
            for c in r.findall("{*}c"):
                value = c.findtext("{*}v")
                if c.get("t") == "inlineStr":
                    value = "".join(t.text or "" for t in c.findall(".//{*}t"))
                if value is None:
                    continue
                col = c.attrib["r"].rstrip("0123456789")
                if c.get("t") == "s":
                    value = strings[int(value)]
                values[col] = value.strip()
            if values:
                yield int(r.attrib["r"]), values


def workbook(raw, spec):
    for block in spec["sheets"]:
        rows = dict(sheet(raw, block["index"]))
        for ref, expected in block["anchors"].items():
            col, idx = re.fullmatch("([A-Z]+)([0-9]+)", ref).groups()
            if rows[int(idx)][col] != expected:
                raise ValueError("Workbook layout changed at " + ref)
        if "columns" in block:
            for idx, row in rows.items():
                if idx < block["start"] or not row.get(block["year"]):
                    continue
                year = row[block["year"]]
                location = row["A"]
                if location in block.get("ambiguous", []):
                    location += " (" + row["B"] + ")"
                location = block.get("names", {}).get(location, location)
                for col, label, unit in block["columns"]:
                    if row.get(col):
                        yield cell(
                            dict(Location=location, Metric=label),
                            year,
                            unit,
                            number(row[col]),
                        )
        else:
            for idx, label in block["rows"].items():
                row = rows[int(idx)]
                for col, year, metric, unit in block["periods"]:
                    if rows[block["yearRow"]][col] != str(year):
                        raise ValueError("Workbook year changed")
                    if row.get(col):
                        yield cell(
                            dict(Component=label, Metric=metric),
                            year,
                            unit,
                            number(row[col]),
                        )


def flat_vintages(raw, spec):
    # Construction dates describe exposure to ageing stock. They cannot
    # establish whether the plumbing in any particular flat was replaced.
    (national,) = (row for row in table(raw, spec) if row[0] == "00")
    code, area, total, early, postwar, expansion, share = national
    counts = [int(value) for value in (total, early, postwar, expansion)]
    if area != "Riket" or min(counts) < 0 or sum(counts[1:]) > counts[0]:
        raise ValueError("Invalid national dwelling cohorts")
    if not counts[0] or round(100 * counts[3] / counts[0], 1) != float(share):
        raise ValueError("Inconsistent construction share")
    for period, count in zip(
        ("All", "Before 1951", "1951–1960", "1961–1980"), counts, strict=True
    ):
        yield cell(dict(Built=period, Statistic="Flats"), spec["year"], "flats", count)
    yield cell(
        dict(Built="1961–1980", Statistic="Share"),
        spec["year"],
        "percent",
        float(share),
    )


def travel_allowances(cache, key, spec):
    for year, part in spec["files"].items():
        raw = (cache / (key + "-" + year)).read_bytes()
        columns = dict(encoding=part["encoding"], header=spec["header"])
        for reported, destination, _, amount in table(raw, columns):
            if reported != year or not destination.strip():
                raise ValueError("Unexpected travel allowance year or destination")
            # Some names refer to another destination instead of publishing a rate.
            if amount.casefold().startswith("se "):
                continue
            yield cell(
                dict(Destination=" ".join(destination.split())),
                year,
                "SEK per day",
                int(amount),
            )


def contract_prices(raw, spec):
    rows = iter(sheet(raw, 1))
    if next(rows) != (1, spec["header"]):
        raise ValueError("Unexpected electricity comparison price columns")
    for _, row in rows:
        if row["C"] not in calendar.month_name[1:]:
            raise ValueError("Unexpected comparison price month")
        if row["A"] not in ("1", "2", "3", "4") or row["D"] not in ("2000", "20000"):
            raise ValueError("Unexpected bidding zone or annual consumption")
        for column, contract in spec["contracts"].items():
            axes = dict(
                Area="SE" + row["A"],
                Month=row["C"],
                Consumption=row["D"],
                Contract=contract,
            )
            yield cell(axes, row["B"], "öre/kWh", number(row[column]))


def housing_transfers(raw, spec):
    rows = dict(sheet(raw, 3))
    if rows[1]["A"] != spec["heading"] or rows[2] != spec["columns"]:
        raise ValueError("Unexpected housing transfer table")
    for year in range(2011, 2024):
        row = rows[5 + 2023 - year]
        if row["A"].split("[")[0] != str(year):
            raise ValueError("Unexpected housing transfer year")
        for column, label in spec["amounts"].items():
            # Footnote numbers are embedded in some amounts as well as years.
            amount = re.sub(r"\[\d+\]$", "", row[column]).replace(" ", "")
            yield cell(dict(Transfer=label), year, "thousand SEK", int(amount))


def housing_workbook(raw, spec):
    if spec.get("housingTransfers"):
        return housing_transfers(raw, spec)
    return workbook(raw, spec)


def lump_sum_tax(raw, spec):
    # The upper endpoint is inclusive. A blank upper endpoint has no ceiling.
    next_lower = {}
    # Some published wage bands have gaps. Keep those exact endpoints and
    # reject new gaps instead of assigning the preceding rate to missing income.
    gaps = {tuple(gap) for gap in spec.get("gaps", [])}
    for year, lower, upper, rate in table(raw, spec):
        expected = next_lower.get(year, 0)
        if int(lower) != expected:
            gap = (year, expected, int(lower) - 1)
            if gap not in gaps:
                raise ValueError("Unexpected withholding band")
            gaps.remove(gap)
        if not 0 <= int(rate) <= 100:
            raise ValueError("Unexpected withholding band or rate")
        if upper and int(upper) < int(lower):
            raise ValueError("Reversed withholding band")
        next_lower[year] = int(upper) + 1 if upper else None
        band = f"{lower}–{upper}" if upper else lower + "+"
        yield cell(dict(IncomeBand=band), year, "percent", int(rate))
    if gaps or any(value is not None for value in next_lower.values()):
        raise ValueError("Incomplete withholding bands")


def standard_amounts(raw, spec):
    seen = set()
    for label, amount, *_ in table(raw, spec):
        if label in seen or label not in spec["amounts"]:
            raise ValueError("Unexpected standard amount category")
        seen.add(label)
        # Domestic allowances are fixed sums. The foreign column refers to
        # destination-specific rates and cannot be expressed as a flat sum.
        for year in spec["years"]:
            yield cell(
                dict(Category=spec["amounts"][label]),
                year,
                "SEK",
                int(amount.removesuffix(" kr")),
            )
    if seen != set(spec["amounts"]):
        raise ValueError("Missing standard amount")


def tax_table(raw, spec):
    if spec.get("amounts"):
        return standard_amounts(raw, spec)
    if spec.get("lumpSum"):
        return lump_sum_tax(raw, spec)
    return vat(raw, spec)


def tax_base(cache, key, spec):
    for year, part in spec["files"].items():
        raw = (cache / (key + "-" + year)).read_bytes()
        columns = dict(encoding=part["encoding"], header=part["header"])
        seen = set()
        for row in table(raw, columns):
            if row[1] != year or row[0] in seen:
                raise ValueError("Unexpected tax base area or year")
            seen.add(row[0])
            if row[0] == spec["excluded"]:
                continue
            area = spec["areas"][row[0]]
            # Reports for 2021 and 2022 start at forecast three. Match by
            # name so the forecast horizon stays constant across editions.
            for field, stage in [
                ("Prognos 3", "Third forecast"),
                ("Slutligt utfall", "Final assessment"),
            ]:
                index = part["header"].index("Beskattningsbar inkomst " + field)
                yield cell(
                    dict(Area=area, Stage=stage),
                    year,
                    "SEK",
                    number(row[index].removesuffix(" kr").replace(" ", "")),
                )
        if seen != {*spec["areas"], spec["excluded"]}:
            raise ValueError("Incomplete tax base report")


def withholding_schedules(cache, key, files):
    for year, part in files.items():
        raw = (cache / (key + "-" + year)).read_bytes()
        next_lower = {}
        for period, column, lower, upper, rate in table(raw, part):
            if period != year:
                if period not in part.get("earlierYears", []):
                    raise ValueError("Unexpected withholding year")
                continue
            if int(lower) != next_lower.get(column, 0) or not 0 <= int(rate) <= 100:
                raise ValueError("Unexpected withholding threshold or rate")
            if upper and int(upper) < int(lower):
                raise ValueError("Reversed withholding band")
            next_lower[column] = int(upper) + 1 if upper else None
            band = f"{lower}–{upper}" if upper else lower + "+"
            yield cell(dict(Column=column, IncomeBand=band), year, "percent", int(rate))
        if next_lower != dict.fromkeys(part["columns"]):
            raise ValueError("Incomplete withholding schedule")


def account_balances(rows, year):
    """Read the December stock in whole SEK and reconcile each published subtotal."""
    if not rows[1]["A"].endswith("Milj.kr.") or rows[4] != {
        "A": f"År: {year}",
        "B": "Månad: 12",
    }:
        raise ValueError("Expected December tax balances in millions of SEK")
    groups = {
        6: ("Fysiska personer:", "Individuals"),
        10: ("varav för Löntagare", "Employees"),
        14: ("varav för Näringsidkare", "Business owners"),
        19: ("Offentliga myndigheter:", "Public authorities"),
        24: ("Juridiska personer:", "Legal entities"),
        29: ("Samtliga:", "All"),
    }
    balances = {}
    for start, (heading, group) in groups.items():
        amounts = [rows[start + offset] for offset in range(1, 4)]
        if rows[start]["A"] != heading or [row["A"] for row in amounts] != [
            "Överskott",
            "Underskott",
            "Netto",
        ]:
            raise ValueError("Unexpected tax account group or balance order")
        # Workbooks store decimal millions with small floating-point errors.
        surplus, deficit, net = [
            round(Decimal(row["B"]) * 1_000_000) for row in amounts
        ]
        if surplus < 0 or deficit > 0 or surplus + deficit != net:
            raise ValueError("Inconsistent tax account net balance")
        balances[group] = (surplus, deficit, net)
    for statistic, column in enumerate(("Surplus", "Deficit", "Net")):
        values = {group: amounts[statistic] for group, amounts in balances.items()}
        if values["Employees"] + values["Business owners"] != values["Individuals"]:
            raise ValueError("Inconsistent individual balances")
        if (
            values["Individuals"]
            + values["Legal entities"]
            + values["Public authorities"]
            != values["All"]
        ):
            raise ValueError("Inconsistent total balances")
        for group, amount in values.items():
            yield cell(dict(Category=group, Statistic=column), year, "SEK", amount)


def december_reports(cache, key, files):
    for year in files:
        raw = (cache / (key + "-" + year)).read_bytes()
        yield from account_balances(dict(sheet(raw, 1)), year)


def contribution_rows(raw, part, year):
    """Check individual contribution relief against both the charge and the sex totals."""
    groups = {"Alla": "All", "Kvinnor": "Women", "Män": "Men"}
    results = {}
    for taxpayer, sex, fee, before, after, relief, count, *_ in table(raw, part):
        if taxpayer != "Fysiska personer":
            continue
        # The 2024 regional payroll levy breakdown disagrees with its total.
        if fee in part.get("excludedFees", []):
            continue
        key = (part["fees"][fee], groups[sex])
        if key in results:
            raise ValueError("Duplicate contribution row")
        # A late correction published only the national levy reduction for 2024.
        if part.get("levyCorrection") and key == ("Payroll levy", "All"):
            if year != "2024" or before or after or count or int(relief) < 0:
                raise ValueError("Unexpected payroll levy correction")
            results[key] = (None, None, int(relief), None)
            continue
        values = tuple(map(int, (before, after, relief, count)))
        if min(values) < 0 or values[0] - values[1] != values[2]:
            raise ValueError("Inconsistent contribution reduction")
        results[key] = values
    for fee in part["fees"].values():
        if fee == "Payroll levy" and part.get("levyCorrection"):
            if [sex for name, sex in results if name == fee] != ["All"]:
                raise ValueError("Missing or unexpected levy breakdown")
            continue
        if any((fee, sex) not in results for sex in groups.values()):
            raise ValueError("Missing contribution breakdown")
        for total, women, men in zip(
            results[fee, "All"], results[fee, "Women"], results[fee, "Men"], strict=True
        ):
            if women + men != total:
                raise ValueError("Inconsistent contribution totals")
    return results


def contribution_relief(cache, key, files):
    for year, part in files.items():
        raw = (cache / (key + "-" + year)).read_bytes()
        rows = contribution_rows(raw, part, year)
        for (fee, sex), values in rows.items():
            for metric, value in zip(
                ("Before", "After", "Reduction", "People"), values, strict=True
            ):
                if value is not None:
                    unit = "persons" if metric == "People" else "SEK"
                    yield cell(
                        dict(Contribution=fee, Sex=sex, Statistic=metric),
                        year,
                        unit,
                        value,
                    )


def national_tax_lines(raw, year, part, lines):
    """Keep annual national totals separate from local rows and non-filer subsets."""
    seen = set()
    sexes = {"Alla": "All", "Kvinnor": "Women", "Män": "Men"}
    for values in table(raw, part):
        row = dict(zip(part["header"], values, strict=True))
        if row["Län"] != "Hela riket":
            continue
        if row["Kommun"] or row.get("Församling") or row.get("År", year) != year:
            raise ValueError("Unexpected national tax geography or year")
        if row.get("Körningstillfälle", "Slutligt") != "Slutligt":
            raise ValueError("Expected final tax outcomes")
        if "Typ av skattebetalare (fysiker)" in row:
            if row["Typ av skattebetalare (fysiker)"] != "Fysiska personer (samtliga)":
                continue
        item = lines.get(row[part["category"]])
        if item is None:
            continue
        sex = sexes[row["Genus"]]
        if (item, sex) in seen:
            raise ValueError("Duplicate national tax line")
        seen.add((item, sex))
        count = int(row["Antal"])
        if count < 0:
            raise ValueError("Negative national tax count")
        yield cell(dict(Item=item, Sex=sex, Statistic="Count"), year, "number", count)
        yield cell(
            dict(Item=item, Sex=sex, Statistic="Amount"),
            year,
            "SEK",
            number(row["Belopp, kr"]),
        )
    if seen != {(item, sex) for item in lines.values() for sex in sexes.values()}:
        raise ValueError("Missing national tax line")


def national_tax_reports(cache, key, spec):
    for year, part in spec["files"].items():
        raw = (cache / (key + "-" + year)).read_bytes()
        yield from national_tax_lines(raw, year, part, spec["taxLines"])


def valuation_areas(raw, year, part):
    # Reference plots and level factors describe areas, not home sales.
    # Count each area once, even where an urban area has many more properties.
    reader = csv.reader(
        io.StringIO(raw.decode(part["encoding"])),
        delimiter=part["delimiter"],
        strict=True,
    )
    header = part["header"]
    columns = next(reader)
    # The first two shop schedules quote the entire header as one CSV field.
    if part.get("quotedHeader") and len(columns) == 1:
        columns = next(csv.reader(columns, strict=True))
    if columns != header:
        raise ValueError("Unexpected valuation columns")
    seen = set()
    values = {name: [] for name in part["columns"]}
    for row in reader:
        # The 2025 building-rights file omits a trailing unused empty field
        # on its last line. All selected columns precede that field.
        if len(row) != len(header) and not (
            part.get("optionalTail") and len(row) == len(header) - 1
        ):
            raise ValueError("Truncated valuation row")
        area = row[0].replace(" ", "")
        # Rent schedules identify the assessment round in the publication
        # title. Their column years describe the building's assessed age.
        start = part["validFrom"] if "validFrom" in part else row[part["start"]]
        if not area.isdecimal() or area in seen or start != year:
            raise ValueError("Invalid area or valuation year")
        seen.add(area)
        for name, column in part["columns"].items():
            value = Decimal(row[column].replace(" ", "").replace(",", "."))
            if not value.is_finite() or value < 0:
                raise ValueError("Invalid valuation figure")
            values[name].append(value)
    if len(seen) != part["areas"]:
        raise ValueError("Incomplete valuation area coverage")
    return values


def valuation_reports(cache, key, spec):
    for year, part in spec["files"].items():
        raw = (cache / (key + "-" + year)).read_bytes()
        for name, values in valuation_areas(raw, year, part).items():
            for statistic, aggregate in [
                ("Minimum", min),
                ("Median", median),
                ("Maximum", max),
            ]:
                axes = dict(Measure=name, Statistic=statistic)
                yield cell(
                    axes, year, spec["valuation"][name], float(aggregate(values))
                )
            yield cell(
                dict(Measure=name, Statistic="Areas"), year, "areas", len(values)
            )


def tax_reports(cache, key, spec):
    if "valuation" in spec:
        return valuation_reports(cache, key, spec)
    if spec.get("taxLines"):
        return national_tax_reports(cache, key, spec)
    if spec.get("contributionRelief"):
        return contribution_relief(cache, key, spec["files"])
    if spec.get("accountBalances"):
        return december_reports(cache, key, spec["files"])
    if spec.get("schedules"):
        return withholding_schedules(cache, key, spec["files"])
    if spec.get("taxBase"):
        return tax_base(cache, key, spec)
    if spec.get("travel"):
        return travel_allowances(cache, key, spec)
    return assessments(cache, key, spec)
