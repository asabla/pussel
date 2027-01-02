"""Approved Swedish annual series. Keep native units, category codes and flags."""

import calendar
import csv
import hashlib
import json
import re
from collections import defaultdict
from datetime import date
from itertools import product
from math import isfinite, prod
from pathlib import Path
from statistics import mean
from urllib.parse import quote

import annual_activity
import annual_connectivity
import annual_csv
import annual_flow
import annual_land
import annual_libraries
import annual_marine
import annual_ocean
import annual_patents
import annual_public
import annual_services
import annual_weather
import catalogue_counts
import monitoring
import municipal_comparisons
import public_inventories
import registers
import species
import temperature

TIME_AXES = {
    "SCB": "Tid",
    "CSN": "Kalenderår",
    "FOHM": "År",
    "Eurostat": "time",
    "Courts": "År",
}
SMHI_RECORD = "https://opendata-catalog.smhi.se/md/9c6a50fb-d491-48d2-b94e-d9b43f29470d"
BANK = {
    "SECBREPOEFF": ("Policy rate", "percent"),
    "SEKEURPMI": ("Euro", "SEK/EUR"),
    "SEKUSDPMI": ("US dollar", "SEK/USD"),
    "SEKNOKPMI": ("Norwegian krone", "SEK/NOK"),
}


def require(ok, message):
    if not ok:
        raise ValueError(message)


def ordered(category, size):
    index = category["index"]
    require(sorted(index.values()) == list(range(size)), "Invalid JSON-stat index")
    return sorted(index, key=index.get)


def forest_unit(key, dimensions, cats, plan):
    code = dimensions["Tabellinnehåll"]
    measure = cats["Tabellinnehåll"]["label"][code]
    if plan.get("inventory"):
        return annual_land.INVENTORY_UNITS[measure]
    if measure == "Avverkad areal":
        return "thousand hectares"
    require(
        measure
        in ("milj. m³sk", "Volym (milj. m³sk)", "Volym (milj. m³)", "Avverkad volym"),
        key + " forest unit",
    )
    return plan["unit"]


def published_unit(dimensions, cats):
    if "unit" in dimensions:
        return cats["unit"]["label"][dimensions["unit"]]
    for k in ("Vaxthusgaser", "Luftfororening"):
        if k in dimensions:
            label = cats[k]["label"][dimensions[k]].strip()
            return re.search(r"\(([^()]+)\)$", label)[1]
    for k in ("AmneMiljo", "Utslapp", "Tidigarearbetslivser"):
        if k in dimensions:
            return cats[k]["label"][dimensions[k]].split(",")[-1].strip()
    return cats["ContentsCode"]["unit"][dimensions["ContentsCode"]]["base"]


def debt_unit(dimensions, categories):
    if "Ingående skuld" in dimensions:
        label = categories["Ingående skuld"]["label"][dimensions["Ingående skuld"]]
        require(label == "Belopp (MSEK)", "Unexpected opening debt unit")
        return "SEK million"
    metric = next(axis for axis in dimensions if axis.startswith("Antal personer"))
    label = categories[metric]["label"][dimensions[metric]]
    return {"Antal personer": "persons", "Belopp (MSEK)": "SEK million"}[label]


def observation_years(provider, axis, codes, categories, period=None):
    if axis == "Skuldberäkningsdatum":
        # Position codes do not carry the year. Reduced payments are assessed
        # at year end, while opening loan balances refer to 1 January.
        reference = (12, 31) if period == "repaymentReview" else (1, 1)
        dates = [date.fromisoformat(categories[axis]["label"][code]) for code in codes]
        require(
            all((day.month, day.day) == reference for day in dates),
            "Unexpected debt reference date",
        )
        return [day.year for day in dates]

    if provider == "CSN" and axis == "Studieår":
        # Study abroad is dated by attendance. Do not substitute a payment year.
        labels = categories[axis]["label"]
        require(all(labels[code] == code for code in codes), "Unexpected study year")

    if provider == "CSN" and axis == "Läsår":
        # The codes are ordinal and some academic years are absent.
        return [academic_year(categories[axis]["label"][code]) for code in codes]

    if provider in ("SLU", "Courts"):
        return [int(categories[axis]["label"][code]) for code in codes]

    if period:
        labels = categories[axis]["label"]
        return [period_end(period, code, labels[code]) for code in codes]
    return [int(code) for code in codes]


def academic_year(label):
    require(re.fullmatch(r"[0-9]{4}/[0-9]{4}", label), "Invalid academic year")
    start, end = map(int, label.split("/"))
    require(end == start + 1, "Nonconsecutive academic year")
    return end


def period_end(period, code, label):
    # Represent each wave only once. The publisher's period remains in the source notes.
    if period == "gamblingSurvey":
        if code == label == "2008-2009":
            return 2009
        require(
            code == label and re.fullmatch(r"[0-9]{4}", code),
            "Unexpected gambling survey wave",
        )
        return int(code)

    if period in ("julyToJune", "decemberToNovember"):
        require(re.fullmatch(r"[0-9]{4}-[0-9]{4}", code), "Invalid season")
        start, end = code.split("-")
        expected = (
            f"1 juli {start} - 30 juni {end}"
            if period == "julyToJune"
            else f"1 dec {start} - 30 nov {end}"
        )
        require(
            int(end) == int(start) + 1 and label == expected,
            "Unexpected reporting season",
        )
        return int(end)

    require(code == label, "Unexpected reporting period label")
    # Historical production tables mix crop years and calendar years. A
    # repeated suffix identifies the latter and avoids two values for one year.
    if period == "calendarSuffix":
        require(
            re.fullmatch(r"[0-9]{4}/[0-9]{2}", code) and code[2:4] == code[-2:],
            "Expected a calendar year",
        )
        return int(code[:4])

    if period in ("incomeTransition", "incomeRetention", "annualTransition"):
        # The selected year closes the interval. Five-year follow-ups include six observations.
        separator = "-" if period == "incomeRetention" else "/"
        years = 1 if period == "annualTransition" else 5
        require(
            code == label and re.fullmatch(r"[0-9]{4}" + separator + r"[0-9]{4}", code),
            "Invalid income interval",
        )
        start, end = map(int, code.split(separator))
        require(end == start + years, "Unexpected income follow-up length")
        return end

    if period == "academic":
        require(re.fullmatch(r"[0-9]{4}/[0-9]{2}", code), "Invalid academic year")
        end = int(code[:4]) + 1
        require(end % 100 == int(code[-2:]), "Nonconsecutive academic year")
        return end

    if period == "academicCohort":
        return academic_year(label)

    if period == "crop":
        require(re.fullmatch(r"[0-9]{4}/[0-9]{4}", code), "Invalid crop year")
        start, end = map(int, code.split("/"))
        require(end == start + 1, "Nonconsecutive crop year")
        return end

    require(re.fullmatch(r"[0-9]{4}-[0-9]{4}", code), "Invalid reporting period")
    start, end = map(int, code.split("-"))
    if period == "singleYearInterval":
        # A repeated year denotes a single reporting year, not an interval average.
        require(code == label and start == end, "Expected a single reporting year")
        return end

    if period == "livingConditions":
        require(end - start in (0, 1), "Unexpected survey wave")
        return end

    span = {
        "biennial": 1,
        "surveillanceSeason": 1,
        "school": 1,
        "triennial": 2,
        "fourYear": 3,
        "fiveYear": 4,
        "sevenYear": 6,
    }[period]
    require(end == start + span, "Unexpected reporting period length")
    return end


