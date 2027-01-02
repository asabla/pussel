"""Reviewed public statistics from service responses and published files."""

import csv
import json
import re
from collections import defaultdict
from decimal import Decimal
from urllib.parse import quote

import annual_activity
import annual_cases
import annual_connectivity
import annual_counts
import annual_flow
import annual_land
import annual_libraries
import annual_local
import annual_marine
import annual_medicines
import annual_ocean
import annual_patents
import annual_programmes
import annual_public
import annual_regions
import annual_weather
import balancing
import groundwater
import infection_reports
import lake_fish
import municipal_comparisons
import species
import wildlife


def kolada(raw, spec):
    if "comparison" in spec:
        yield from municipal_comparisons.comparisons(raw, spec)
        return
    data = json.loads(raw)
    if data["next_url"] or data["previous_url"] or len(data["values"]) != data["count"]:
        raise ValueError("Incomplete Kolada page")
    for row in data["values"]:
        if row["municipality"] != "0000":
            raise ValueError("Expected the published Sweden aggregate")
        if row["kpi"] != spec["indicator"]:
            continue
        for obs in row["values"]:
            sex = obs["gender"]
            # Some indicators define the population in the measure itself.
            if spec.get("totalOnly") and sex != "T":
                continue
            label = {"K": "Women", "M": "Men", "T": "All"}[sex]
            flag = "Deleted" if obs["isdeleted"] else obs["status"] or None
            yield (
                (("Sex", sex, label),),
                spec["unit"],
                row["period"],
                None if flag else obs["value"],
                flag,
            )


def insurance_year(dims, period):
    if period == "tidsperiod":
        # A dental benefit period spans two years and overlaps its neighbours.
        window = re.fullmatch(r"juli ([0-9]{4}) - juni ([0-9]{4})", dims[period])
        if not window or int(window[2]) != int(window[1]) + 2:
            raise ValueError("Unexpected dental benefit period")
        return int(window[2])
    return int(dims[period])


def insurance(raw, spec):
    period = spec.get("yearField", "ar")
    for row in json.loads(raw):
        dims = row["dimensions"]
        expected = {period, "row_nr", *spec["fixed"], *spec["axes"]}
        if "manad" in spec["axes"] and "ar_manad" in dims:
            if dims["ar_manad"] != dims[period] + dims["manad"]:
                raise ValueError("Inconsistent insurance reporting month")
            expected.add("ar_manad")
        if spec.get("diagnosisPath"):
            # The combined path repeats the three levels. Verify it before
            # publishing the same independent filters as the payment table.
            levels = ("diagnoskapitel_kod", "diagnosavsnitt_kod", "diagnos_kod")
            path = "/".join(
                "ALL" if dims[k].startswith("ALL_") else dims[k] for k in levels
            )
            if dims.get("kap_avs_dia") != path:
                raise ValueError("Inconsistent diagnosis hierarchy")
            expected.add("kap_avs_dia")
        if set(dims) != expected:
            raise ValueError("Unexpected insurance dimensions")
        if any(dims[k] != v for k, v in spec["fixed"].items()):
            continue
        if "followUpYear" in spec:
            # Age is in half-years. Later cells are zero-filled, including
            # follow-up after the eight-year limit for pre-2014 births.
            born = int(dims[period])
            age = int(dims["alder"])
            if born + age // 2 > spec["followUpYear"] or (born < 2014 and age > 16):
                continue
        axes = tuple(
            (k, dims[k], labels[dims[k]]) for k, labels in spec["axes"].items()
        )
        for field, (name, unit) in spec["measures"].items():
            obs = row["observations"][field]
            # Only explicitly cleared cells can carry a value. Never infer a hidden total.
            hidden = obs["rojd"] is not False
            yield (
                (*axes, ("Measure", field, name)),
                unit,
                insurance_year(dims, period),
                (None if hidden else obs["value"]),
                "Suppressed" if hidden else None,
            )


