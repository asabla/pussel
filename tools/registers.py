"""Observations of public listings on the retrieval date."""

import csv
import json
import re
from collections import Counter, defaultdict
from datetime import date, datetime
from io import BytesIO, StringIO
from math import isfinite
from statistics import median
from urllib.parse import quote
from zipfile import ZipFile

import annual_medicines
import annual_registers
import catalogue_counts
import climate_factors
import food
import heritage
import public_inventories
import sweref
import work_registers

RIDE_COLUMNS = [
    "Län",
    "Kommun",
    "Erbjudna resor",
    "Efterfrågade resor",
    "Erbjudna platser",
    "Efterfrågade platser",
    "Km totalt",
    "Km / resa",
]


def reading(key, choices, captured, unit, value):
    return dict(
        id=":".join([key, *(quote(label, safe="") for label in choices.values())]),
        axes=[dict(dimension=k, code=v, label=v) for k, v in choices.items()],
        label=" · ".join(choices.values()),
        unit=unit,
        points=[dict(year=captured.year, value=value)],
    )


def county_totals(raw):
    rows = csv.reader(raw.decode("utf-8-sig").splitlines())
    if next(rows) != ["Statistik"] or next(rows) != RIDE_COLUMNS:
        raise ValueError("Unexpected ridesharing columns")

    # The publisher interleaves county totals and their constituent rows.
    totals = {}
    for county, municipality, *values in rows:
        if municipality:
            continue
        if not county or county in totals or len(values) != 6:
            raise ValueError("Invalid county total")
        if not all(value.isdecimal() for value in values):
            raise ValueError("Invalid ridesharing count")
        totals[county] = list(map(int, values))
    if len(totals) != 21:
        raise ValueError("Incomplete county coverage")
    return totals


def rides(key, raw, captured):
    measures = [
        ("Offered trips", "trips"),
        ("Requested trips", "trips"),
        ("Offered seats", "seats"),
        ("Requested seats", "seats"),
        ("Distance", "km"),
        ("Distance per trip", "km/trip"),
    ]
    for county, values in sorted(county_totals(raw).items()):
        for (statistic, unit), value in zip(measures, values, strict=True):
            choices = dict(County=county, Statistic=statistic)
            yield reading(key, choices, captured, unit, value)


def pouch_contents(raw, captured):
    products = csv.DictReader(raw.decode("utf-8-sig").splitlines())
    seen = set()
    groups = defaultdict(list)
    for product in products:
        url = product["url"]
        if not url or url in seen or date.fromisoformat(product["date"]) > captured:
            raise ValueError("Invalid or repeated product listing")
        seen.add(url)
        content = float(product["mg_per_pouch"])
        if not isfinite(content) or content < 0:
            raise ValueError("Invalid nicotine content")
        size = product["format"].strip() or "Unspecified"
        if size == "All":
            raise ValueError("Reserved format label")
        groups[size].append(content)
        groups["All"].append(content)
    return groups


def pouches(key, raw, captured):
    for size, amounts in sorted(pouch_contents(raw, captured).items()):
        # Each listing contributes once, including explicit zeroes.
        count = dict(Format=size, Statistic="Listings")
        content = dict(Format=size, Statistic="Median content")
        yield reading(key, count, captured, "listings", len(amounts))
        yield reading(key, content, captured, "mg/pouch", median(amounts))


def recycling(key, raw, captured):
    sites = {}
    for row in json.loads(raw):
        # Station numbers can be reused by different local registers.
        area = row["municipalityCode"]
        if len(area) != 4 or not area.isdecimal() or not row["id"].strip():
            raise ValueError("Invalid recycling station identity")
        identity = area + ":" + row["id"]
        lon, lat = row["longitude"], row["latitude"]
        if identity in sites or not (10 < lon < 25 and 55 < lat < 70):
            raise ValueError("Duplicate or invalid recycling station")
        sites[identity] = dict(
            id=identity, name=row["name"] or None, longitude=lon, latitude=lat
        )
    if not sites:
        raise ValueError("Empty recycling register")
    series = reading(
        key, dict(Network="Recycling stations"), captured, "sites", len(sites)
    )
    series.update(
        locations=[sites[s] for s in sorted(sites)], snapshot=captured.isoformat()
    )
    yield series