def metric_unit(metric, dimensions):
    unit = metric["units"][dimensions[metric["axis"]]]
    # Changes and margins on a share are absolute differences. Counts
    # and their margins keep the same scale.
    if (
        unit == "percent"
        and metric.get("labourSurvey")
        and dimensions["TypData"] != "O_DATA"
    ):
        return "percentage points"
    return unit


def unit_for(key, dimensions, cats, plan):
    if plan.get("debt"):
        return debt_unit(dimensions, cats)
    if metric := plan.get("metric"):
        return metric_unit(metric, dimensions)
    if "caseUnits" in plan:
        return plan["caseUnits"][dimensions["Mått"]]
    if "measureUnits" in plan:
        return plan["measureUnits"][dimensions["ContentsCode"]]
    if plan["provider"] == "Courts":
        if "statisticUnits" in plan:
            return plan["statisticUnits"][dimensions["Variabel"]]
        return plan["unit"]
    if plan["provider"] == "SLU":
        return forest_unit(key, dimensions, cats, plan)

    if key in ("TAB4590", "TAB4612", "TAB4619"):
        basis = cats["Hyresuppg"]["label"][dimensions["Hyresuppg"]]
        require(basis.startswith(("Annual rent", "New rent")), key + " rent period")
        return ("SEK/m²" if "square metre" in basis else "SEK/dwelling") + (
            "/year" if basis.startswith("Annual") else "/month"
        )
    if key in ("TAB4377", "TAB4557", "TAB1179", "TAB5602"):
        title = cats["ContentsCode"]["label"][dimensions["ContentsCode"]].lower()
        if "share" in title or "percent" in title:
            return "percentage points" if "margin" in title else "percent"
    if key in ("TAB1143", "TAB1149", "TAB1145"):
        return "index (1992 = 100)" if key == "TAB1145" else "index (1981 = 100)"
    if key in ("TAB4272", "TAB5709"):
        return "SEK/month"

    if key.startswith("CSN-"):
        axis = next(k for k in dimensions if k.startswith("Antal personer"))
        metric = cats[axis]["label"][dimensions[axis]]
        return {"Antal personer": "persons", "Utbetalt belopp (MSEK)": "SEK million"}[
            metric
        ]
    if key.startswith("FOHM-"):
        axis = "Andel och konfidensintervall"
        return (
            "responses"
            if cats[axis]["label"][dimensions[axis]] == "Antal svar"
            else "percent"
        )

    return published_unit(dimensions, cats)


# County ordinals in student finance are local to the table. Verify names
# alongside the codes before applying the shared county classification.
COUNTIES = {
    "01": ("Stockholm", "Stockholms län"),
    "03": ("Uppsala", "Uppsala län"),
    "04": ("Södermanland", "Södermanlands län"),
    "05": ("Östergötland", "Östergötlands län"),
    "06": ("Jönköping", "Jönköpings län"),
    "07": ("Kronoberg", "Kronobergs län"),
    "08": ("Kalmar", "Kalmar län"),
    "09": ("Gotland", "Gotlands län"),
    "10": ("Blekinge", "Blekinge län"),
    "12": ("Skåne", "Skåne län"),
    "13": ("Halland", "Hallands län"),
    "14": ("Västra Götaland", "Västra Götalands län"),
    "17": ("Värmland", "Värmlands län"),
    "18": ("Örebro", "Örebro län"),
    "19": ("Västmanland", "Västmanlands län"),
    "20": ("Dalarna", "Dalarnas län"),
    "21": ("Gävleborg", "Gävleborgs län"),
    "22": ("Västernorrland", "Västernorrlands län"),
    "23": ("Jämtland", "Jämtlands län"),
    "24": ("Västerbotten", "Västerbottens län"),
    "25": ("Norrbotten", "Norrbottens län"),
}


def validate_counties(key, plan, codes, cats):
    axis = plan["countyAxis"]
    expected = {}
    # In a combined list, municipal rows interrupt the sequence of county
    # ordinals. Check all 21 published names and codes before using that order.
    combined = axis == "Folkbokföring län/kommun" and plan["provider"] == "CSN"
    if combined:
        require(len(codes[axis]) == len(COUNTIES), key + " incomplete county list")
    for position, (code, (name, official)) in enumerate(COUNTIES.items()):
        if combined:
            expected[codes[axis][position]] = f"{code} {official}"
            continue
        if axis == "Folkbokföring län" and plan["provider"] == "CSN":
            expected[str(position + 3)] = f"{code} {official}"
        elif (
            axis
            in (
                "Region",
                "Lan",
                "RegionUtb",
                "RegionUtbBost",
                "Boenderegion",
            )
            and plan["provider"] == "SCB"
        ):
            expected[code] = official
        elif axis == "Region" and plan["provider"] == "FOHM":
            expected[code] = f"{code} {official}"
        elif axis == "Län" and plan["provider"] == "FOHM":
            expected[code] = (
                f"{code} {official}" if plan.get("officialCountyNames") else name
            )
        else:
            raise ValueError(key + " unknown county classification")
    selected = plan.get("slice", {}).get(axis)
    require(
        selected == list(expected)
        and set(selected) <= set(codes[axis])
        and all(
            " ".join(cats[axis]["label"][code].split()) == name
            for code, name in expected.items()
        ),
        key + " unexpected county selection or label",
    )


# Agricultural production areas cross county boundaries. The national row
# repeats totals in other tables and must stay outside the area selection.
PRODUCTION_AREAS = {
    "0110": "Götalands södra slättbygder",
    "0120": "Götalands mellanbygder",
    "0130": "Götalands norra slättbygder",
    "0140": "Götalands skogsbygder",
    "0150": "Svealands slättbygder",
    "0160": "Mellersta Sveriges skogsbygder",
    "0170": "Nedre Norrland",
    "0180": "Övre Norrland",
}


