"""Annual airport operations, agency staffing and station measurements."""

import csv
import json
import re
from collections import defaultdict
from datetime import date
from decimal import Decimal
from xml.etree import ElementTree

import annual_public


def new_car_emissions(page, spec):
    # The same page also reports vans and earlier, incompatible driving cycles.
    tables = re.findall(
        r"Statistik över koldioxidutsläpp från personbilstrafiken (\d{4})\.?\s*"
        r"</(?:p|h2)>\s*(<table\b.*?</table>)",
        page,
        re.S,
    )
    remaining = set(range(2020, spec["through"] + 1))
    for label, fragment in tables:
        year = int(label)
        if not 2020 <= year <= spec["through"]:
            continue
        if year not in remaining:
            raise ValueError("Repeated passenger car year")
        remaining.remove(year)
        rows = ElementTree.fromstring(fragment.replace("&nbsp;", " ")).iter("tr")
        headings = [" ".join("".join(c.itertext()).split()) for c in next(rows)]
        expected = ["Typ av bil", "Antal", "Genomsnittligt koldioxidutsläpp"]
        if year >= 2023:
            expected[1] = f"Registrerade personbilar {year}"
            expected[2] += f" {year}"
        if headings != expected:
            raise ValueError("Unexpected registration or CO₂ heading")
        seen = set()
        for row in rows:
            name, count, rate = [" ".join("".join(c.itertext()).split()) for c in row]
            fuel = spec["fuels"][name]
            if fuel in seen or not re.fullmatch(r"\d+(?: \d{3})*", count):
                raise ValueError("Invalid vehicle registration row")
            seen.add(fuel)
            if not re.fullmatch(r"\d+(?:,\d+)? gram/km", rate):
                raise ValueError("Unexpected CO₂ unit or value")
            yield annual_public.cell(
                dict(Fuel=fuel, Statistic="Registrations"),
                year,
                "cars",
                int(count.replace(" ", "")),
            )
            yield annual_public.cell(
                dict(Fuel=fuel, Statistic="Mean CO₂"),
                year,
                "g CO₂/km",
                float(rate.split()[0].replace(",", ".")),
            )
        # The 2021 fuel counts differ by one car from the published total.
        if "All" not in seen or len(seen) < 2:
            raise ValueError("Missing vehicle breakdown or total")
    if remaining:
        raise ValueError("Missing WLTP year")


def vehicle_records(raw, spec):
    # The published annual scrappage totals sometimes differ from the sum of
    # the quarters. Keep the reported total and exclude incomplete years.
    page = raw.decode("utf-8")
    if spec.get("report") == "newCarEmissions":
        yield from new_car_emissions(page, spec)
        return
    if page.count("<table") != 1:
        raise ValueError("Expected one vehicle statistics table")
    start = page.index("<table")
    fragment = page[start : page.index("</table>", start) + len("</table>")]
    rows = ElementTree.fromstring(fragment).iter("tr")
    headings = [" ".join(c.itertext()).strip() for c in next(rows)]
    if headings != spec["header"]:
        raise ValueError("Unexpected vehicle statistics headings")
    for row in rows:
        cells = ["".join("".join(c.itertext()).split()) for c in row]
        if len(cells) != len(headings):
            raise ValueError("Incomplete vehicle statistics row")
        if int(cells[0]) <= spec["through"]:
            if not all(value.isdecimal() for value in cells):
                raise ValueError("Missing complete-year vehicle figure")
            yield annual_public.cell(
                dict(Record=spec["record"]), cells[0], spec["unit"], int(cells[-1])
            )


def staffing(raw, spec):
    # Other registers in the same directory have different populations and
    # reporting dates. Only the agency register provides these annual figures.
    seen = set()
    for agency, entry in json.loads(raw).items():
        register = entry.get("esv", {})
        if not {"employees", "fte"}.intersection(register):
            continue
        identity = str(register["id"])
        if identity in seen or not identity.isdecimal() or not agency.strip():
            raise ValueError("Invalid or repeated agency")
        seen.add(identity)

        for column, (label, unit) in spec["measures"].items():
            axes = (("Agency", identity, agency), ("Statistic", column, label))
            for year, value in register[column].items():
                if (
                    not re.fullmatch(r"[0-9]{4}", year)
                    or type(value) is not int
                    or value < 0
                ):
                    raise ValueError("Invalid annual staffing figure")
                yield axes, unit, int(year), value, None


def airport_totals(raw, spec, year):
    months = set()
    totals = defaultdict(int)
    for row in annual_public.table(raw, spec):
        if row[0] != year or not 1 <= int(row[2]) <= 12:
            raise ValueError("Unexpected airport reporting period")
        if row[4] not in ("Linjefart", "Charter"):
            continue

        months.add(int(row[2]))
        airport = spec["airports"][row[3]]
        direction = {"Ankomst": "Arrival", "Avgång": "Departure"}[row[10]]
        market = spec["markets"][row[6].lower()]
        # Signed corrections apply before aggregation. An unclassified route
        # contributes to the total without becoming a domestic flight.
        for metric, column in spec["measures"].items():
            value = int(row[column])
            for location in (airport, "All airports"):
                for scope in (market, "All routes"):
                    totals[location, scope, direction, metric] += value

    if len(months) != 12:
        raise ValueError("Incomplete year of scheduled and charter traffic")
    return totals


def airport_traffic(cache, key, spec):
    for year in spec["files"]:
        raw = (cache / (key + "-" + year)).read_bytes()
        totals = airport_totals(raw, spec, year)
        for (airport, route, direction, metric), value in totals.items():
            if value < 0:
                raise ValueError("Negative annual airport total")
            axes = dict(
                Airport=airport, Route=route, Direction=direction, Statistic=metric
            )
            yield annual_public.cell(axes, year, "count", value)


def annual_precipitation(raw, station):
    rows = list(csv.reader(raw.decode("utf-8-sig").splitlines(), delimiter=";"))
    if rows[1][1] != station or rows[4][:3] != [
        "Nederbördsmängd",
        "summa, 1 gång per månad",
        "millimeter",
    ]:
        raise ValueError("Unexpected precipitation station or parameter")

    months = defaultdict(dict)
    for row in rows:
        if len(row) < 5 or not re.fullmatch(r"[0-9]{4}-[0-9]{2}", row[2]):
            continue
        period = date.fromisoformat(row[2] + "-01")
        amount = Decimal(row[3])
        if not amount.is_finite() or amount < 0:
            raise ValueError("Invalid precipitation amount")
        year = months[period.year]
        if period.month in year:
            raise ValueError("Repeated precipitation month")
        year[period.month] = amount, row[4]

    points = []
    for year, readings in sorted(months.items()):
        if not 1950 <= year <= 2025 or len(readings) != 12:
            continue
        total = sum(value for value, _ in readings.values())
        flags = sorted({flag for _, flag in readings.values() if flag})
        points.append(
            dict(
                year=year, value=float(total), flag=",".join(flags) or None, samples=12
            )
        )
    if not points:
        raise ValueError("No complete precipitation years")
    return rows[1][0], points
