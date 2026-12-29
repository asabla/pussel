"""Export the reviewed snapshot to CSV for R, pandas, SQL or a spreadsheet."""

import csv
import gzip
import io
import json
import re
import sys
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
INTERVAL_MEASURES = {
    "workplaceNoise",
    "physicalWorkload",
    "jobStrain",
    "occupationalCareAccess",
    "trafficSleepByOrigin",
    "trafficSleepByBackground",
    "trafficSleepByAge",
    "otherDrugsByAge",
    "cannabisByAge",
    "drugUseByAge",
    "medicineMisuseByAge",
    "vapingByAge",
    "gamblingByAge",
    "foregoneServices",
    "exhaustDisturbance",
    "heatByGreenery",
    "breathingTriggers",
    "trafficSleep",
    "tattooColoursByDisability",
    "tattooArea",
    "airQualitySensitivity",
    "airQualityAsthma",
    "outdoorSymptoms",
}
COLUMNS = {
    "passenger_cars_in_use": "TAB1278:10:TK1001AC",
    "domestic_transport_kt_co2e": "TAB1733:CO2-ekv.:8.0:0:000006UH",
    "renewables_transport_pct": "sdg_07_40:REN_TRA:PC",
    "road_deaths": "sdg_11_40:TOTAL:NR",
    "net_wind_gwh": "TAB1010:Vind:EN0105A4",
    "net_solar_gwh": "TAB1010:sol:EN0105A4",
    "renewables_final_energy_pct": "sdg_07_40:REN:PC",
    "national_kt_co2e_excl_lulucf_intl_transport": "TAB4698:CO2-ekv.:0.1:0000018Q",
    "gdp_volume_change_pct": "TAB5621:BNPM:000004M9",
    "gdp_per_capita_2020_eur": "sdg_08_10:CLV20_EUR_HAB:B1GQ",
    "general_govt_debt_pct_gdp": "gov_10dd_edpt1:PC_GDP:S13:GD",
    "cpi_2020_100": "TAB7052:000001Z8",
    "policy_rate_daily_mean_pct": "SECBREPOEFF",
    "sek_per_eur_daily_mean": "SEKEURPMI",
    "sek_per_usd_daily_mean": "SEKUSDPMI",
    "unemployment_age_15_74_pct": "une_rt_a:Y15-74:PC_ACT:T",
    "women_salary_pct_men_unweighted": "TAB4271:0000:000000D3",
    "tertiary_education_age_25_34_pct": "sdg_04_20:T:Y25-34:PC:ED5-8",
    "csn_studiemedel_domestic_recipients": "CSN-SUSMSVE11:0:0:0:2:0",
    "csn_studiemedel_domestic_sek_million": "CSN-SUSMSVE11:0:0:0:2:1",
    "health_spending_pct_gdp": "TAB5057:000002OZ",
    "life_expectancy_birth_years": "demo_mlexpec:YR:T:Y_LT1",
    "self_reported_good_health_age_16_84_pct": "FOHM-hlv1allmaald:01:01:30:00",
    "organic_share_agricultural_area_pct": "sdg_02_40:PC_UAA:UAAXK0000:TOTAL",
    "goteborg_a_mean_monthly_deg_c": "SMHI71420",
    "abisko_aut_mean_monthly_deg_c": "SMHI188790",
}


def safe(v):
    if isinstance(v, list):
        return json.dumps(v, ensure_ascii=False)
    if isinstance(v, str) and re.match(r"^\s*[=+@-].+", v):
        return "'" + v
    return v


def table(archive, name, fields, rows):
    with (
        archive.open(name + ".csv", "w") as stream,
        io.TextIOWrapper(stream, encoding="utf-8-sig", newline="") as f,
    ):
        writer = csv.writer(f)
        writer.writerow(fields)
        for row in rows:
            writer.writerow(safe(row.get(k)) for k in fields)


def hotel_demand(lookup):
    """Align the published totals before deriving revenue per guest night at 2019 prices."""
    cpi = lookup["cpi_2020_100"]
    for year in range(2019, 2026):
        nights = lookup["tourism_hotelNights"].get(year)
        revenue = lookup["tourism_hotelRevenue"].get(year)
        value = None
        if nights and revenue is not None and cpi.get(year) and cpi.get(2019):
            value = round(revenue / nights * cpi[2019] / cpi[year], 2)
        yield dict(
            year=year,
            guest_nights=nights,
            revenue_sek=revenue,
            cpi_2020_100=cpi.get(year),
            revenue_per_guest_night_2019_sek=value,
        )


def environmental_survey(topics, series):
    """Align the same response across estimates, limits and sample size."""
    for topic in topics:
        for group in topic["groups"]:
            if group["dimensions"][-3:] != ["Age", "Sex", "Statistic"]:
                continue
            if (
                topic["field"] == "environmentalHealth"
                or group["field"] == "climateResponses"
            ):
                path = "sweden." + topic["field"] + "." + group["field"]
                yield from survey_responses(path, group, series)