# Both code lists refer to Sweden's eight statistical regions. They must
# agree on the geography before earnings and emissions can share filters.
STATISTICAL_REGIONS = {
    "SE11": "Stockholm",
    "SE12": "Östra Mellansverige",
    "SE21": "Småland med öarna",
    "SE22": "Sydsverige",
    "SE23": "Västsverige",
    "SE31": "Norra Mellansverige",
    "SE32": "Mellersta Norrland",
    "SE33": "Övre Norrland",
}


# The party preference survey splits major cities from their surrounding
# regions. The election estimate uses a different split and a national total.
OPINION_AREAS = {
    "0030": "Stor-Malmö",
    "SE04exkl0030": "Sydsverige exkl Stor-Malmö (län 10+12)",
    "SE09P": "Småland med öarna (län 06-09)",
    "1480": "Göteborg",
    "SE0Aexkl1480": "Västsverige exkl Göteborg (län 13+14)",
    "0180": "Stockholm",
    "SE01exkl0180": "Stockholms län exkl Stockholm",
    "SE02P": "Östra Mellansverige (län 03-05+18-19)",
    "SE06P": "Norra Mellansverige (län 17+20-21)",
    "SE07+SE08": "Mellersta och Övre Norrland (län 22-25)",
}

ELECTION_AREAS = {
    "0180": "Stockholm",
    "SE01exkl0180": "Stockholms län exkl Stockholm",
    "SE06": "Norra Mellansverige",
    "SE07+SE08": "Mellersta och Övre Norrland (län 22-25)",
    "SE09": "Småland med öarna",
    "SE0A": "Västsverige",
    "SE12": "Östra Mellansverige",
    "SE2": "Södra Sverige",
    "Z01": "Sverige, totalt",
}


def validate_statistical_regions(key, plan, codes, cats):
    geography = plan["statisticalRegions"]
    expected = {
        "NUTS2": STATISTICAL_REGIONS,
        "opinionAreas": OPINION_AREAS,
        "electionAreas": ELECTION_AREAS,
    }.get(geography)
    if geography == "RIKS":
        expected = {
            f"RIKS{index}": "Stockholms län" if index == 1 else label
            for index, label in enumerate(STATISTICAL_REGIONS.values(), start=1)
        }
    require(
        plan["provider"] == "SCB"
        and expected is not None
        and codes["Region"] == list(expected)
        and all(
            cats["Region"]["label"][code].strip().casefold() == label.casefold()
            for code, label in expected.items()
        ),
        key + " unexpected statistical region",
    )


def validate_localities(key, plan, codes, cats):
    # SCB also calls counties, municipalities and national totals Region.
    # A name alone cannot tell an urban locality from its municipality.
    axis = plan["localityAxis"]
    names = json.loads(Path(__file__).with_name("localities.json").read_text())
    selected = plan["slice"][axis]
    require(
        plan["provider"] == "SCB"
        and axis in ("Region", "Tatort")
        and bool(selected)
        and codes[axis] == selected
        and len(set(selected)) == len(selected)
        and all(
            code in names and cats[axis]["label"][code].strip() == names[code]
            for code in selected
        ),
        key + " unexpected urban locality",
    )


def validate_national_region(key, plan, codes, cats):
    national = plan.get("nationalCode", "00")
    require(
        (
            codes["Region"] == [national]
            or (
                plan["provider"] == "SCB"
                and plan.get("slice", {}).get("Region") == [national]
                and cats["Region"]["label"].get(national) == "Riket"
            )
        )
        and national in ("00", "00L", "VR00", "SE", "90", "10", "SE0"),
        key + " requires national coverage",
    )
    if national == "SE0":
        require(
            plan["provider"] == "SCB"
            and cats["Region"]["label"][national] == "Sverige",
            key + " national total",
        )
    elif national == "10":
        require(
            plan["provider"] == "SCB"
            and cats["Region"]["label"][national].casefold() == "riket",
            key + " national total",
        )
    elif national in ("SE", "90"):
        require(cats["Region"]["label"][national] == "Riket", key + " national total")
    elif national != "00":
        require(
            cats["Region"]["label"][national] in ("Sweden", "All regions"),
            key + " regional aggregate",
        )


def validate_scope(key, plan, codes, cats):
    if metric := plan.get("metric"):
        labels = cats[metric["axis"]]["label"]
        require(
            labels == metric["labels"] and labels.keys() == metric["units"].keys(),
            key + " unexpected statistical measures",
        )

        if metric.get("labourSurvey"):
            require(
                cats["TypData"]["label"]
                == {
                    "O_DATA": "icke säsongrensad",
                    "O_FEL_NIVÅ": "icke säsongrensad, felmarginal ±",
                    "O_FÖR_ÅR": "icke säsongrensad, förändring ett år",
                    "O_FEL_ÅR": "icke säsongrensad, felmarginal förändring ett år ±",
                },
                key + " unexpected labour survey statistic",
            )

    if "publishedUnits" in plan:
        units = cats["ContentsCode"]["unit"]
        bases = {code: units[code]["base"] for code in codes["ContentsCode"]}
        require(bases == plan["publishedUnits"], key + " changed publication units")

    if "Landsting" in codes:
        # The pregnancy register publishes national and regional rows together.
        require(
            plan.get("slice", {}).get("Landsting") == ["00"]
            and cats["Landsting"]["label"].get("00") == "Riket",
            key + " requires the national maternity care total",
        )

    if plan.get("countyAxis"):
        validate_counties(key, plan, codes, cats)
    elif "Folkbokföring län/kommun" in codes:
        # The same axis also contains county, municipality and total rows.
        # Only the two registration categories form a non-overlapping split.
        require(
            plan["provider"] == "CSN"
            and cats["Folkbokföring län/kommun"]["label"]
            == {
                "1": "-1 Ej folkbokförd i Sverige",
                "2": "00 Sverige",
            },
            key + " unexpected registration categories",
        )

    if plan.get("statisticalRegions"):
        validate_statistical_regions(key, plan, codes, cats)
    elif plan.get("localityAxis"):
        validate_localities(key, plan, codes, cats)
    elif plan.get("productionAreas"):
        require(
            plan["provider"] == "SCB"
            and plan.get("slice", {}).get("Region") == list(PRODUCTION_AREAS)
            and codes.get("Region") == [*PRODUCTION_AREAS, "90"]
            and cats["Region"]["label"] == {**PRODUCTION_AREAS, "90": "Riket"},
            key + " unexpected agricultural production areas",
        )
    elif plan.get("settlementGroups"):
        # The three national settlement classes exclude both counties and the country total.
        require(
            plan["provider"] == "FOHM"
            and codes.get("Region") == ["31", "32", "33"]
            and cats["Region"]["label"]
            == {
                "31": "Storstäder och storstadsnära kommuner",
                "32": "Större städer och kommuner nära större stad",
                "33": "Mindre städer/tätorter och landsbygdskommuner",
            },
            key + " unexpected settlement classification",
        )
    elif "Region" in codes and plan.get("countyAxis") != "Region":
        validate_national_region(key, plan, codes, cats)
    if key in ("TAB7084", "TAB7085"):
        require(codes["AmneMiljo"] == ["GHG"], key + " expected greenhouse gases only")
    if plan["provider"] == "Eurostat":
        require(
            codes["geo"] == ["SE"] and codes["freq"] == ["A"],
            key + " requires Swedish annual data",
        )


