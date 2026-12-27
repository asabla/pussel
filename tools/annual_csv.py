"""Reviewed layouts for annual CSV observations and additive partitions."""

import csv
import io
from collections import defaultdict
from decimal import Decimal
from urllib.parse import quote


def require(condition, message):
    if not condition:
        raise ValueError(message)


def record_measurement(key, layout, observations, year, row, metric):
    labels = []
    for axis, ref in metric["labels"].items():
        label = row[ref].strip() if isinstance(ref, int) else ref
        require(label, key + " missing category")
        aliases = layout.get("aliases", {}).get(axis, {})
        labels.append((axis, aliases.get(label, label)))

    series = observations[tuple(labels), metric["unit"]]
    value = row[metric["column"]].replace(" ", "").replace("\u00a0", "")
    require(
        year not in series or "partitions" in layout, key + " duplicate observation"
    )
    if value in ("", "*"):
        # Withhold the whole aggregate if a contributor is suppressed.
        series[year] = None
    elif series.get(year, 0) is not None:
        number = Decimal(value)
        require(number.is_finite(), key + " nonnumeric cell")
        series[year] = series.get(year, Decimal(0)) + number


def project(key, plan, raw, source):
    layout = plan["csv"]
    reader = csv.reader(
        io.StringIO(raw.decode(layout["encoding"]), newline=""),
        delimiter=layout["delimiter"],
        strict=True,
    )
    header = layout["header"]
    require(next(reader) == header, key + " unexpected columns")
    source.update(licence="CC0 1.0", method=layout["method"], notes=layout["notes"])

    observations = defaultdict(dict)
    periods = defaultdict(set)
    partitions = set()
    for row in reader:
        require(len(row) == len(header), key + " truncated row")
        year = int(row[layout["year"]])
        require(1800 <= year <= 2100, key + " invalid year")
        if not 1950 <= year <= layout.get("through", 2025):
            continue

        if "month" in layout:
            month = row[layout["month"]].lower().rstrip(".")[:3]
            if month.isdigit():
                month = int(month)
            else:
                month = (
                    "jan",
                    "feb",
                    "mar",
                    "apr",
                    "maj",
                    "jun",
                    "jul",
                    "aug",
                    "sep",
                    "okt",
                    "nov",
                    "dec",
                ).index(month) + 1
            require(1 <= month <= 12, key + " invalid month")
            periods[year].add(month)

        if "partitions" in layout:
            part = year, tuple(row[i] for i in layout["partitions"])
            require(part not in partitions, key + " duplicate partition")
            partitions.add(part)

        for metric in layout["metrics"]:
            record_measurement(key, layout, observations, year, row, metric)

    if "month" in layout:
        require(
            periods and all(len(months) == 12 for months in periods.values()),
            key + " partial year",
        )

    for (labels, unit), values in observations.items():
        axes = [dict(dimension=k, code=v, label=v) for k, v in labels]
        points = []
        for year, value in sorted(values.items()):
            if value is None:
                points.append(dict(year=year, value=None, flag="missing"))
            else:
                number = int(value) if value == int(value) else float(value)
                points.append(dict(year=year, value=number, flag=None))
        if any(p["value"] is not None for p in points):
            yield dict(
                id=":".join([key] + [quote(v, safe="") for k, v in labels]),
                axes=axes,
                label=" · ".join(v for k, v in labels),
                unit=unit,
                points=points,
            )