def occupation_links(key, raw, captured):
    relation, target, unit = {
        "JobTech-skills": ("related", "skill", "skills"),
        "JobTech-titles": ("narrower", "occupation-name", "titles"),
        "JobTech-international": ("related", "isco-level-4", "groups"),
        "JobTech-fields": ("narrower", "ssyk-level-4", "occupations"),
    }[key]
    by_field = key == "JobTech-fields"
    expected = "occupation-field" if by_field else "ssyk-level-4"
    seen = set()
    for concept in json.loads(raw)["data"]["concepts"]:
        if concept["type"] != expected or concept["id"] in seen:
            raise ValueError("Invalid or repeated occupation category")
        seen.add(concept["id"])

        # Links are unique within a category. Different jobs can share skills.
        links = concept[relation]
        ids = {link["id"] for link in links if link["type"] == target}
        if not ids or len(ids) != len(links):
            raise ValueError("Missing, repeated or unexpected occupation link")
        axis = "Field" if by_field else "Occupation"
        yield reading(key, {axis: concept["preferred_label"]}, captured, unit, len(ids))


def weight_band(kg):
    if not isfinite(kg) or kg < 0:
        raise ValueError("Invalid maximum takeoff weight")
    if kg == 0:
        return "Reported zero"
    if kg < 1000:
        return "Under 1 tonne"
    if kg < 5700:
        return "1 to under 5.7 tonnes"
    return "5.7 tonnes or more"


def aircraft(key, raw, captured):
    # Count register records only. Ownership details stay outside the release.
    counts = Counter()
    seen = set()
    for entry in json.loads(raw):
        code = entry["code"]
        registered = date.fromisoformat(entry["Registreringsdatum"])
        if not code or code in seen or registered > captured:
            raise ValueError("Invalid or repeated aircraft registration")
        seen.add(code)

        status = "No removal recorded"
        if "Avregistrerad" in entry:
            removed = date.fromisoformat(entry["Avregistrerad"])
            if not registered <= removed <= captured:
                raise ValueError("Inconsistent aircraft removal date")
            status = "Removed"

        kg = float(entry["Max startvikt (kg)"].replace(",", "."))
        counts[status, weight_band(kg)] += 1
        counts[status, "All"] += 1

    for (status, weight), total in sorted(counts.items()):
        categories = dict(Registration=status, Weight=weight)
        yield reading(key, categories, captured, "records", total)


def article_category(row):
    # A family article can carry a personal gender code. Classify it by type first.
    if row["Type of article"] == "Family article":
        return "Families"
    if row["Type of article"] != "Person article":
        raise ValueError("Unknown dictionary article type")

    categories = {"f": "Women", "m": "Men", "-": "Gender unspecified"}
    return categories[row["Gender"].lower()]


def biographies(key, raw):
    articles = csv.DictReader(StringIO(raw.decode("latin-1")), delimiter=";")
    counts = Counter()
    seen = set()
    for row in articles:
        identity = row["Article id"]
        if not identity.isdecimal() or identity in seen or None in row:
            raise ValueError("Invalid or repeated dictionary article")
        seen.add(identity)

        volume = row["SBL volume number"]
        if volume and not volume.isdecimal():
            raise ValueError("Invalid dictionary volume")

        category = article_category(row)
        for group in (volume or "Unassigned", "All"):
            counts[group, category] += 1
            if category != "Families":
                counts[group, "All persons"] += 1

    # The file describes a fixed edition, regardless of when it was downloaded.
    for (volume, category), total in sorted(counts.items()):
        choices = dict(Volume=volume, Subject=category)
        yield reading(key, choices, date(2023, 1, 1), "articles", total)