def describe_publication(key, plan, source, d, cats, time_axis):
    provider = plan["provider"]
    source.update(
        title=d["label"],
        updated=d.get("updated"),
        method="Published annual observations",
        notes=d.get("note", []),
        licence="Eurostat reuse policy" if provider == "Eurostat" else "CC0 1.0",
    )

    if plan.get("debt"):
        source["method"] = (
            "Published figures at 1 January, across student loan schemes."
        )
        source["notes"].append(
            "Use published totals. Amounts assessed for repayment are not cash received."
        )
    elif provider == "CSN":
        source["notes"].append(
            "Use reported totals. A student can appear in several categories."
        )
    if method := plan.get("surveyMethod"):
        source["method"] = method
    elif "caseUnits" in plan:
        source["notes"].append(
            "Reported cases only. The place of infection may be unknown. Official statistics from 2023."
        )
    elif provider == "FOHM" and "measureUnits" not in plan:
        source["notes"].append(
            "The national health survey is not annual in every period. Confidence limits and response counts have separate series."
        )
    describe_period(plan, source, cats, time_axis)
    if provider == "SCB":
        source["portalUri"] = "https://statistikdatabasen.scb.se/dataset/" + key

    if plan.get("inventory"):
        annual_land.inventory_notes(source, cats, plan.get("slice", {}), time_axis)
    elif provider == "SLU":
        source["method"] = (
            "National Forest Inventory. Five-year estimates indexed by the published reference year."
        )
        source["notes"] = [re.sub("<[^>]+>", "", s) for s in source["notes"]]
        source["notes"].append(
            "Overlapping five-year windows. Check the treatment of protected and mountain areas before comparing periods."
        )
    if provider == "Courts":
        source["notes"].append(
            "Year-end balances are stocks. Incoming and decided cases are flows. A case can be counted at more than one court level."
        )


def describe_period(plan, source, cats, time_axis):
    provider = plan["provider"]
    if plan.get("period") == "halfYear" and provider == "CSN":
        source["method"] = (
            "Published half years. Compare the same half across years. Study periods and payment dates can differ."
        )
        source["notes"].append(
            "A student can appear in both halves. Do not sum recipient counts across halves."
        )
    elif plan.get("period") == "halfYear":
        source["method"] = (
            "Each series follows the same calendar half across years. Compare prices or holdings within a half."
        )
    elif plan.get("period") == "daily":
        source["method"] = (
            "Compare the same calendar date across years. February 29 occurs only in leap years."
        )
    elif plan.get("period") == "weekly":
        source["method"] = (
            "Compare the same ISO week across week-years. Week 53 occurs only in some years."
        )
    elif plan.get("period") == "monthly":
        source["method"] = (
            plan.get("surveyMethod")
            or "Published monthly observations. Each series follows one calendar month across years."
        )
    elif plan.get("period") == "quarterly":
        source["method"] = (
            "Published quarterly observations. Each series follows one calendar quarter across years."
        )
    elif plan.get("period") or time_axis == "Läsår":
        periods = ", ".join(cats[time_axis]["label"].values())
        source["notes"].append("Published periods by ending year: " + periods + ".")


def time_dimension(key, plan, ids):
    provider = plan["provider"]
    if plan.get("debt") or plan.get("period") == "repaymentReview":
        require(provider == "CSN", key + " unexpected loan provider")
        return "Skuldberäkningsdatum"
    if provider == "SLU":
        return annual_land.inventory_period(ids)
    if provider == "FOHM" and plan.get("period") in (
        "julyToJune",
        "decemberToNovember",
    ):
        return "Period"
    if provider == "FOHM" and plan.get("period") == "surveillanceSeason":
        require(
            "Vecka" in ids and "År" not in ids, key + " ambiguous surveillance season"
        )
        return "Säsong"
    if provider == "FOHM" and plan.get("period") == "daily":
        return "Dag"
    if provider == "FOHM" and plan.get("period") == "weekly":
        if key == "FOHM-zPCRtestVhist":
            require(
                "År" not in ids and "År och vecka" not in ids, key + " ambiguous week"
            )
            return "Vecka"
        return "År och vecka"
    if provider == "FOHM" and plan.get("period") in ("monthly", "quarterly"):
        expected = (
            {"År och kvartal"}
            if plan["period"] == "quarterly"
            else {"Månad", "År och månad"}
        )
        candidates = expected.intersection(ids)
        require(len(candidates) == 1, key + " prescription calendar")
        return candidates.pop()
    if plan.get("period") == "halfYear" and provider == "CSN":
        candidates = {"Kalenderhalvår", "Kalenderår", "Studiehalvår"}.intersection(ids)
        require(provider == "CSN" and len(candidates) == 1, key + " half-year axis")
        return candidates.pop()
    if year_axis := plan.get("yearAxis"):
        if provider == "FOHM" and year_axis == "Barnets födelseår":
            require("År" not in ids, key + " ambiguous child cohort")
            return year_axis
        require(
            provider == "CSN"
            and year_axis
            in ("År", "Inbetalningsår", "Betalningsår", "Läsår", "Studieår"),
            key + " unexpected annual period",
        )
        return year_axis
    return TIME_AXES[provider]


def prescription_period(code, label, quarterly):
    # The health tables alternate between full and abbreviated summer month
    # names. Verify the Swedish label independently of the numeric slot.
    if quarterly:
        match = re.fullmatch(r"([0-9]{4})Q([1-4])", code)
        return match and label.casefold() == f"{match[1]} kvartal {match[2]}"
    match = re.fullmatch(r"([0-9]{4})M(0[1-9]|1[0-2])", code)
    if not match:
        return False
    months = "jan feb mar apr maj jun jul aug sep okt nov dec".split()
    month = months[int(match[2]) - 1]
    names = [month, month + "i"] if month in ("jun", "jul") else [month]
    return label in [f"{match[1]} {name}" for name in names]