def survey_responses(path, group, series):
    for row in survey_statistics(path, group, series):
        categories = row.pop("categories")
        row["age"] = categories.pop("Age")
        row["sex"] = categories.pop("Sex")
        row["categories"] = json.dumps(categories, ensure_ascii=False)
        yield row


def adult_breakdowns(topics, series):
    """Match adult survey statistics within one published breakdown and wave."""
    for topic in topics:
        if topic["field"] not in ("environmentalHealth", "climate"):
            continue
        for group in topic["groups"]:
            if group["dimensions"][-4:] != ["Breakdown", "Group", "Sex", "Statistic"]:
                continue
            if group["dimensions"][0] == "Category":
                # Children's surveys have a single category and no response counts.
                continue
            path = f"sweden.{topic['field']}.{group['field']}"
            for row in survey_statistics(path, group, series):
                categories = row.pop("categories")
                for name in ("Breakdown", "Group", "Sex"):
                    row[name.lower()] = categories.pop(name)
                row["categories"] = json.dumps(categories, ensure_ascii=False)
                yield row


def school_health(topics, series):
    """Separate the school health waves from the living conditions survey."""
    yield from survey_breakdowns(topics, series, "schoolLife")


def survey_breakdowns(topics, series, subject):
    for topic in topics:
        if topic["field"] != subject:
            continue
        for group in topic["groups"]:
            if group["dimensions"] != [
                "Category",
                "Breakdown",
                "Group",
                "Sex",
                "Statistic",
            ]:
                continue
            path = f"sweden.{subject}.{group['field']}"
            for row in survey_statistics(path, group, series):
                categories = row.pop("categories")
                yield {**row, **{k.lower(): v for k, v in categories.items()}}


def occupation_profiles(topics, series):
    """Keep the classification snapshot separate from the salary survey years."""
    work = next(t for t in topics if t["field"] == "work")
    groups = {g["field"]: g for g in work["groups"]}
    profiles = {}
    links = {
        "Skills": "skills",
        "Job titles": "titles",
        "International groups": "groups",
    }
    for item in groups["occupationLinks"]["items"]:
        occupation, link = item["values"]
        row = profiles.setdefault(occupation, {"occupation": occupation})
        (point,) = series[item["id"]]["points"]
        if row.setdefault("snapshotYear", point["year"]) != point["year"]:
            raise ValueError(f"Mixed classification years for {occupation}")
        column = links[link]
        row[column] = point["value"]
        row[column + "Id"] = item["id"]

    # Only an exact canonical occupation match can supply a salary.
    for item in groups["payByOccupation"]["items"]:
        sector, occupation, sex, metric = item["values"]
        if occupation not in profiles or (sector, sex, metric) != (
            "All",
            "All",
            "Monthly salary",
        ):
            continue
        row = profiles[occupation]
        if "payId" in row or item["unit"] != "SEK/month":
            raise ValueError(f"Unexpected salary series for {occupation}")
        row["payId"] = item["id"]
        for point in series[item["id"]]["points"]:
            row[f"monthlySEK{point['year']}"] = point["value"]
    yield from (profiles[name] for name in sorted(profiles))


def survey_statistics(path, group, series):
    columns = {
        "Share": "estimate_pct",
        "Lower confidence limit": "lower_pct",
        "Upper confidence limit": "upper_pct",
        "Responses": "responses",
    }
    rows = {}
    for item in group["items"]:
        categories = dict(zip(group["dimensions"], item["values"], strict=True))
        statistic = categories.pop("Statistic")
        choices = tuple(categories.values())
        column = columns[statistic]
        expected = "responses" if column == "responses" else "%"
        if item["unit"] != expected:
            raise ValueError(f"Unexpected {statistic} unit in {path}")

        source = series[item["id"]]
        for point in source["points"]:
            if point["value"] is None:
                continue
            # "All" can refer to a different sample for every breakdown.
            key = (*choices, point["year"])
            if key not in rows:
                rows[key] = dict(
                    path=path,
                    categories=categories.copy(),
                    year=point["year"],
                    sourceId=source["sourceId"],
                )

            row = rows[key]
            if column in row or source["sourceId"] != row["sourceId"]:
                raise ValueError(f"Ambiguous {statistic} in {path}")
            row[column] = point["value"]
    yield from (rows[key] for key in sorted(rows))


def survey_intervals(topics, series):
    """Keep confidence limits and response counts beside their own estimate."""
    for topic in topics:
        for group in topic["groups"]:
            if group["field"] not in INTERVAL_MEASURES:
                continue
            path = f"sweden.{topic['field']}.{group['field']}"
            for row in survey_statistics(path, group, series):
                row["categories"] = json.dumps(row["categories"], ensure_ascii=False)
                yield row


