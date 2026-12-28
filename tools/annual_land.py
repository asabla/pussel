"""National forest estimates and aggregate marine mammal examinations."""

import re
from collections import Counter
from datetime import date

from annual_public import cell, table

INVENTORY_PERIODS = {
    "År (Medelvärde)": "Averages by published reference year.",
    "År": "Annual estimates.",
    "År (Treårsmedelvärde)": "Overlapping three-year estimates.",
    "År (Femårsmedelvärde)": "Overlapping five-year estimates.",
    "År (Tioårsmedelvärde)": "Overlapping ten-year estimates.",
}

INVENTORY_UNITS = {
    "milj. stammar": "million stems",
    "antal träd per ha": "trees/ha",
    "milj. ton torrvikt": "million tonnes dry weight",
    "Miljoner ton torrvikt": "million tonnes dry weight",
    "Virkesförråd per hektar (m³sk/ha)": "m³sk/ha",
    "Volym (milj. m³sk)": "million m³sk",
    "milj. m³": "million m³",
    "Genomsnittlig årlig avsatt tillväxt (10000 m³sk)": "10,000 m³sk/year",
    "Avverkad volym (milj. m³sk)": "million m³sk",
    "Avverkad areal (1000 ha)": "thousand hectares",
    "Avverkad volym per ha (m³sk/ha)": "m³sk/ha",
    "milj. m³sk": "million m³sk",
    "Virkesförråd (milj. m³sk)": "million m³sk",
    "Antal per ha": "trees/ha",
    "Antal träd per ha": "trees/ha",
    "antal/ha": "trees/ha",
    "Antal per 1000 ha": "trees per 1,000 ha",
    "Antal levande träd per 1000 ha": "trees per 1,000 ha",
    "m³sk/ha": "m³sk/ha",
    "m³/ha": "m³/ha",
    "1000 ha": "thousand hectares",
    "Areal (1000 ha)": "thousand hectares",
    "Ålder (år)": "years",
    "Andel av arealen (%)": "percent",
    "Andel av skogsmarksareal (%)": "percent",
    "Trädslagsandel (%)": "percent",
    "Medelbonitet (m³sk/ha, år)": "m³sk/ha/year",
    "Proportion (%)": "percent",
    "Percent (%)": "percent",
    "Proportion of area (%)": "percent",
    "Proportion of forest land area (%)": "percent",
    "Proportion of harvested area (%)": "percent",
    "Proportion of stems %": "percent",
    "Number of berries per m²": "berries/m²",
    "1000 tonnes": "thousand tonnes",
    "Volume (mill. m³)": "million m³",
    "Volume per ha (m³/ha)": "m³/ha",
    "Area (1000 ha)": "thousand hectares",
    "mill. tonnes dry weight": "million tonnes dry weight",
    "Million tonnes dry weight": "million tonnes dry weight",
    "Stems per ha": "stems/ha",
}


def inventory_period(dimensions):
    (period,) = INVENTORY_PERIODS.keys() & set(dimensions)
    return period


def inventory_notes(source, categories, selections, period):
    # Some national totals are embedded in a table of counties.
    for field in ("Län", "Landsdel"):
        if field not in categories:
            continue

        (code,) = selections[field]
        if categories[field]["label"][code] not in {"Whole country", "Hela landet"}:
            raise ValueError("Expected national forest estimates")

    source["method"] = (
        f"National Forest Inventory. {INVENTORY_PERIODS[period]} "
        "Years follow the published reference period."
    )
    source["notes"] = [re.sub("<[^>]+>", "", note) for note in source["notes"]]


def dated_examinations(raw, layout):
    seen = set()
    for row in table(raw, layout):
        record = dict(zip(layout["header"], row, strict=True))
        identity = record["SVA_ID"]
        if not identity.strip() or identity in seen:
            raise ValueError("Missing or repeated examination identifier")
        seen.add(identity)

        # The file includes earlier finds and samples without a known date.
        if not record["Date_found"]:
            continue

        year = date.fromisoformat(record["Date_found"]).year
        if layout["first"] <= year <= layout["last"]:
            species = layout["species"][record["Species"]]
            origin = layout["origins"][record["Source"]]
            yield year, species, origin


def marine_examinations(raw, layout):
    counts = Counter()
    for year, species, origin in dated_examinations(raw, layout):
        for animal in ("All", species):
            counts[year, animal, "All"] += 1
            counts[year, animal, origin] += 1

    # An unrepresented combination has no observation in the sample.
    for (year, animal, origin), total in sorted(counts.items()):
        yield cell({"Species": animal, "Origin": origin}, year, "records", total)
