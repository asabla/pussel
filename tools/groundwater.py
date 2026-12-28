"""Station readings and the coverage behind annual groundwater medians."""

import re
from collections import defaultdict
from statistics import median

import annual_public


def read_sites(rows, spec):
    cells = iter(rows)
    next(cells)
    if next(cells)[1].get("A") != spec["heading"]:
        raise ValueError("Unexpected groundwater indicator or unit")

    _, header = next(cells)
    years = {column: int(year) for column, year in header.items() if column != "A"}
    if header["A"] != "ID" or sorted(years.values()) != list(range(1996, 2022)):
        raise ValueError("Incomplete groundwater time axis")

    seen = set()
    for _, row in cells:
        identity = row["A"]
        if not re.fullmatch(r"[0-9]+_[0-9]+", identity) or identity in seen:
            raise ValueError("Invalid or repeated groundwater site")
        seen.add(identity)
        for column, value in row.items():
            if column != "A" and value:
                yield identity, years[column], annual_public.number(value)


def observations(rows, spec):
    readings = defaultdict(list)
    for identity, year, value in read_sites(rows, spec):
        readings[year].append(value)
        axes = dict(Site="Site " + identity, Statistic="Reading")
        yield annual_public.cell(axes, year, spec["unit"], value)

    # Sites enter and leave the sample. Give each reported site equal weight
    # and expose the denominator alongside each median.
    for year, values in sorted(readings.items()):
        group = "Reporting sites"
        yield annual_public.cell(
            dict(Site=group, Statistic="Median"), year, spec["unit"], median(values)
        )
        yield annual_public.cell(
            dict(Site=group, Statistic="Site count"), year, "sites", len(values)
        )