def health_survey(topics, series):
    """Align the published statistics by question, exact population and year."""
    statistics = {
        "Estimate": "estimate_pct",
        "Lower confidence limit": "lower_pct",
        "Upper confidence limit": "upper_pct",
        "Responses": "responses",
    }
    for topic in topics:
        if topic["field"] not in ("healthEquity", "livingHabits", "socialConditions"):
            continue
        for group in topic["groups"]:
            # Select the response-count survey by its breakdown. Other surveys
            # in these subjects publish margins of error instead of limits.
            if (
                "Indicator" not in group["dimensions"]
                or "Breakdown" not in group["dimensions"]
                or "Statistic" not in group["dimensions"]
            ):
                continue
            assert group["dimensions"] == [
                "Indicator",
                "Breakdown",
                "Group",
                "Population",
                "Sex",
                "Statistic",
            ]
            rows = {}
            for item in group["items"]:
                indicator, breakdown, category, population, sex, statistic = item[
                    "values"
                ]
                source = series[item["id"]]
                column = statistics[statistic]
                assert item["unit"] == ("responses" if column == "responses" else "%")
                for point in source["points"]:
                    if point["value"] is None:
                        continue
                    key = (
                        indicator,
                        breakdown,
                        category,
                        population,
                        sex,
                        point["year"],
                    )
                    if key not in rows:
                        rows[key] = dict(
                            path="sweden." + topic["field"] + "." + group["field"],
                            indicator=indicator,
                            breakdown=breakdown,
                            category=category,
                            population=population,
                            sex=sex,
                            year=point["year"],
                            sourceId=source["sourceId"],
                        )
                    row = rows[key]
                    if column in row or source["sourceId"] != row["sourceId"]:
                        raise ValueError("Ambiguous survey statistic")
                    row[column] = point["value"]
            yield from (rows[k] for k in sorted(rows))


def participation_estimates(topics, series):
    """Align each estimate with its own margin at an identical population and year."""
    statistics = {
        "Share": ("share_pct", "%"),
        "Share margin": ("margin_pp", "percentage points"),
        "People": ("people_thousands", "thousand people"),
        "Count margin": ("margin_thousands", "thousand people"),
    }
    for topic in topics:
        for group in topic["groups"]:
            dimensions = group["dimensions"]
            # Workplace adjustments describe support. Age adjustments in
            # population statistics do not identify a disability survey.
            workplace = (
                topic["field"] == "disabilityAndWork" and "Adjustment" in dimensions
            )
            # Education cohorts use disability as a breakdown for progression rates.
            if "Destination" in dimensions:
                continue
            if "Disability" not in dimensions and not workplace:
                continue
            # Some environmental health questions also break down by disability.
            # Keep their confidence limits separate from margins of error.
            if group["field"] in INTERVAL_MEASURES:
                continue
            assert dimensions[-1] == "Statistic"
            path = "sweden." + topic["field"] + "." + group["field"]
            yield from estimates_by_population(path, group, series, statistics)


def living_conditions_estimates(topics, series):
    """Align the two scales and their margins within a single survey wave."""
    measures = {
        "unmetTreatment",
        "housingSurvey",
        "leisureSurvey",
        "healthSurveyHistory",
        "closeFriends",
        "reportedMainActivity",
        "reportedEmploymentPosition",
        "jobArrangements",
        "politicalEngagement",
        "jobDemands",
        "jobControl",
        "unionMembership",
        "personalSecurity",
        "workplaceViolence",
        "unexpectedBills",
    }
    statistics = {
        "Share": ("share_pct", "%"),
        "Share margin of error": ("margin_pp", "percentage points"),
        "People": ("people_thousands", "thousand people"),
        "Count margin of error": ("margin_thousands", "thousand people"),
    }
    for topic in topics:
        for group in topic["groups"]:
            if group["field"] not in measures:
                continue

            path = f"sweden.{topic['field']}.{group['field']}"
            yield from estimates_by_population(path, group, series, statistics)


def digital_estimates(topics, series):
    """Keep the original person counts alongside the digital survey percentages."""
    statistics = {
        "Share": ("share_pct", "%"),
        "Share margin of error": ("margin_pp", "percentage points"),
        "People": ("people", "persons"),
        "People margin of error": ("margin_people", "persons"),
    }
    for topic in topics:
        if topic["field"] not in ("digitalInclusion", "commerce"):
            continue

        for group in topic["groups"]:
            if group["dimensions"][-3:] != ["Population", "Sex", "Statistic"]:
                continue

            path = f"sweden.{topic['field']}.{group['field']}"
            yield from estimates_by_population(path, group, series, statistics)


def estimates_by_population(path, group, series, statistics):
    dimensions = group["dimensions"]
    rows = {}
    for item in group["items"]:
        *labels, statistic = item["values"]
        column, unit = statistics[statistic]
        if item["unit"] != unit:
            raise ValueError(f"Unexpected {statistic} unit in {path}")

        source = series[item["id"]]
        categories = dict(zip(dimensions[:-1], labels, strict=True))

        for point in source["points"]:
            if point["value"] is None:
                continue

            key = (source["sourceId"], *labels, point["year"])
            if key not in rows:
                rows[key] = dict(
                    path=path,
                    categories=json.dumps(categories, ensure_ascii=False),
                    year=point["year"],
                    sourceId=source["sourceId"],
                )

            if column in rows[key]:
                raise ValueError("Repeated survey estimate")
            rows[key][column] = point["value"]
    yield from (rows[k] for k in sorted(rows))