def design_places(raw):
    rows = csv.reader(StringIO(raw.decode("utf-8-sig")), delimiter=";")
    credit = next(rows)[0]
    periods = [f"{days}-dygn" for days in range(1, 31)]
    if not credit.endswith("SMHI på uppdrag av Boverket 2022"):
        raise ValueError("Review the winter design edition")
    if next(rows) != ["Ort", "Ortnr", "Latitud", "Longitud", *periods]:
        raise ValueError("Unexpected winter design periods")

    ids = set()
    names = set()
    for name, code, latitude, longitude, *values in rows:
        if not code.isdecimal() or code in ids or not name.strip() or name in names:
            raise ValueError("Missing or repeated design place")
        ids.add(code)
        names.add(name)
        lat, lon = float(latitude), float(longitude)
        if not (55 <= lat <= 70 and 10 <= lon <= 25):
            raise ValueError("Unexpected Swedish place coordinates")
        site = dict(id=code, name=name, latitude=lat, longitude=lon)
        yield site, dict(zip(periods, values, strict=True))


def design_temperatures(key, raw, captured):
    # The coordinates describe the retrieved register. The values belong to
    # the 2022 design edition, independent of the observation window.
    for site, periods in design_places(raw):
        for days, value in enumerate(periods.values(), start=1):
            temperature = float(value)
            if not isfinite(temperature):
                raise ValueError("Invalid design temperature")
            choices = dict(Place=site["name"], Days=str(days))
            series = reading(key, choices, date(2022, 1, 1), "°C", temperature)
            yield dict(series, locations=[site], snapshot=captured.isoformat())


SCHOOL_REGISTER = "https://api.skolverket.se/skolenhetsregistret"
SCHOOL_FORMS = {
    "All": "All forms",
    "FKLASS": "Preschool class",
    "FTH": "School-age childcare",
    "OPPFTH": "Open leisure activities",
    "GR": "Compulsory school",
    "GRAN": "Adapted compulsory school",
    "SP": "Special school",
    "SAM": "Sami school",
    "GY": "Upper secondary school",
    "GYAN": "Adapted upper secondary school",
    "VUX": "Municipal adult education",
}
SCHOOL_STATUSES = {
    "AKTIV": "Active",
    "VILANDE": "Dormant",
    "UPPHORT": "Closed",
    "PLANERAD": "Planned",
}


def school_register(url, fetch):
    if url != SCHOOL_REGISTER + "/swagger-ui/index.html":
        raise ValueError("Unrecognised school register distribution")

    endpoint = SCHOOL_REGISTER + "/v2/school-units"
    extracts = {}
    for form in SCHOOL_FORMS:
        query = "" if form == "All" else "?school_type=" + form
        extracts[form] = json.loads(fetch(endpoint + query))
    return json.dumps(extracts, ensure_ascii=False, separators=(",", ":")).encode()


def school_statuses(extract, captured):
    published = datetime.fromisoformat(extract["meta"]["extractDate"])
    if published.date() != captured:
        raise ValueError("School register date differs from capture date")

    data = extract["data"]
    if data["type"] != "schoolunit" or not data["attributes"]:
        raise ValueError("Expected a nonempty school unit extract")

    statuses = {}
    for row in data["attributes"]:
        code, status = row["schoolUnitCode"], row["status"]
        if not re.fullmatch("[0-9]{8}", code) or code in statuses:
            raise ValueError("Invalid or duplicate school unit code")
        if status not in SCHOOL_STATUSES:
            raise ValueError("Unknown school unit status")
        statuses[code] = status
    return statuses


def school_units(key, raw, captured):
    extracts = json.loads(raw)
    if extracts.keys() != SCHOOL_FORMS.keys():
        raise ValueError("Unexpected school register coverage")

    # A school unit may offer several forms. Only the unfiltered register
    # supplies a count of distinct units across all forms.
    national = school_statuses(extracts["All"], captured)
    for code, form in SCHOOL_FORMS.items():
        units = national if code == "All" else school_statuses(extracts[code], captured)
        if not units.items() <= national.items():
            raise ValueError("School form disagrees with national register")

        counts = Counter(units.values())
        for status, label in SCHOOL_STATUSES.items():
            choices = dict(Form=form, Status=label)
            yield reading(key, choices, captured, "school units", counts[status])


def accreditation_area_is_unique(record, catalogue):
    # The register filters by title and cannot distinguish homonymous portal entries.
    return not any(
        candidate["uri"] != record["uri"]
        and candidate["kind"] == "DATASET"
        and candidate["publisher"] == record["publisher"]
        and candidate["title"] == record["title"]
        for candidate in catalogue
    )