def network_counts(raw, spec):
    for year, report in zip(spec["urls"], json.loads(raw), strict=True):
        reader = csv.DictReader(report.splitlines(), delimiter=";")
        if reader.fieldnames != spec["header"]:
            raise ValueError("Unexpected network report columns")
        seen = set()
        totals = defaultdict(int)
        for row in reader:
            category = row.get("Customer_cat")
            key = row["REL_ID"], category
            if row["Year"] != year or not key[0] or key in seen or None in row:
                raise ValueError("Invalid network reporting unit or year")
            seen.add(key)
            scope = spec["categories"][category] if category else spec["network"]
            for field, measure in spec["counts"].items():
                # A missing unit would understate the national count.
                if not row[field] or not row[field].isdecimal():
                    raise ValueError("Missing or invalid network count")
                totals[scope, measure] += int(row[field])
        if not seen:
            raise ValueError("Empty network report")
        for (scope, measure), total in sorted(totals.items()):
            axes = dict(Scope=scope, Measure=measure)
            yield annual_public.cell(axes, year, spec["unit"], total)


def regional_response(code, token):
    if not token:
        return None
    value = Decimal(token)
    if not value.is_finite() or value < 0:
        raise ValueError("Invalid grid indicator")
    if code == "No_DLR" and value != value.to_integral_value():
        raise ValueError("Expected a whole number of lines")
    if code == "Sh_tdtariffs" and value > 1:
        raise ValueError("Expected a tariff share between zero and one")
    return value


def regional_grid_reports(raw, spec):
    # Blank cells mean the unit did not report this indicator. Keep an
    # explicit reporting denominator alongside the positive responses.
    for year, report in zip(spec["urls"], json.loads(raw), strict=True):
        reader = csv.DictReader(report.splitlines(), delimiter=";")
        if reader.fieldnames != spec["header"]:
            raise ValueError("Unexpected grid indicator columns")
        responses = defaultdict(dict)
        for row in reader:
            if row["Year"] != year or None in row:
                raise ValueError("Unexpected grid reporting year or row width")
            code, unit = row["Variable"], row["REL_ID"]
            if code not in spec["indicators"] or not unit.startswith("RER"):
                continue
            if unit in responses[code]:
                raise ValueError("Duplicate grid indicator")
            token = row["Value"].strip().replace(",", ".")
            responses[code][unit] = regional_response(code, token)
        for code, label in spec["indicators"].items():
            values = [v for v in responses[code].values() if v is not None]
            if not values:
                raise ValueError("Invalid grid indicator coverage")
            for status, count in [
                ("Reporting", len(values)),
                ("Positive", sum(v > 0 for v in values)),
            ]:
                axes = dict(Indicator=label, Status=status)
                yield annual_public.cell(axes, year, "reporting units", count)


def electricity_market(raw, spec):
    if "indicators" in spec:
        return regional_grid_reports(raw, spec)
    if "counts" in spec:
        return network_counts(raw, spec)
    if "contracts" in spec:
        return annual_public.contract_prices(raw, spec)
    return grid(raw, spec)


def grid(raw, spec):
    files = json.loads(raw)
    if len(files) != len(spec["urls"]):
        raise ValueError("Missing grid files")
    for year, content in zip(spec["urls"], files, strict=True):
        reader = csv.DictReader(content.splitlines(), delimiter=";")
        (row,) = reader
        if row["Country"] != "Sweden" or row["Year"] != year or None in row:
            raise ValueError("Unexpected grid coverage")
        for field, (metric, scope, unit) in spec["measures"].items():
            if not row[field]:
                continue
            value = Decimal(row[field].replace(",", "."))
            if unit == "percent":
                if not 0 <= value <= 1:
                    raise ValueError("Expected customer fraction")
                value *= 100
            axes = (("Measure", metric, metric), ("Scope", scope, scope))
            yield axes, unit, int(year), float(value), None


ATTRIBUTION_REQUIRED = {
    "Anslutna",
    "Ulricehamn",
    "FoodAgency",
    "Landskrona",
    "Helsingborg",
    "OpenKnowledge",
    "RegionSkane",
    "HydroObs",
    "OceanObs",
    "SMHI",
    "SHARK",
    "MYH",
    "MPA",
    "Snusjakten",
    "FK",
    "Kolada",
    "Boverket",
    "Svk",
    "PTS",
    "SVA",
    "Vardbetyg",
    "Barnsakert",
}


def electricity_reports(raw, spec):
    if "capacityMarket" in spec:
        return balancing.capacity(raw, spec)
    if "products" in spec:
        return balancing.activations(raw, spec)
    return annual_programmes.power_prices(raw, spec)