def wide_columns(topics):
    headlines = {
        h["id"]: t["field"] + "_" + h["field"] for t in topics for h in t["headlines"]
    }
    columns = dict(COLUMNS)
    for key, name in headlines.items():
        if key not in columns.values():
            columns[name] = key

    # Include denominators beside sampled prices, even for wide-table users.
    prices = next(
        g for t in topics for g in t["groups"] if g["field"] == "electricityPrices"
    )
    for item in prices["items"]:
        zone, metric = item["values"]
        if metric in ("Observed hours", "Coverage"):
            area = zone.split("(")[1].rstrip(")")
            suffix = "hours" if metric == "Observed hours" else "coverage_pct"
            columns[f"energy_{area}_{suffix}"] = item["id"]
    return columns


def site_features(series, projections):
    """Keep the original point order and the canonical series for joining counts."""
    for key, row in series.items():
        if "locations" not in row:
            continue
        metadata = projections[key]
        categories = json.loads(metadata["categories"])
        for site in row["locations"]:
            yield dict(
                type="Feature",
                # A place can supply separate design values for thirty durations.
                id=f"{key}:{site['id']}" if "Days" in categories else site["id"],
                geometry=dict(
                    type="Point", coordinates=[site["longitude"], site["latitude"]]
                ),
                properties=dict(
                    name=site["name"],
                    snapshot=row["snapshot"],
                    seriesId=key,
                    path=metadata["path"],
                    **categories,
                ),
            )


def write_examples(z):
    for example in (
        "SchoolProvision",
        "RegionalServices",
        "MedicineSupply",
        "JanuaryPower",
        "SkaneOutlook",
        "HalfYearStudentAid",
        "ReportedInfectionsBySex",
        "HealthWindows",
        "DecemberOwnership",
        "StaffTraining",
        "DataOpenness",
        "LocalFacilities",
        "CommutingRoutes",
        "OccupationDemand",
        "RetailChecks",
        "SummerHeat",
        "VehicleGas",
        "CareDecisions",
        "DecemberPrices",
        "CyclingAndBathing",
        "StudyAidByCounty",
        "PupilWellbeing",
        "ChildGreenSpace",
        "FundSaving",
        "ExternalPosition",
        "StaffingPlans",
        "HeatAndEmissions",
        "TurnoutPlans",
        "SupplierReports",
        "OutdoorFacilities",
        "EnterpriseAdoption",
        "CountyExercise",
        "EverydayLimitations",
        "SchoolLanguageChoice",
        "PropertyAndConstruction",
        "SchoolAndParkingMaps",
        "RepeatAdmissions",
        "HouseholdPressure",
        "MunicipalServiceCosts",
        "TradeInServices",
        "EnterpriseMargins",
        "SeasonalMortality",
        "PersistentHardship",
        "DistrictEnergy",
        "LocalRegisters",
        "SupplierActivity",
        "PackagingRecovery",
        "QuarterlyOutput",
        "SurveyPrecision",
        "JobOpenings",
        "LocalServices",
        "FourthQuarterFinance",
        "IndustryAndConstruction",
        "CountyFrame",
        "MayOpinions",
        "GreenDebt",
        "JanuaryEnergy",
        "PublicServices",
        "JanuaryEconomy",
        "VehicleRegistrations",
        "SnowAndRain",
        "SchoolOutcomes",
        "ChildHealth",
        "SeaConditions",
        "SalinityProfile",
        "InfectionSeason",
        "IncomeAndHours",
        "CareSettings",
        "UniversityParticipation",
        "RiverFlow",
        "StudyAbroad",
        "ReportedTbe",
        "ManagementShares",
        "DairyFarms",
        "StrokeCare",
        "MarineDetections",
        "ElectricalWaste",
        "ParliamentarySeats",
        "DiabetesFollowUp",
        "TransitionFunding",
        "PatentDocuments",
        "ClubParticipation",
        "StudentAbsence",
        "TimberFlows",
        "IndoorHeat",
        "HeritageCollections",
        "CareSpecifications",
        "PopulationOutlook",
        "GenerativeTools",
        "Accreditation",
        "YouthParticipation",
        "SchoolPathways",
        "MobilityAids",
        "InternationalAwards",
        "ResearchActivity",
        "HealthAndAgeing",
        "HouseholdPrices",
        "PublicProcurement",
        "QualificationLevels",
        "GovernmentPay",
        "SettlementPatterns",
        "ArtsCohorts",
        "ChildcareAndCare",
        "RenewablePower",
        "SeasonalHealth",
        "LivingConditionsHistory",
        "DigitalParticipation",
        "PhysicalGoods",
        "NeighbourhoodConditions",
        "MobilityAndAccess",
        "WinterDesign",
        "HousingAndHeat",
        "ForestConditions",
        "ClimateAndAccess",
        "StudentPathways",
        "PowerAndCrops",
        "IncomeThresholds",
        "DictionaryCoverage",
        "SurveyPeriods",
        "OccupationPay",
        "CompareOccupations",
        "ChildEnvironment",
        "AcademicFunding",
        "FamiliesAndWork",
        "AircraftRegister",
        "HealthByIncome",
        "CompareHealthByIncome",
        "RecyclingStations",
        "CropNutrition",
        "AirAndIndustry",
        "ListingSnapshots",
        "SchoolLife",
        "CompareSchoolPressure",
        "TemperatureExtremes",
        "FamilyResources",
        "InnovationBenefits",
        "EnvironmentalHealth",
        "Groundwater",
        "StudentPayments",
        "WorkAndIncome",
        "CompareSurveyWaves",
        "MonitoringSites",
        "HouseholdResources",
        "StudentSupport",
        "EnterpriseTechnology",
        "InfectionReports",
        "LibraryVisits",
        "EmploymentByDisability",
        "CourtActivity",
        "EducationAndCare",
        "AgencyStaff",
        "AirAndWeather",
        "ResearchSpending",
        "PartyPreferences",
        "PropertyAndCare",
        "ServicePartners",
        "ParticipationAndSafety",
        "DiscoverInvestment",
        "CompareInvestment",
        "StudyAndWork",
        "NationalOutcomes",
        "DiscoverVaccination",
        "CompareVaccination",
        "LandAndSea",
        "DiscoverWildlife",
        "CompareFootprints",
        "Boreal",
        "CompareBoreal",
        "ExploreHealth",
        "Participation",
        "FindData",
        "ResearchFunding",
        "Fjord",
        "CompareFjord",
        "Atlas",
        "CompareAtlas",
        "HotelDemand",
    ):
        filename = f"{example}.graphql"
        z.write(ROOT / "examples" / filename, filename)
    z.write(ROOT / "examples" / "Services.graphql", "Services.graphql")
    z.write(ROOT / "examples" / "CompareServices.graphql", "CompareServices.graphql")
    z.write(ROOT / "examples" / "Society.graphql", "Society.graphql")
    z.write(ROOT / "examples" / "IncomeAndDebt.graphql", "IncomeAndDebt.graphql")
    z.write(ROOT / "examples" / "Expansion.graphql", "Expansion.graphql")
    z.write(ROOT / "examples" / "CompareFilings.graphql", "CompareFilings.graphql")