def accreditation_link(url, linked, area):
    root = "https://api2.swedac.se"
    query = "/v2/accreditations?country=Sverige&area="
    return root in linked and url == root + query + quote(area, safe="") + "&limit=500"


def verify_accreditation_scope(result, area):
    total = result["totalCount"]
    if not result["hits"] or len(result["hits"]) != total:
        raise ValueError("Incomplete accreditation result")

    # Facets may also list other countries and overlapping fields of work.
    for facet, label in (("countries", "Sverige"), ("areas", area)):
        counts = [
            entry["docCount"]
            for entry in result["aggregations"][facet]
            if entry["key"] == label
        ]
        if counts != [total]:
            raise ValueError("Unexpected accreditation scope")


def accreditations(key, raw, area, captured):
    result = json.loads(raw)
    verify_accreditation_scope(result, area)
    numbers = set()
    organisations = set()
    undisclosed = 0
    for hit in result["hits"]:
        number = hit["accNo"]
        if not number.isdecimal() or number in numbers:
            raise ValueError("Invalid or repeated accreditation number")
        numbers.add(number)

        # A missing identifier cannot establish a distinct organisation.
        identity = hit["orgNumber"]
        if identity == "":
            undisclosed += 1
        elif re.fullmatch(r"[0-9]{6}-[0-9]{4}", identity):
            organisations.add(identity)
        else:
            raise ValueError("Invalid organisation number")

    for statistic, unit, value in (
        ("Accreditations", "accreditations", len(numbers)),
        ("Identified organisations", "organisations", len(organisations)),
        ("Undisclosed organisation number", "accreditations", undisclosed),
    ):
        yield reading(key, dict(Statistic=statistic), captured, unit, value)


def listing_link(provider, url, linked):
    # The portal lists the download page or the paged endpoint.
    distributions = {
        "Avropa": (
            "https://www.avropa.se/psidata/",
            "https://www.avropa.se/giltigaramavtal/csv",
        ),
        "MYH": (
            "https://qdb-external-api.myh.se/api/v1/Kvalifikationer",
            "https://qdb-external-api.myh.se/api/v1/Kvalifikationer?limit=10000",
        ),
    }
    landing, download = distributions[provider]
    return landing in linked and url == download


def public_listings(key, raw, captured):
    if key == "Avropa-agreements":
        rows = annual_registers.agreements(raw, captured)
    else:
        rows = annual_registers.qualifications(raw)
    for choices, unit, count in rows:
        yield reading(key, choices, captured, unit, count)


def transit_services(key, raw, captured):
    """A service identifier describes one mapped direction, not a departure."""
    layer = json.loads(raw)
    if layer["type"] != "FeatureCollection" or layer["boundary"] != "Malmö stad":
        raise ValueError("Unexpected transit layer")
    seen = set()
    counts = Counter()
    dates = set()
    for feature in layer["features"]:
        service = feature["properties"]
        identity = service["service_id"]
        if not identity or identity in seen or service["direction"] not in (0, 1):
            raise ValueError("Invalid or duplicate directional service")
        seen.add(identity)
        dates.add(date.fromisoformat(service["date_processed"]))
        counts[service["service_type"]] += 1
    if len(dates) != 1:
        raise ValueError("Expected one transit map date")
    processed = dates.pop()
    if processed > captured or processed.year != captured.year:
        raise ValueError("Transit map outside the snapshot year")
    for mode, count in sorted(counts.items()):
        row = reading(
            key,
            dict(Area="Malmö", Service=mode),
            captured,
            "directional services",
            count,
        )
        yield dict(row, snapshot=processed.isoformat())


def job_categories(key, raw, captured, layout):
    if layout and "category" in layout:
        return (
            dict(
                reading(key, dict(Group=group), captured, "categories", count),
                snapshot=captured.isoformat(),
            )
            for group, count in work_registers.classification_counts(raw, layout)
        )
    return occupation_links(key, raw, captured)