def time_columns(key, plan, axis, codes, categories):
    """Keep the original cell offsets when comparing a calendar period across years."""
    provider = plan["provider"]
    period = plan.get("period")
    if period == "halfYear" and provider == "CSN":
        # The source renumbers periods from zero in each table, including autumn-only releases.
        require("Half" not in categories, key + " half-year axis collision")
        columns = defaultdict(list)
        seen = set()
        for offset, code in enumerate(codes):
            label = categories[axis]["label"][code]
            # One RG grant wave has an accented a in the published half-year label.
            if key == "CSN-SURGSVA01a" and label == "2021 hálvår 2":
                label = "2021 halvår 2"
            match = re.fullmatch(r"([0-9]{4}) halvår ([12])", label)
            require(match and 1749 <= int(match[1]) <= 2100, key + " invalid half year")
            require(match[0] not in seen, key + " duplicate half year")
            seen.add(match[0])
            columns[match[2]].append((offset, int(match[1])))
        return columns

    if period == "surveillanceSeason":
        # Week 27 starts the season in the preceding calendar year.
        weeks = [*range(27, 54), *range(1, 27)]
        expected = {f"W{week:02}": f"Vecka {week}" for week in weeks}
        require(
            categories["Vecka"]["label"] == expected, key + " unexpected week labels"
        )
        require(
            ordered(categories["Vecka"], len(weeks)) == list(expected),
            key + " unexpected season boundary",
        )
    if period not in ("monthly", "quarterly", "halfYear", "weekly", "daily"):
        years = observation_years(provider, axis, codes, categories, period)
        require(
            len(set(years)) == len(years) and all(1749 <= y <= 2100 for y in years), key
        )
        return {None: list(enumerate(years))}

    return calendar_columns(key, plan, axis, codes, categories)


def surveillance_days(key, codes, labels):
    """Align reporting dates by month and day without shifting March in leap years."""
    columns = defaultdict(list)
    seen = set()
    for offset, code in enumerate(codes):
        label = labels[code]
        day = date.fromisoformat(label)
        # One published week has a five-digit year in the code only.
        known_typo = (
            key == "FOHM-acov19DAG"
            and date(2024, 9, 2) <= day <= date(2024, 9, 8)
            and code == "20224" + label[4:]
        )
        require(
            label == day.isoformat() and (code == label or known_typo),
            key + " invalid reporting date",
        )
        require(day not in seen, key + " duplicate reporting date")
        seen.add(day)
        columns[day.strftime("%m%d")].append((offset, day.year))
    return columns


def calendar_columns(key, plan, axis, codes, categories):
    period = plan["period"]
    dimension, pattern = {
        "halfYear": ("Half", r"[0-9]{4}H[12]"),
        "quarterly": ("Quarter", r"[0-9]{4}[Kk][1-4]"),
        "daily": ("CalendarDay", r"[0-9]{4}D(0[1-9]|1[0-2])[0-9]{2}"),
        "weekly": ("Week", r"[0-9]{4}V[0-9]{2}"),
        "monthly": ("Month", r"[0-9]{4}M(0[1-9]|1[0-2])"),
    }[period]
    health = (
        plan["provider"] == "FOHM"
        and period in ("monthly", "quarterly", "weekly", "daily")
        and axis == time_dimension(key, plan, categories)
    )
    require(health or (plan["provider"] == "SCB" and axis == "Tid"), key)
    require(dimension not in categories, key)
    if health and period == "daily":
        return surveillance_days(key, codes, categories[axis]["label"])
    columns = defaultdict(list)
    require(
        len({code.upper() for code in codes}) == len(codes), key + " duplicate period"
    )
    for offset, code in enumerate(codes):
        label = categories[axis]["label"][code]
        if health and period == "weekly":
            week = re.fullmatch(r"([0-9]{4})W([0-9]{2})", code)
            if axis == "Vecka":
                # The early testing release prints the year only in the code.
                valid = (
                    week
                    and week[1] == "2020"
                    and 8 <= int(week[2]) <= 39
                    and label == f"V {int(week[2])}"
                )
            else:
                valid = week and label == f"{week[1]} v {int(week[2])}"
        elif health:
            valid = prescription_period(code, label, period == "quarterly")
        else:
            valid = re.fullmatch(pattern, code) and label == code
        require(valid, key + f" invalid {period} period")
        year = int(code[:4])
        require(1749 <= year <= 2100, key)
        if period == "daily":
            # Use month and day so March stays aligned across leap years.
            last_day = calendar.monthrange(year, int(code[5:7]))[1]
            require(1 <= int(code[7:]) <= last_day, key + " invalid calendar date")
        if period == "weekly":
            # The week containing 28 December is always the last ISO week.
            last_week = date(year, 12, 28).isocalendar().week
            require(1 <= int(code[5:]) <= last_week, key + " invalid ISO week")
        columns[code[5:]].append((offset, year))
    return columns


def published_points(values, flags, start, stride, columns, through_year):
    points = []
    for offset, year in columns:
        if not 1950 <= year <= through_year:
            continue
        index = start + stride * offset
        value = values[index] if isinstance(values, list) else values.get(str(index))
        flag = flags.get(str(index))
        if value is not None or flag:
            points.append(dict(year=year, value=value, flag=flag))
    return sorted(points, key=lambda point: point["year"])


# These tables retain their history as new months and quarters arrive.
# Pin both ends so a changed back series also requires review.
CALENDAR_SERIES = {
    "TAB2907": ("monthly", "2005M01", "2026M11"),
    "TAB2953": ("quarterly", "2005K1", "2026K3"),
    "TAB2954": ("monthly", "2005M01", "2026M11"),
    "TAB6748": ("quarterly", "1993K1", "2026K3"),
    "TAB6809": ("monthly", "2025M01", "2026M09"),
    "TAB6811": ("monthly", "2025M01", "2026M09"),
    "TAB6387": ("monthly", "2001M01", "2026M11"),
    "TAB6509": ("monthly", "2001M01", "2026M11"),
    "TAB6510": ("monthly", "2001M01", "2026M11"),
    "TAB6512": ("monthly", "2005M01", "2026M11"),
    "TAB6516": ("quarterly", "2001K1", "2026K3"),
    "TAB6522": ("quarterly", "2001K1", "2026K3"),
    "TAB6524": ("quarterly", "2001K1", "2026K3"),
    "TAB6528": ("quarterly", "2005K1", "2026K3"),
}


def complete_calendar_series(period, codes, window):
    frequency, start, end = window
    if period != frequency:
        return False
    suffixes = (
        [f"M{month:02}" for month in range(1, 13)]
        if period == "monthly"
        else ["K1", "K2", "K3", "K4"]
    )
    return codes == [
        f"{year}{suffix}"
        for year in range(int(start[:4]), int(end[:4]) + 1)
        for suffix in suffixes
        if start <= f"{year}{suffix}" <= end
    ]