def main():
    with gzip.open(ROOT / "Data" / "national.json.gz") as f:
        data = json.load(f)
    with gzip.open(ROOT / "Data" / "semantics.json.gz") as f:
        topics = json.load(f)["topics"]
    concepts = json.loads((ROOT / "Data" / "domain-model.json").read_text())
    owner = {field: c["name"] for c in concepts for field in c["measures"]}
    projections = {
        item["id"]: dict(
            subject=t["name"],
            concept=owner[g["field"]],
            measure=g["name"],
            path="sweden." + t["field"] + "." + g["field"],
            canonicalUnit=item["unit"],
            categories=json.dumps(
                dict(zip(g["dimensions"], item["values"])), ensure_ascii=False
            ),
        )
        for t in topics
        for g in t["groups"]
        for item in g["items"]
    }
    series = {s["id"]: s for s in data["series"]}

    columns = wide_columns(topics)
    lookup = {
        name: {p["year"]: p["value"] for p in series[key]["points"]}
        for name, key in columns.items()
    }

    with zipfile.ZipFile(sys.argv[1], "w", compression=zipfile.ZIP_DEFLATED) as z:
        features = list(site_features(series, projections))
        z.writestr(
            "sites.geojson",
            json.dumps(
                dict(type="FeatureCollection", features=features), ensure_ascii=False
            ),
        )
        table(
            z,
            "sweden",
            ["year", *columns],
            (
                dict(year=y, **{k: v.get(y) for k, v in lookup.items()})
                for y in range(1950, 2027)
            ),
        )
        table(
            z,
            "digital-participation",
            [
                "path",
                "categories",
                "year",
                "share_pct",
                "margin_pp",
                "people",
                "margin_people",
                "sourceId",
            ],
            digital_estimates(topics, series),
        )
        table(
            z,
            "living-conditions",
            [
                "path",
                "categories",
                "year",
                "share_pct",
                "margin_pp",
                "people_thousands",
                "margin_thousands",
                "sourceId",
            ],
            living_conditions_estimates(topics, series),
        )
        table(
            z,
            "participation",
            [
                "path",
                "categories",
                "year",
                "share_pct",
                "margin_pp",
                "people_thousands",
                "margin_thousands",
                "sourceId",
            ],
            participation_estimates(topics, series),
        )
        table(
            z,
            "occupation-profiles",
            [
                "occupation",
                "snapshotYear",
                "skills",
                "titles",
                "groups",
                "monthlySEK2023",
                "monthlySEK2024",
                "monthlySEK2025",
                "skillsId",
                "titlesId",
                "groupsId",
                "payId",
            ],
            occupation_profiles(topics, series),
        )
        table(
            z,
            "survey-intervals",
            [
                "path",
                "categories",
                "year",
                "estimate_pct",
                "lower_pct",
                "upper_pct",
                "responses",
                "sourceId",
            ],
            survey_intervals(topics, series),
        )
        table(
            z,
            "adult-environment",
            [
                "path",
                "categories",
                "breakdown",
                "group",
                "sex",
                "year",
                "estimate_pct",
                "lower_pct",
                "upper_pct",
                "responses",
                "sourceId",
            ],
            adult_breakdowns(topics, series),
        )
        table(
            z,
            "child-environment",
            [
                "path",
                "category",
                "breakdown",
                "group",
                "sex",
                "year",
                "estimate_pct",
                "lower_pct",
                "upper_pct",
                "sourceId",
            ],
            survey_breakdowns(topics, series, "environmentalHealth"),
        )
        table(
            z,
            "school-health",
            [
                "path",
                "category",
                "breakdown",
                "group",
                "sex",
                "year",
                "estimate_pct",
                "lower_pct",
                "upper_pct",
                "responses",
                "sourceId",
            ],
            school_health(topics, series),
        )
        table(
            z,
            "environmental-health",
            [
                "path",
                "categories",
                "age",
                "sex",
                "year",
                "estimate_pct",
                "lower_pct",
                "upper_pct",
                "responses",
                "sourceId",
            ],
            environmental_survey(topics, series),
        )
        table(
            z,
            "health-survey",
            [
                "path",
                "indicator",
                "breakdown",
                "category",
                "population",
                "sex",
                "year",
                "estimate_pct",
                "lower_pct",
                "upper_pct",
                "responses",
                "sourceId",
            ],
            health_survey(topics, series),
        )
        table(
            z,
            "hotel-demand",
            [
                "year",
                "guest_nights",
                "revenue_sek",
                "cpi_2020_100",
                "revenue_per_guest_night_2019_sek",
            ],
            hotel_demand(lookup),
        )
        table(
            z,
            "columns",
            ["column", "id", "unit", "sourceId"],
            (dict(column=k, **series[v]) for k, v in columns.items()),
        )

        table(
            z,
            "series",
            [
                "id",
                "sourceId",
                "label",
                "unit",
                "subject",
                "concept",
                "measure",
                "path",
                "canonicalUnit",
                "categories",
            ],
            (dict(s, **projections[k]) for k, s in series.items()),
        )
        table(
            z,
            "dimensions",
            ["id", "dimension", "code", "label"],
            (dict(id=k, **a) for k, s in series.items() for a in s["axes"]),
        )
        table(
            z,
            "observations",
            ["id", "year", "value", "flag", "samples", "publication"],
            (dict(id=k, **p) for k, s in series.items() for p in s["points"]),
        )
        table(
            z,
            "sources",
            [
                "id",
                "provider",
                "publisher",
                "topic",
                "title",
                "url",
                "portalUri",
                "method",
                "licence",
                "notes",
                "updated",
                "sha256",
                "parts",
            ],
            data["sources"],
        )
        table(
            z,
            "portal",
            [
                "uri",
                "kind",
                "title",
                "titles",
                "publisher",
                "modified",
                "keywords",
                "themes",
                "formats",
                "rights",
                "licences",
                "services",
                "endpoints",
                "documentation",
                "landingPages",
            ],
            data["records"],
        )
        table(
            z,
            "distributions",
            [
                "parentUri",
                "uri",
                "title",
                "service",
                "services",
                "formats",
                "licences",
                "accessUrls",
                "downloads",
                "endpoints",
            ],
            (
                dict(parentUri=r["uri"], **d)
                for r in data["records"]
                for d in r["distributions"]
            ),
        )

        z.write(ROOT / "tools" / "sources.json", "requests.json")
        z.write(ROOT / "examples" / "Sweden.graphql", "Sweden.graphql")
        table(
            z,
            "reports",
            ["sourceId", "year", "portalUri", "url", "sha256"],
            (
                dict(sourceId=s["id"], **part)
                for s in data["sources"]
                for part in s.get("parts", [])
            ),
        )
        write_examples(z)

        z.writestr(
            "README.md",
            f"""# Pussel • Sweden, retrieved {data["retrieved"]} UTC

Use adult-environment.csv for survey waves by group. Match the breakdown and group before comparing responses.
Use WinterDesign.graphql for the 2022 design temperatures from SMHI for Boverket, CC BY 4.0.
The location snapshot date records retrieval. Each design location appears for 30 durations.
Use survey-intervals.csv to compare working conditions, traffic noise and living habits.
Filter by path and categories before comparing percentages. Blanks represent unavailable statistics.
See StudentPathways.graphql for a comparison across three providers.
Start with sweden.csv. It aligns {len(columns)} selected series by calendar year. Use columns.csv to look up IDs.
Direct investment positions and returns are in billion SEK. Net transactions are in million SEK.
Use occupation-profiles.csv for occupation links and published average monthly pay across all sectors and sexes.
The links describe a single taxonomy snapshot. Empty salaries indicate absent matches or unpublished values.
Join skillsId, titlesId, groupsId or payId to series.csv for sources. See OccupationPay.graphql and CompareOccupations.graphql.
Use child-environment.csv for survey waves, with estimates and confidence limits by exact population.
See ChildEnvironment.graphql. Keep child age separate from caregiver background.
AcademicFunding.graphql indexes each academic year by its ending year. Students can study at home and abroad.
FamiliesAndWork.graphql distinguishes published totals from components. AircraftRegister.graphql covers register records only.
Use CompareHealthByIncome.graphql and health-survey.csv for income fifths. Keep the same population,
sex, statistic and age adjustment. HealthByIncome.graphql includes overlapping four-year diabetes estimates.
Use CropNutrition.graphql for ending crop years and AirAndIndustry.graphql for nitrogen oxide sources.
ListingSnapshots.graphql covers published ridesharing offers and requests and product listings at retrieval.
RecyclingStations.graphql uses a map window. Recycling listings can share coordinates and coverage is partial.
Use school-health.csv for school health waves at ages 11, 13 and 15. Filter by one breakdown
before selecting a group. The category column distinguishes overweight from obesity.
Use SchoolLife.graphql and CompareSchoolPressure.graphql for school surveys by ending year.
Use FamilyResources.graphql for birth cohorts and annual income measures.
InnovationBenefits.graphql pairs a three-year estimate with its margin in percentage points.
TemperatureExtremes.graphql shows the number of daily records behind a complete station year.
Use EnvironmentalHealth.graphql for survey estimates and confidence limits, and CompareSurveyWaves.graphql for age groups.
Use Groundwater.graphql for individual site readings and annual medians across reporting sites.
Use StudentPayments.graphql for loan receipts, charges and vocational courses.
Use WorkAndIncome.graphql for work-related health problems and income measures.
Open sites.geojson in a GIS or use MonitoringSites.graphql to filter by map bounds.
Coordinates are longitude then latitude in WGS 84 degrees. Join seriesId to series.csv.
Mapped counts describe registered sites at retrieval. They do not measure sampling or recycling activity.
Use HouseholdResources.graphql for rent and residual incomes, StudentSupport.graphql for grants and loans,
EnterpriseTechnology.graphql for digital access and InfectionReports.graphql for reported cases and rates.
Use LibraryVisits.graphql to check response coverage alongside reported visits.
Use EmploymentByDisability.graphql to compare employment rates with their margins of error.
Use CourtActivity.graphql to distinguish case counts, hearing hours and time to decision.
Use EducationAndCare.graphql to check spending units and the difference between benefits and survey estimates.
Use AgencyStaff.graphql to distinguish employee headcounts from full-time equivalents.
Use AirAndWeather.graphql to see how a missing month affects station coverage.
Use ResearchSpending.graphql to compare in-house research by sector.
Use PartyPreferences.graphql to check how many reports underlie a poll average. Missing party shares do not count as zero.
Use PropertyAndCare.graphql to distinguish December recipients from first awards during the year.
Use ServicePartners.graphql to compare service exports with imports for the same partner.
Use CompareInvestment.graphql for a bilateral comparison. Country aggregates overlap individual countries.
Primary care survey counts are based on clinics with a published 2025 survey period.
Child seat grades describe the tested selection only. The test procedure changed in 2025.
County administrative cases cover 15 activities with complete national data in 2016–2019.
Counts derived by Pussel from Vårdbetyg and Barnsakert.se (Colombos AB), under
https://creativecommons.org/licenses/by/4.0/ . ADAC conducted the tests. See sources.csv for attribution.
Student loan balances and annual assessments refer to 1 January. Amounts assessed differ from payments.
CompareVaccination.graphql holds vaccine and sex fixed across household income quintiles.
Vaccinations abroad and some local doses are missing from the register. Compare within each programme.
Court percentiles use months. Fast-track medians use weeks and different starting events.
Use digital-participation.csv for internet use, digital skills and shopping. Match the population,
sex, activity and year. Counts and their margins are in people. Share margins are in percentage points.
DigitalParticipation.graphql compares the same age range across survey years.
Use living-conditions.csv for survey waves, including work, safety, housing, health and civic life.
Read the ending year alongside the period list in the source notes. Share margins use percentage
points, while count estimates and their margins use thousands of people. See LivingConditionsHistory.graphql.
Use participation.csv for disability and work. Each row keeps the exact population,
percentage share, margin in percentage points, estimated people and count margin in thousands. A blank
means that no numeric value was published. Do not combine the different disability definitions.
Use environmental-health.csv for adult environmental survey responses by age, sex and survey year.
Use health-survey.csv for aligned survey percentages, published confidence limits and response counts.
Compare within one breakdown, age range and sex. Groups can overlap. Response counts are not population weights.
The income and birthplace breakdowns cover ages 16–84, education 25–84 and employment 16–64.
The job insecurity question covers employed people aged 16–64. Estimates are not age-standardised.
Years without surveys stay missing. CompareBoreal.graphql shows common survey years for two outcomes.
The PRO online survey is indexed by start year (2022). Counts describe answers to individual questions
in the downloadable file. The online participants do not represent the entire older population.
PTS network availability differs from subscriptions. Mobile coverage refers to area, fixed broadband
coverage to households or workplaces. Pussel converts the published fractions to percentages.
International migration by country uses the successor publication for all-age readings in 2025.
The new age bands start in 2025. Independent disclosure adjustments can make totals differ.
CompareFjord.graphql aligns grade points and test scores with household and child indicators.
Day-ahead prices sample available hours at minute zero, including only the first quarter after
the change in market intervals. Compare the hours and coverage fields (SE1 north, SE2 north central,
SE3 central, SE4 south). Agency survey totals cover respondents supplying all three counts.
Formas decisions use decision year. Commitments use the scheduled year. Vinnova calls use publication year.
Recreational fishing estimates and survey margins of error are separate series.
HotelDemand.graphql supplies the published inputs for hotel-demand.csv. Pussel calculates revenue per guest
night in 2019 kronor as lodging revenue / guest nights × CPI(2019) / CPI(year). This is an economy-wide
inflation adjustment. Guest mix and room occupancy also influence this ratio.
Annual accommodation totals use the historical series through 2021. The two sources allocate 2,346 guest
nights differently between hostels and hotels in 2009. All five national categories match in 2021.
Join observations.id to series.id and dimensions.id, then series.sourceId to sources.id. Where observations.publication is present, use it in place of series.sourceId for attribution.
For annual files join reports.csv by sourceId and year to get the exact URL, checksum and portal record.
For a portal match, join sources.portalUri or distributions.parentUri to portal.uri. Sources include publisher, access URL,
licence, method, notes and input SHA-256. See requests.json for the reviewed requests.
Kolada indicators can share a batch response. EI hashes the ordered JSON array of decoded annual CSV files.
EI customer fractions are expressed as percentages. School pass rates use grade E or higher.
Benefit recipients can appear in multiple categories. Net days are full-day equivalents.
Water and nature statistics have different reference periods. Check the coverage of each series.
Use subject, concept and measure in series.csv to browse in plain language. The path column
identifies a group in GraphQL. Categories holds the exact dimension labels for that series.
Forest estimates use overlapping periods of three, five or ten years. Berry production is annual.
Marine mammal counts describe examined records by year found. They cannot establish population trends.
Household footprints use Sweden as the demand boundary. Origin identifies where emissions occur.
Select one level of the spending classification to avoid counting the same emissions twice.
Cases filed and decided are flows.
Election turnout is observed only in election years. Unemployment insurance benefits and survey
unemployment have different definitions. Individuals can appear in more than one benefit group.
Debt enforcement totals include people with unknown residence. The 2025 road injury series is
incomplete and excluded. Disclosure controls can cause small differences between 2025 demographic
totals and their components. Trade values can appear in thousands or millions of SEK.
Year-end court balances are stocks. Battery power (MW) and energy capacity (MWh) differ.

Blank cells have no numeric observation. The source flag and notes may explain why. Do not assume zero.
Use the long table for quality flags and sample counts. The wide table only contains numeric values.
For the survey, confidence limits, response counts and percentages are separate series. Years without a
survey stay blank. Use published totals where groups overlap. Do not sum categories alongside their totals.
Riksbank figures average reported days. SMHI station means average 12 monthly means. Extremes require complete daily calendars.
Component coverage varies. Transport emissions cover all domestic transport, including other modes besides cars.

UTF-8 CSV with a BOM. Import identifiers and dimension codes as text. Array fields contain JSON.
Text starting with a spreadsheet formula character is prefixed with an apostrophe. Flags retain single dashes.
Treat links as untrusted metadata. The portal includes restricted resources. Check terms before reuse.
Portal metadata comes from {data["source"]} with SHA-256 {data["sha256"]}.
Data attribution and methods are in sources.csv. Calculations and selections by Pussel.
Post- och telestyrelsen, Svenska kraftnät, Boverket, Försäkringskassan, Kolada (RKA) and SMHI data are selected and adapted under https://creativecommons.org/licenses/by/4.0/ .
Eurostat data is reused under https://ec.europa.eu/eurostat/about-us/policies/copyright .
""",
        )


if __name__ == "__main__":
    main()