def snapshot(key, raw, source, captured, layout=None):
    if captured.year != 2026:
        raise ValueError("Review register coverage before extending the calendar")
    if source["provider"] == "FoodAgency":
        source["licence"] = "CC BY 4.0"
        return (
            reading(key, dict(Food=name, Nutrient=nutrient), captured, unit, value)
            for name, nutrient, unit, value in food.observations(raw, layout)
        )
    if key == "Boverket-climate":
        source["licence"] = "CC BY 4.0"
        return (
            dict(
                reading(key, axes, captured, unit, value), snapshot=captured.isoformat()
            )
            for axes, unit, value in climate_factors.factors(raw, layout["version"])
        )
    if key == "Boverket-winter":
        source["licence"] = "CC BY 4.0"
        return design_temperatures(key, raw, captured)
    source["licence"] = (
        "CC BY 4.0"
        if source["provider"] in ("Snusjakten", "MYH", "Ulricehamn")
        else "CC0 1.0"
    )
    return public_register(key, raw, source, captured, layout)


def public_register(key, raw, source, captured, layout):
    if layout and "inventory" in layout:
        counts = public_inventories.totals(raw, layout)
        return (
            dict(
                reading(key, {layout["axis"]: label}, captured, layout["unit"], count),
                snapshot=captured.isoformat(),
            )
            for label, count in sorted(counts.items())
        )
    if source["provider"] == "HeritageBoard":
        return (
            dict(
                reading(key, axes, captured, unit, value), snapshot=captured.isoformat()
            )
            for axes, unit, value in heritage.inventory(raw, layout["layer"])
        )
    if key == "WestRegion-art":
        return (
            dict(
                reading(key, dict(Form=form), captured, "works", count),
                snapshot=captured.isoformat(),
            )
            for form, count in sorted(heritage.collection(raw).items())
        )
    if source["provider"] == "Arbetsformedlingen":
        published, unit, observations = work_registers.publication(
            raw, captured, layout["report"]
        )
        return (
            dict(
                reading(key, axes, published, unit, count),
                snapshot=published.isoformat(),
            )
            for axes, count in observations
        )
    if source["provider"] == "Helsingborg":
        source["licence"] = "CC BY 4.0"
        return service_listings(key, raw, captured, layout)
    if layout and "feature" in layout:
        return mapped_locations(key, raw, captured, layout)
    if source["provider"] == "KSamsok":
        total = catalogue_counts.collection_size(raw, source["title"])
        return [
            reading(key, dict(Collection=source["title"]), captured, "records", total)
        ]
    if source["provider"] == "EHealth":
        total, areas = catalogue_counts.care_specifications(raw)
        return [
            reading(key, dict(Area=area), captured, "specifications", count)
            for area, count in [("All", total), *sorted(areas.items())]
        ]
    if source["provider"] == "Swedac":
        return accreditations(key, raw, source["title"], captured)
    if key == "Riksarkivet-biographies":
        return biographies(key, raw)
    if key == "MPA-letters":
        source["licence"] = "CC BY 4.0"
        return (
            dict(
                reading(key, dict(Statistic=metric), captured, unit, count),
                snapshot=captured.isoformat(),
            )
            for metric, unit, count in annual_medicines.safety_letters(raw, captured)
        )
    if source["provider"] == "JobTech":
        return job_categories(key, raw, captured, layout)
    if key == "CivicTech-aircraft":
        return aircraft(key, raw, captured)
    readers = {
        "MYH": public_listings,
        "Avropa": public_listings,
        "Skolverket": school_units,
        "Malmo": transit_services,
        "Skjutsgruppen": rides,
        "Snusjakten": pouches,
        "CivicTech": recycling,
    }
    return readers[source["provider"]](key, raw, captured)


def map_collection(raw, layout):
    # A second layer could describe lines or polygons for the same sites.
    # Require the reviewed single layer and read it without extracting files.
    if member := layout.get("archiveMember"):
        limit = 12 * 1024 * 1024
        with ZipFile(BytesIO(raw)) as archive:
            if archive.namelist() != [member]:
                raise ValueError("Unexpected map layers")
            with archive.open(member) as layer:
                raw = layer.read(limit + 1)
            if len(raw) > limit:
                raise ValueError("Map layer exceeds the import limit")
    collection = json.loads(raw)
    if collection["type"] != "FeatureCollection":
        raise ValueError("Expected a feature collection")
    return collection["features"]


