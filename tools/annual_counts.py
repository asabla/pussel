"""Count reviewed records at their published grain before forming annual totals."""

import csv
import io
import json
import re
from collections import Counter, defaultdict
from datetime import date
from decimal import Decimal


def read_rows(raw, spec):
    text = raw.decode(spec["encoding"])
    reader = csv.DictReader(
        io.StringIO(text, newline=""), delimiter=spec["delimiter"], strict=True
    )
    if reader.fieldnames != spec["header"]:
        raise ValueError("Unexpected columns")
    for row in reader:
        if None in row or None in row.values():
            raise ValueError("Incomplete record")
        yield row


def county_cases(raw, spec):
    # A missing county would make an apparently national count too small.
    groups = defaultdict(dict)
    for row in read_rows(raw, spec):
        area = row["Verksamhetsområde"]
        if area not in spec["areas"]:
            continue
        county = row["lan"]
        group = groups[area, int(row["ar"])]
        if county in group:
            raise ValueError("Duplicate county in an annual activity")
        group[county] = row

    for area, label in spec["areas"].items():
        for year in spec["years"]:
            group = groups[area, year]
            if set(group) != set(spec["counties"]):
                raise ValueError(f"Incomplete county coverage for {area} in {year}")
            for field, stage in spec["stages"].items():
                amounts = [row[field].strip() for row in group.values()]
                if not all(token.isdecimal() for token in amounts):
                    raise ValueError(f"Missing or invalid case count for {area}")
                axes = (("Activity", area, label), ("Stage", field, stage))
                yield axes, "cases", year, sum(map(int, amounts)), None


def patient_survey(raw, spec):
    # The file also covers clinics without a survey and later access statistics.
    # Only the published survey period defines the year of a response.
    seen = set()
    totals = defaultdict(Counter)
    for row in read_rows(raw, spec):
        if not row["measurement_period"]:
            if row["invited"] or row["answered"]:
                raise ValueError("Survey counts without a period")
            continue
        key = row["hsa_id"]
        if row["measurement_period"] != str(spec["year"]) or not key or key in seen:
            raise ValueError("Unexpected survey period or duplicate clinic")
        seen.add(key)
        operator = row["huvudman"]
        if operator not in spec["operators"]:
            raise ValueError("Unknown clinic operator")
        invited, answered = int(row["invited"]), int(row["answered"])
        if not 0 <= answered <= invited:
            raise ValueError("Invalid patient survey counts")
        for group in (operator, "all"):
            totals[group].update(clinics=1, invited=invited, answered=answered)

    for group, counts in totals.items():
        name = "All" if group == "all" else spec["operators"][group]
        for field, value in counts.items():
            label, unit = spec["measures"][field]
            axes = (("Operator", group, name), ("Statistic", field, label))
            yield axes, unit, spec["year"], value, None


def seat_tests(raw, spec):
    data = json.loads(raw)
    if len(data["products"]) != data["totalProducts"]:
        raise ValueError("Incomplete test compilation")

    counts = defaultdict(Counter)
    seen = set()
    for product in data["products"]:
        month = date.fromisoformat(product["testDate"] + "-01")
        key = product["fullName"], month
        if key in seen:
            raise ValueError("Duplicate seat test")
        seen.add(key)
        group, grade = product["ageGroup"], product["descriptor"]
        if group not in spec["groups"] or grade not in spec["grades"]:
            raise ValueError("Unrecognised seat group or rating")
        for category in ("all", group):
            counts[month.year, category][grade] += 1

    # Zero applies only inside a group with tests in the compilation that year.
    for (year, category), results in counts.items():
        name = "All" if category == "all" else spec["groups"][category]
        results["all"] = results.total()
        for grade, rating in {"all": "All", **spec["grades"]}.items():
            axes = (("Group", category, name), ("Grade", grade, rating))
            yield axes, "tests", year, results[grade], None


def party_support(raw, spec):
    # A missing party share says nothing about support. Each party therefore
    # needs its own denominator, even within the same house and year.
    reports = defaultdict(list)
    for row in read_rows(raw, spec):
        period = row["PublYearMonth"]
        if not re.fullmatch(
            r"[0-9]{4}-(jan|feb|mar|apr|maj|jun|jul|aug|sep|okt|nov|dec|K[1-4])", period
        ):
            raise ValueError("Invalid publication period")
        year = int(period[:4])
        house = row["house"]
        if house not in spec["houses"] or house == "all":
            raise ValueError("Unknown polling house")
        for party in spec["parties"]:
            if row[party] == "NA":
                continue
            share = Decimal(row[party])
            if not share.is_finite() or not 0 <= share <= 100:
                raise ValueError("Invalid party share")
            for scope in (house, "all"):
                reports[year, scope, party].append(share)

    for (year, scope, party), shares in reports.items():
        axes = (
            ("House", scope, "All houses" if scope == "all" else scope),
            ("Party", party, spec["parties"][party]),
        )
        mean = round(sum(shares) / len(shares), 4)
        yield (
            (*axes, ("Statistic", "mean", "Mean support")),
            "percent",
            year,
            float(mean),
            None,
        )
        yield (
            (*axes, ("Statistic", "reports", "Reports")),
            "count",
            year,
            len(shares),
            None,
        )