def reviewed_calendar_window(key, period, codes):
    """Match the exact 2026 releases reviewed separately from annual surveys."""
    if key in CALENDAR_SERIES:
        return complete_calendar_series(period, codes, CALENDAR_SERIES[key])
    if period == "quarterly" and key == "TAB6730":
        return codes == ["2026K1", "2026K2", "2026K3"]
    if period != "monthly":
        return False

    if key in ("TAB4709", "TAB4710"):
        # The short-term pay tables replace the previous month at each release.
        return codes == ["2026M10"]

    # The price releases include November. Adjusted trade ends in October.
    if key in ("TAB6479", "TAB6599", "TAB1030", "TAB2652"):
        last_month = 11
    elif key in ("TAB6964", "TAB6966"):
        last_month = 10
    else:
        return False
    return codes == [f"2026M{month:02}" for month in range(1, last_month + 1)]


def jsonstat(key, plan, raw, source):
    d = json.loads(raw)
    ids, sizes = d["id"], d["size"]
    provider = plan["provider"]
    time_axis = time_dimension(key, plan, ids)

    require(
        d["class"] == "dataset"
        and ids == plan["dimensions"]
        and len(sizes) == len(ids)
        and time_axis in ids
        and 0 < prod(sizes) <= 150000,
        key,
    )
    require(
        d["source"] == ("ESTAT" if provider == "Eurostat" else plan["publisher"]),
        key + " publisher",
    )

    cats = {k: d["dimension"][k]["category"] for k in ids}
    codes = {k: ordered(cats[k], n) for k, n in zip(ids, sizes)}
    validate_scope(key, plan, codes, cats)

    # JSON-stat uses row-major order. CSN places year before sex and measure.
    strides = {k: prod(sizes[i + 1 :]) for i, k in enumerate(ids)}
    time_codes = codes.pop(time_axis)
    periods = time_columns(key, plan, time_axis, time_codes, cats)
    # A new survey wave can be final while other tables still contain partial years.
    through_year = plan.get("throughYear", 2025)
    if through_year != 2025:
        require(
            through_year == 2026
            and (
                (
                    provider in ("FOHM", "SCB")
                    and plan.get("period") in (None, "fourYear")
                )
                or (
                    provider == "SCB"
                    and reviewed_calendar_window(key, plan.get("period"), time_codes)
                )
            ),
            key + " unreviewed publication window",
        )

    for axis, selection in plan.get("slice", {}).items():
        require(set(selection) <= set(codes[axis]), key + " unknown category")
        codes[axis] = selection

    vals, flags = d["value"], d.get("status", {})
    if isinstance(vals, list):
        require(len(vals) == prod(sizes), key + " truncated data")
    else:
        require(all(0 <= int(k) < prod(sizes) for k in vals), key + " sparse data")

    describe_publication(key, plan, source, d, cats, time_axis)

    # Fixed national dimensions are implicit. Settlement groups identify distinct series.
    implicit = {"freq", "geo"}
    if not (
        plan.get("settlementGroups")
        or plan.get("productionAreas")
        or plan.get("statisticalRegions")
        or plan.get("localityAxis") == "Region"
        or plan.get("countyAxis") == "Region"
    ):
        implicit.add("Region")
    for combo in product(*codes.values()):
        dims = dict(zip(codes, combo))
        axes = [
            dict(dimension=k, code=v, label=cats[k]["label"][v].strip())
            for k, v in dims.items()
        ]
        labels = [
            a["label"]
            for a in axes
            if a["dimension"] not in implicit and a["code"] != "EliminatedValue"
        ]
        start = sum(strides[k] * cats[k]["index"][v] for k, v in dims.items())
        series_id = ":".join(
            [key]
            + [
                quote(v, safe="")
                for k, v in dims.items()
                if k not in implicit and v != "EliminatedValue"
            ]
        )

        dimension, prefix = {
            "halfYear": ("Half", "H"),
            "quarterly": ("Quarter", "Q"),
            "daily": ("CalendarDay", "D"),
            "weekly": ("Week", "W"),
        }.get(plan.get("period"), ("Month", "M"))
        for slot, columns in periods.items():
            points = published_points(
                vals, flags, start, strides[time_axis], columns, through_year
            )
            if not any(point["value"] is not None for point in points):
                continue
            label = f"{prefix}{slot}" if slot and prefix != "M" else slot
            extra = [dict(dimension=dimension, code=slot, label=label)] if slot else []
            yield dict(
                id=f"{series_id}:{prefix}{slot}" if slot else series_id,
                axes=axes + extra,
                label=" · ".join(labels + ([label] if slot else [])),
                unit=unit_for(key, dims, cats, plan),
                points=points,
            )


def aggregate(key, raw, source):
    groups = defaultdict(dict)
    if key in BANK:
        title, unit = BANK[key]
        source.update(
            title=title,
            method="Unweighted mean of published daily observations, all 12 months required",
            notes=[
                "Not calendar-day weighted. Exchange rates are SEK per unit of foreign currency."
            ],
            licence="Sveriges Riksbank, source attribution",
        )
        for r in json.loads(raw):
            day = date.fromisoformat(r["date"])
            require(day not in groups[day.year], "Duplicate day")
            groups[day.year][day] = (r["value"], None)
    else:
        rows = list(csv.reader(raw.decode("utf-8-sig").splitlines(), delimiter=";"))
        require(
            rows[1][1] == key[4:]
            and rows[4][:3] == ["Lufttemperatur", "medel, 1 gång per månad", "celsius"],
            key,
        )
        title, unit = rows[1][0] + " · air temperature", "°C"
        source.update(
            title=title,
            portalUri=SMHI_RECORD,
            licence="CC BY 4.0",
            method="Station mean of 12 monthly mean temperatures, equal month weights",
            notes=[
                "Station observation, not a national average. Flags are the distinct SMHI quality codes in the year. Station locations may change."
            ],
        )
        for r in rows:
            if len(r) < 5 or not re.fullmatch(r"\d{4}-\d{2}", r[2]):
                continue
            day = date.fromisoformat(r[2] + "-01")
            require(day not in groups[day.year], key + " duplicate month")
            groups[day.year][day] = (float(r[3]), r[4])
    points = []
    for year, obs in sorted(groups.items()):
        if year > 2025 or year < 1950 or len({d.month for d in obs}) != 12:
            continue
        flags = ",".join(sorted({f for v, f in obs.values() if f}))
        points.append(
            dict(
                year=year,
                value=round(mean(v for v, f in obs.values()), 6),
                flag=flags or None,
                samples=len(obs),
            )
        )
    yield dict(id=key, axes=[], label=title, unit=unit, points=points)