def map_point(geometry, layout):
    coordinates = geometry["coordinates"]
    # A jetty can be wrapped in a single-point collection. Multiple
    # coordinates cannot be assigned to one listing unambiguously.
    if layout.get("singlePointCollection"):
        if geometry["type"] != "MultiPoint" or len(coordinates) != 1:
            raise ValueError("Expected one point per listing")
        coordinates = coordinates[0]
    elif geometry["type"] != "Point":
        raise ValueError("Expected a point listing")
    if layout.get("zeroElevation"):
        longitude, latitude, elevation = coordinates
        if elevation != 0:
            raise ValueError("Unexpected map elevation")
        return longitude, latitude
    longitude, latitude = coordinates
    return longitude, latitude


def map_rows(raw, layout):
    if layout["format"] == "geojson":
        for feature in map_collection(raw, layout):
            if feature["type"] != "Feature":
                raise ValueError("Expected a GeoJSON feature")
            longitude, latitude = map_point(feature["geometry"], layout)
            yield dict(feature["properties"], latitude=latitude, longitude=longitude)
    elif layout["format"] == "json":
        yield from json.loads(raw)
    else:
        text = raw.decode(layout.get("encoding", "utf-8-sig"))
        for row in csv.DictReader(StringIO(text), delimiter=layout["delimiter"]):
            # Some exports include a separator row directly below the headings.
            if any(row.values()):
                yield row


def listing_id(row, layout, lat, lon, position, captured):
    if "id" in layout:
        return str(row[layout["id"]]).strip()
    if layout.get("snapshotOrdinal"):
        # Rounded coordinates can coincide. Row order is local to this snapshot.
        return f"{captured.isoformat()}:{position}"
    return f"{lat},{lon}"


def mapped_locations(key, raw, captured, layout):
    """Keep distinct listings at the same address. Some maps publish no local ID."""
    rows = map_rows(raw, layout)
    sites = {}
    for position, row in enumerate(rows, start=1):
        if "point" in layout:
            north, east = row[layout["point"]].split(",")
        else:
            north, east = row[layout["latitude"]], row[layout["longitude"]]
        if north == east == "" and layout.get("allowMissingPair"):
            continue
        if layout.get("decimalComma"):
            north = north.replace(",", ".")
            east = east.replace(",", ".")
        lat, lon = float(north), float(east)
        if layout.get("grid") == "EPSG:3006":
            lat, lon = sweref.geographic(lat, lon)
        name = (row[layout["name"]] or "").strip() if layout.get("name") else ""
        identifier = listing_id(row, layout, lat, lon, position, captured)
        if (
            not identifier
            or identifier in sites
            or not (10 < lon < 25 and 55 < lat < 70)
        ):
            raise ValueError("Duplicate or invalid map listing")
        sites[identifier] = dict(
            id=key + ":" + identifier, name=name or None, latitude=lat, longitude=lon
        )
    if not sites:
        raise ValueError("No mapped listings")
    choices = dict(Area=layout["area"], Feature=layout["feature"])
    series = reading(key, choices, captured, "listings", len(sites))
    yield dict(
        series,
        locations=[sites[k] for k in sorted(sites)],
        snapshot=captured.isoformat(),
    )


def service_listings(key, raw, captured, layout):
    """Count identified facilities once. A parking record can contain multiple bays."""
    ids = set()
    counts = Counter()
    for row in csv.DictReader(StringIO(raw.decode("utf-8-sig")), delimiter=";"):
        identity = row["OBJECTID"]
        if (
            not identity
            or identity in ids
            or row[layout["column"]] != layout["category"]
        ):
            raise ValueError("Invalid service listing")
        ids.add(identity)
        if layout["column"] == "skoltyp":
            group = {
                "Helsingborgs stads skolor": "Municipal",
                "Fristående": "Independent",
            }[row["huvudman"]]
        else:
            group = {"oppen": "Open", "": "Unspecified"}[row["Status"]]
        counts[group] += 1
    if not counts:
        raise ValueError("Empty service register")
    for group, count in [("All", len(ids)), *sorted(counts.items())]:
        yield reading(
            key,
            dict(Area="Helsingborg", Service=layout["service"], Group=group),
            captured,
            "listings",
            count,
        )
