"""Compare reporting municipalities with equal weight and visible sample sizes."""

import json
import math
import re
from collections import defaultdict
from pathlib import Path
from statistics import median


def requests(layout):
    indicators = layout["batch"]
    if (
        layout["indicator"] not in indicators
        or len(set(indicators)) != len(indicators)
        or not all(re.fullmatch(r"U[0-9]{5}", code) for code in indicators)
    ):
        raise ValueError("Invalid comparison indicators")
    identities = Path(__file__).resolve().parents[1] / "Data" / "identities.json"
    codes = sorted(
        code for code in json.loads(identities.read_bytes()) if len(code) == 4
    )
    if len(codes) != 290:
        raise ValueError("Review the reporting population")
    prefix = "https://api.kolada.se/v3/data/kpi/" + ",".join(indicators)
    # The service accepts at most 25 members of a geographical selection.
    for start in range(0, len(codes), 25):
        areas = codes[start : start + 25]
        yield prefix + "/municipality/" + ",".join(areas), areas


def collect(layout, fetch):
    pages = [json.loads(fetch(url)) for url, _ in requests(layout)]
    return json.dumps(pages, ensure_ascii=False, separators=(",", ":")).encode()


def totals(layout, pages):
    for page, (_, areas) in zip(pages, requests(layout), strict=True):
        if (
            page["next_url"]
            or page["previous_url"]
            or len(page["values"]) != page["count"]
        ):
            raise ValueError("Incomplete comparison page")
        for row in page["values"]:
            if row["municipality"] not in areas or row["kpi"] not in layout["batch"]:
                raise ValueError("Unrequested comparison row")
            if row["kpi"] != layout["indicator"]:
                continue
            for point in row["values"]:
                if point["gender"] != "T" or point["status"] or point["isdeleted"]:
                    continue
                value = point["value"]
                if value is not None:
                    yield row["period"], row["municipality"], value


def comparisons(raw, layout):
    kind = layout["comparison"]
    years = defaultdict(dict)
    for year, area, value in totals(layout, json.loads(raw)):
        if area in years[year]:
            raise ValueError("Duplicate reporting municipality")
        if not math.isfinite(value) or value < 0:
            raise ValueError("Invalid comparison value")
        if kind == "availability" and value not in (0, 1):
            raise ValueError("Expected a yes or no response")
        if kind == "facilities" and int(value) != value:
            raise ValueError("Expected a facility count")
        years[year][area] = value

    for year, reports in sorted(years.items()):
        values = list(reports.values())
        yield (
            (("Statistic", "reports", "Reporting"),),
            "municipalities",
            year,
            len(values),
            None,
        )
        if kind == "availability":
            yield (
                (("Statistic", "yes", "Offering"),),
                "municipalities",
                year,
                sum(values),
                None,
            )
        else:
            yield (
                (("Statistic", "median", "Median"),),
                layout["unit"],
                year,
                median(values),
                None,
            )
            if kind == "facilities":
                yield (
                    (("Statistic", "total", "Reported sum"),),
                    layout["unit"],
                    year,
                    sum(values),
                    None,
                )