READERS = {
    "Transportstyrelsen": annual_activity.vehicle_records,
    "GovernmentDocuments": annual_cases.directives,
    "Kronofogden": annual_cases.enforcement,
    "Anslutna": annual_public.flat_vintages,
    "InvasiveSpecies": species.distribution,
    "Habo": annual_local.local_history,
    "UmeaEnergi": annual_local.utility_months,
    "OpenKnowledge": annual_regions.data_scores,
    "Umea": annual_regions.local_records,
    "Vakin": annual_regions.waste_services,
    "VGR": annual_regions.county_bounds,
    "RegionSkane": annual_regions.population_projection,
    "HydroObs": annual_flow.discharge,
    "OceanObs": annual_ocean.observations,
    "SMHI": annual_weather.observations,
    "SHARK": annual_marine.monitoring,
    "CivicTech": annual_activity.staffing,
    "SwedishPolls": annual_counts.party_support,
    "Lansstyrelserna": annual_counts.county_cases,
    "Vardbetyg": annual_counts.patient_survey,
    "Barnsakert": annual_counts.seat_tests,
    "SVA": annual_land.marine_examinations,
    "PTS": annual_connectivity.networks,
    "PRO": annual_connectivity.participation,
    "PRV": annual_patents.publications,
    "Nobel": annual_programmes.prizes,
    "Vinnova": annual_programmes.calls,
    "Svk": electricity_reports,
    "Kolada": kolada,
    "FK": insurance,
    "EI": electricity_market,
    "Tillvaxtverket": annual_public.accommodation,
    "HaV": annual_public.workbook,
    "Boverket": annual_public.housing_workbook,
    "Skatteverket": annual_public.tax_table,
}


def project(key, plan, raw, source, cache=None):
    provider = plan["provider"]
    spec = plan["layout"]
    source["licence"] = "CC BY 4.0" if provider in ATTRIBUTION_REQUIRED else "CC0 1.0"

    series = defaultdict(dict)
    if "files" in spec:
        if annual_public.build_index(spec["files"], cache, key) != raw:
            raise ValueError("Unverified annual reports")
        source["parts"] = json.loads(raw)
        reader = {
            "Skatteverket": annual_public.tax_reports,
            "Varberg": annual_local.supplier_activity,
            "Landskrona": annual_local.supplier_reports,
            "KB": annual_libraries.activity,
            "Heby": annual_libraries.digital_loans,
            "Digg": annual_programmes.procurement,
            "Transportstyrelsen": annual_activity.airport_traffic,
        }[provider]
        cells = reader(cache, key, spec)
    elif provider == "SVA" and spec.get("survey") == "campylobacter":
        cells = infection_reports.campylobacter(raw)
    elif provider == "SVA" and spec.get("survey") == "wildlife":
        cells = wildlife.records(raw, spec)
    elif provider == "HaV" and spec.get("survey") == "lakeFish":
        cells = lake_fish.assessments(raw, spec)
    elif provider == "HaV" and "heading" in spec:
        cells = groundwater.observations(annual_public.sheet(raw, 1), spec)
    elif provider == "MPA":
        cells = annual_medicines.supply_notices(cache, key, raw)
    elif provider == "Formas":
        reader = {
            "decisions": annual_programmes.decisions,
            "commitments": annual_programmes.commitments,
        }[spec["report"]]
        cells = reader(raw, spec)
    else:
        cells = READERS[provider](raw, spec)
    for axes, unit, year, value, flag in cells:
        if not 1950 <= year <= 2025:
            continue
        points = series[axes, unit]
        if year in points:
            raise ValueError(key + " duplicate year")
        points[year] = dict(year=year, value=value, flag=flag)
    for (axes, unit), points in series.items():
        if any(p["value"] is not None for p in points.values()):
            yield dict(
                id=":".join([key] + [quote(c, safe="") for _, c, _ in axes]),
                axes=[dict(dimension=k, code=c, label=v) for k, c, v in axes],
                label=" · ".join(v for _, _, v in axes),
                unit=unit,
                points=[
                    p
                    for _, p in sorted(points.items())
                    if p["value"] is not None or p["flag"]
                ],
            )