def link_migration(series, sources):
    """Continue all-age flows across the 2025 change in age bands and measure codes."""
    previous = {}
    keep = []
    for row in series:
        if row["sourceId"] != "TAB6039":
            continue
        axes = {a["dimension"]: a for a in row["axes"]}
        require(
            axes["Alder"]["code"] == "SAMA"
            and axes["Fodelselandgrupp"]["code"] == "SAMT2",
            "Unexpected migration population",
        )
        key = (
            axes["UtInFlyttnLand"]["code"],
            axes["Kon"]["code"],
            axes["ContentsCode"]["label"],
        )
        require(key not in previous, "Duplicate historical migration series")
        previous[key] = row
    if not previous:
        return series
    for row in series:
        if row["sourceId"] != "TAB6656":
            keep.append(row)
            continue
        axes = {a["dimension"]: a for a in row["axes"]}
        if axes["Alder"]["code"] != "TotSA":
            keep.append(row)
            continue
        sex = axes["Kon"]["code"]
        key = (
            axes["UtInFlyttnLand"]["code"],
            "1+2" if sex == "TotSa" else sex,
            axes["ContentsCode"]["label"],
        )
        old = previous.pop(key, None)
        if old is None:
            keep.append(row)
            continue
        require(
            axes["Fodelselandgrupp"]["code"] == "SAMT2"
            and old["unit"] == row["unit"] == "moves"
            and all(p["year"] < 2025 for p in old["points"])
            and [p["year"] for p in row["points"]] == [2025],
            "Incompatible migration continuation",
        )
        old["points"].append(dict(row["points"][0], publication="TAB6656"))
    if len(keep) < len(series):
        source = next(s for s in sources if s["id"] == "TAB6039")
        source["notes"].append(
            "All-age series continue in 2025 with statistical disclosure adjustments. Check observation attribution."
        )
    return keep


def verify_attribution(key, plan, source, record):
    if plan["provider"] in annual_services.ATTRIBUTION_REQUIRED:
        licence = "licenses/by/4.0/"
    else:
        licence = "publicdomain/zero/1.0/"

    require(
        any(
            s.removesuffix("/deed.sv").rstrip("/") == prefix + licence[:-1]
            for prefix in (
                "https://creativecommons.org/",
                "http://creativecommons.org/",
            )
            for s in record["licences"]
        ),
        key + " licence",
    )
    require(record["publisher"] == plan["publisher"], key + " publisher")
    if plan["provider"] == "SwedishPolls":
        # The portal omits a publisher. Credit the archive identified by the
        # dataset URI only for its reviewed distribution.
        require(
            source["portalUri"] == "https://github.com/MansMeg/SwedishPolls"
            and source["url"]
            == "https://raw.githubusercontent.com/MansMeg/SwedishPolls/master/Data/Polls.csv",
            key + " unrecognised polling archive",
        )
        source["publisher"] = "SwedishPolls (MansMeg/SwedishPolls)"


def verify_indicator(key, layout, source):
    kpi = layout["indicator"]
    require(source["portalUri"].endswith("/kpi/" + kpi), key + " indicator")
    if "comparison" in layout:
        first, _ = next(municipal_comparisons.requests(layout))
        require(source["url"] == first, key + " comparison indicator")
    else:
        require(
            kpi in source["url"].split("/")[-3].split(",")
            and source["url"].endswith("/municipality/0000"),
            key + " national indicator",
        )


def verify_layout(key, plan, source, records):
    record = records[source["portalUri"]]
    verify_attribution(key, plan, source, record)

    if plan["layout"].get("housingTransfers"):
        # Adjacent reporting years on the same record have different licences.
        require(
            any(
                source["url"] in item["downloads"] + item["accessUrls"]
                and any(
                    licence.rstrip("/").endswith("/licenses/by/4.0")
                    for licence in item["licences"]
                )
                for item in record["distributions"]
            ),
            key + " distribution requires CC BY 4.0",
        )

    if plan["provider"] == "Kolada":
        verify_indicator(key, plan["layout"], source)
    else:
        urls = plan["layout"].get("urls", {"single": source["url"]})
        linked = {
            u for d in record["distributions"] for u in d["accessUrls"] + d["downloads"]
        }
        if plan["provider"] in ("Avropa", "MYH"):
            require(
                registers.listing_link(plan["provider"], source["url"], linked),
                key + " unlinked register",
            )
        elif plan["provider"] == "InvasiveSpecies":
            require(
                source["title"] == record["title"]
                and species.linked(
                    record, linked, source["url"], plan["layout"]["name"]
                ),
                key + " unlinked species distribution",
            )
        elif plan["provider"] == "KSamsok":
            require(
                record["title"] == source["title"] == record["publisher"]
                and catalogue_counts.collection_link(
                    source["url"], linked, record["title"]
                ),
                key + " unlinked heritage collection",
            )
        elif plan["provider"] == "Swedac":
            require(
                record["title"] == source["title"]
                and registers.accreditation_area_is_unique(record, records.values())
                and registers.accreditation_link(
                    source["url"], linked, record["title"]
                ),
                key + " unlinked accreditation area",
            )
        elif plan["provider"] == "SMHI":
            require(
                annual_weather.archive_link(plan["layout"], source["url"], linked),
                key + " unlinked weather archive",
            )
        elif plan["provider"] == "OceanObs":
            require(
                annual_ocean.archive_link(plan["layout"], source["url"], linked),
                key + " unlinked ocean archive",
            )
        elif plan["provider"] == "NatureArchive" and "programme" in plan["layout"]:
            require(
                public_inventories.monitoring_link(
                    plan["layout"]["layer"], source["url"], linked
                ),
                key + " unlinked monitoring layer",
            )
        elif plan["provider"] == "HydroObs":
            require(
                annual_flow.archive_link(
                    plan["layout"]["station"],
                    source["url"],
                    linked,
                    plan["layout"].get("parameter", "1"),
                ),
                key + " unlinked discharge archive",
            )
        elif plan["provider"] == "SHARK":
            require(
                annual_marine.archive_link(
                    plan["layout"]["resource"], source["url"], linked
                ),
                key + " unlinked monitoring archive",
            )
        elif plan["provider"] == "PRV":
            require(
                annual_patents.CATALOGUE in linked
                and source["url"] == annual_patents.ARCHIVE,
                key + " unlinked patent archive",
            )
        elif plan["provider"] == "Nobel":
            # The catalogue URL redirects to version 2.1. Pin that target explicitly.
            require(
                "https://api.nobelprize.org/2/nobelPrizes" in linked
                and source["url"]
                == "https://api.nobelprize.org/2.1/nobelPrizes?limit=1000",
                key + " unlinked prize history",
            )
        elif plan["provider"] == "PTS":
            require(
                annual_connectivity.workbook_link(source["url"], linked),
                key + " unlinked workbook",
            )
        else:
            require(set(urls.values()) <= linked, key + " unlinked distribution")

    verify_report_links(key, plan, source, records)


def verify_report_links(key, plan, source, records):
    for year, part in plan["layout"].get("files", {}).items():
        if plan["provider"] == "KB":
            require(
                part["portalUri"] == source["portalUri"]
                and annual_libraries.report_link(year, part),
                key + " unverified library report",
            )
            continue
        entry = records[part["portalUri"]]
        verify_attribution(key, plan, source, entry)
        require(
            entry["kind"] == "DATASET"
            and any(
                part["url"] in d["accessUrls"] + d["downloads"]
                for d in entry["distributions"]
            ),
            key + " unverified report",
        )


def precipitation(key, raw, source, records):
    record = records[source["portalUri"]]
    parameter = (
        "https://opendata-download-metobs.smhi.se/api/version/latest/parameter/23.json"
    )
    station = key.removeprefix("SMHI-rain-")
    expected = f"https://opendata-download-metobs.smhi.se/api/version/1.0/parameter/23/station/{station}/period/corrected-archive/data.csv"
    require(
        station.isdecimal()
        and source["provider"] == "SMHI"
        and source["url"] == expected
        and source["publisher"] == record["publisher"]
        and "https://creativecommons.org/licenses/by/4.0/" in record["licences"]
        and any(
            parameter in d["downloads"] + d["accessUrls"]
            for d in record["distributions"]
        ),
        key + " unverified monthly precipitation",
    )
    name, points = annual_activity.annual_precipitation(raw, station)
    title = name + " · precipitation"
    source.update(title=title, licence="CC BY 4.0")
    yield dict(id=key, axes=[], label=title, unit="mm", points=points)


def read_series(key, plan, raw, source, cache, records, retrieved):
    if plan["provider"] == "NV":
        reader = monitoring.snapshot(
            key, plan, raw, source, records[source["portalUri"]]
        )
    elif key.startswith("SMHI-daily-"):
        reader = temperature.extremes(key, raw, source, records[source["portalUri"]])
    elif key.startswith("SMHI-rain-"):
        reader = precipitation(key, raw, source, records)
    elif plan.get("layout", {}).get("snapshot"):
        verify_layout(key, plan, source, records)
        reader = registers.snapshot(key, raw, source, retrieved, plan["layout"])
    elif "layout" in plan:
        verify_layout(key, plan, source, records)
        reader = annual_services.project(key, plan, raw, source, cache)
    elif "csv" in plan:
        reader = annual_csv.project(key, plan, raw, source)
    elif "dimensions" in plan:
        reader = jsonstat(key, plan, raw, source)
    else:
        reader = aggregate(key, raw, source)

    rows = list(reader)
    require(rows, key + " empty")

    if "csv" in plan:
        record = records[source["portalUri"]]
        require(
            any(
                source["url"] in d["accessUrls"] + d["downloads"]
                for d in record["distributions"]
            ),
            key + " CSV not linked by publisher",
        )
    if uri := source.get("portalUri"):
        require(
            uri in records and records[uri]["kind"] == "DATASET",
            key + " missing portal record",
        )
        if (
            plan["provider"] in ("SCB", "FOHM", "CSN", "SLU", "Courts", "NV")
            or "csv" in plan
        ):
            require(
                any("publicdomain/zero/" in s for s in records[uri]["licences"]),
                key + " licence",
            )
    return rows


def assign_source(key, rows, seen):
    for s in rows:
        require(
            s["id"] not in seen and s["unit"] and s["points"], key + " invalid series"
        )
        seen.add(s["id"])
        for point in s["points"]:
            v = point["value"]
            require(
                v is None or (type(v) in (float, int) and isfinite(v)),
                key + " nonnumeric",
            )
        s["sourceId"] = key


def append_continuations(cache, plans, series, sources):
    # Append only reviewed, non-overlapping years to existing identities.
    indexed = {s["id"]: s for s in series}
    provenance = {s["id"]: s for s in sources}
    for key, plan in plans.items():
        spec = plan.get("layout", {})
        if "continuation" not in spec:
            continue

        targets = spec["continuation"]
        # Require a matching boundary year for each category, then one cell per extension year.
        boundary = spec["since"] - 1
        pending = {(kind, y) for kind in targets for y in range(boundary, 2026)}
        for row in annual_public.table((cache / key).read_bytes(), spec):
            if row[spec["national"]] != "Riket":
                continue
            year = int(row[spec["year"]])
            if not boundary <= year <= 2025:
                continue
            kind = row[spec["kind"]]
            require(
                (kind, year) in pending, key + " duplicate or unknown accommodation"
            )
            pending.remove((kind, year))

            target = indexed[targets[kind]]
            value = int(row[spec["column"]])
            prior = [p["value"] for p in target["points"] if p["year"] == year]
            if year == boundary:
                require(prior == [value], key + " incompatible boundary year")
                continue
            require(
                target["unit"] == "number" and not prior and value >= 0,
                key + " overlapping or incompatible series",
            )
            target["points"].append(
                dict(year=year, value=value, flag=None, publication=key)
            )
        require(not pending, key + " missing continuation")

        for target in targets.values():
            item = indexed[target]
            item["points"].sort(key=lambda p: p["year"])
            notes = provenance[item["sourceId"]]["notes"]
            if spec["credit"] not in notes:
                notes.append(spec["credit"])


def build(cache, plans, records, retrieved):
    sources, series, seen = [], [], set()
    for key, plan in plans.items():
        raw = (cache / key).read_bytes()
        source = dict(
            id=key,
            sha256=hashlib.sha256(raw).hexdigest(),
            **{
                k: v
                for k, v in plan.items()
                if k
                not in (
                    "dimensions",
                    "body",
                    "slice",
                    "unit",
                    "nationalCode",
                    "inventory",
                    "measureUnits",
                    "caseUnits",
                    "yearAxis",
                    "metric",
                    "surveyMethod",
                    "throughYear",
                    "countyAxis",
                    "localityAxis",
                    "statisticalRegions",
                    "settlementGroups",
                    "productionAreas",
                    "officialCountyNames",
                    "period",
                    "statisticUnits",
                    "debt",
                    "publishedUnits",
                    "csv",
                    "layout",
                )
            },
        )
        rows = read_series(key, plan, raw, source, cache, records, retrieved)
        assign_source(key, rows, seen)

        sources.append(source)
        series.extend(rows)

    append_continuations(cache, plans, series, sources)
    return dict(sources=sources, series=link_migration(series, sources))
