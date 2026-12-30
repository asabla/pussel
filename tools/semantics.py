"""Compile the reviewed public vocabulary against the pinned annual release, without a network."""

import gzip
import hashlib
import json
from collections import defaultdict
from pathlib import Path

import categories
from packages import digest, read_panel

ROOT = Path(__file__).resolve().parents[1]
TOOLS = ROOT / "tools"
DATA = ROOT / "Data"
MAPPINGS = json.loads((TOOLS / "bindings/classifications.json").read_text())
TERMS = json.loads((TOOLS / "translations.json").read_text())
NAMES = dict(
    line.split("|") for line in (TOOLS / "dimensions.txt").read_text().splitlines()
)
UNITS = {
    "percent": "%",
    "percentage": "%",
    "Percentage": "%",
    "Percentage point": "percentage points",
    "Percentage of gross domestic product (GDP)": "% of GDP",
    "Percentage of population in the labour force": "%",
    "Percentage of total population": "%",
    "Percentage of total utilised agricultural area": "%",
    "Year": "years",
    "SEKm": "SEK million",
    "SEK millions": "SEK million",
    "GWH": "GWh",
    "Number": "count",
    "number": "count",
    "1000s": "thousands",
    "Thousands": "thousands",
    "t": "tonnes",
    "kt": "thousand tonnes",
    "kt CO2-eqv.": "kt CO₂e",
    "kt CO2-ekv.": "kt CO₂e",
    "Rate": "deaths per 100,000 people",
    "1 000 nm3": "thousand normal cubic metres",
    "Kg per hectare": "kg per hectare",
    "Balance of Payments, SEK billions": "SEK billion",
}
THEMES = dict(
    AGRI="Agriculture, fisheries, forestry and food",
    ECON="Economy and finance",
    EDUC="Education, culture and sport",
    ENER="Energy",
    ENVI="Environment",
    GOVE="Government and public sector",
    HEAL="Health",
    INTR="International issues",
    JUST="Justice, legal system and public safety",
    REGI="Regions and cities",
    SOCI="Population and society",
    TECH="Science and technology",
    TRAN="Transport",
)
THEMES.update(
    {
        "http://inspire.ec.europa.eu/theme/" + key: value
        for key, value in {
            "tn": "Transport networks",
            "ef": "Environmental monitoring facilities",
            "hh": "Human health and safety",
            "au": "Administrative units",
            "am": "Management and reporting zones",
            "hb": "Habitats and biotopes",
            "us": "Utilities and public services",
            "ge": "Geology",
            "br": "Biogeographical regions",
            "lu": "Land use",
            "sr": "Sea regions",
            "ps": "Protected sites",
            "pd": "Population distribution",
        }.items()
    }
)
EXTRA = {
    "disability, washington group": "funktionsnedsättning definition 1 wg",
    "others, washington group": "övriga befolkningen definition 1 wg",
    "disability, extended definition": "funktionsnedsättning definition 2 utökad",
    "others, extended definition": "övriga befolkningen definition 2 utökad",
    "with disability": "med funktionsnedsättning",
    "without disability": "utan funktionsnedsättning",
    "share margin": "felmarginal andel margin of error",
    "count margin": "felmarginal antal margin of error",
    "public libraries": "folkbibliotek",
    "integrated public and school libraries": "integrerade skolbibliotek folkbibliotek",
    "university libraries": "universitetsbibliotek högskolebibliotek",
    "active borrowers": "aktiva låntagare",
    "physical visits": "fysiska besök",
    "website home page visits": "webbplats webbesök",
    "children’s print holdings": "barnlitteratur bestånd",
    "staffed service points": "bemannade serviceställen",
    "library staff": "bibliotekspersonal årsverken",
    "reporting organisations": "svarande organisationer response count",
    "reported total": "redovisat totalt summa",
    "judgments": "domar",
    "priority cases": "förtursmål",
    "all district courts": "alla tingsrätter",
    "hearing hours": "förhandlingstimmar",
    "polismyndigheten": "swedish police authority",
    "skatteverket": "swedish tax agency",
    "trafikverket": "swedish transport administration",
    "statistiska centralbyrån": "statistics sweden",
    "försäkringskassan": "swedish social insurance agency",
    "employees": "anställda",
    "full-time equivalents": "årsarbetskrafter helårspersoner",
    "all airports": "samtliga flygplatser",
    "domestic": "inrikes",
    "international": "utrikes",
    "all routes": "alla flyglinjer",
    "arrival": "ankomst ankomster",
    "departure": "avgång avgångar",
    "passengers": "passagerare",
    "seats": "säten flygstolar",
    "moderates": "moderaterna",
    "liberals": "liberalerna folkpartiet",
    "centre party": "centerpartiet",
    "christian democrats": "kristdemokraterna",
    "social democrats": "socialdemokraterna",
    "left party": "vänsterpartiet",
    "green party": "miljöpartiet",
    "sweden democrats": "sverigedemokraterna",
    "feminist initiative": "feministiskt initiativ",
    "mean support": "medelvärde väljarstöd",
    "mean weekly hours": "timmar vecka",
    "all houses": "alla institut",
    "recipients": "mottagare",
    "payments": "utbetalningar belopp",
    "granted": "beviljade bifall",
    "refused": "avslag",
    "activity compensation": "aktivitetsersättning",
    "sickness compensation": "sjukersättning",
    "nurses": "sjuksköterskor",
    "specialist doctors": "specialistläkare läkare",
    "non-specialist doctors": "läkare",
    "assistant nurses and care staff": "undersköterskor",
    "nitrogen": "kväve",
    "phosphorus": "fosfor",
    "wind": "wind power wind energy vindkraft",
    "solar": "solar energy solkraft",
    "nuclear": "kärnkraft",
    "hydro": "hydropower vattenkraft",
    "women": "kvinnor female",
    "men": "män male",
    "estimate": "skattning",
    "rate": "andel",
    "15–24": "youth young ungdom ungdomar",
    "passenger cars": "personbilar",
    "buses": "bussar",
    "current account": "bytesbalans",
    "assets abroad": "utlandstillgångar tillgångar",
    "liabilities to non-residents": "utlandsskulder skulder",
    "outward": "utgående utlandet outward",
    "inward": "ingående utländska inward",
    "returns": "avkastning",
    "net transactions": "nettotransaktioner investeringsflöden",
    "chief executive": "vd verkställande direktör",
    "professors": "professorer",
    "invitations": "inbjudna",
    "clinics": "vårdcentraler",
    "responses": "svar",
    "nature protection permits and supervision": "naturvård naturskydd tillsyn",
    "poor": "underkänd bristfällig",
    "very good": "mycket bra",
    "girls": "flickor",
    "boys": "pojkar",
    "household income": "inkomst hushållsinkomst inkomstkvintil",
    "income quintile 1": "lowest lägsta",
    "income quintile 5": "highest högsta",
    "education": "utbildning utbildningsnivå",
    "parental education": "föräldrarnas utbildningsnivå",
    "birthplace": "födelseland",
    "mmr": "mpr mässling påssjuka röda hund",
    "hpv": "papillomvirus",
    "borrowers": "låntagare",
    "opening debt": "ingående skuld",
    "amount assessed": "debiterat årsbelopp",
    "district courts": "tingsrätt tingsrätter",
    "criminal cases excluding priority cases": "brottmål",
    "civil cases excluding joint petitions for divorce": "tvistemål",
    "home help": "hemtjänst",
    "personal alarm decision": "trygghetslarm",
    "special housing": "särskilt boende",
    "heart attack": "hjärtinfarkt",
    "confirmed suicide": "suicid självmord",
    "drug poisoning": "narkotikaförgiftning läkemedel",
}


SCHOOL_TERMS = {
    "art": "bild",
    "biology": "biologi",
    "physics": "fysik",
    "geography": "geografi",
    "home and consumer studies": "hemkunskap konsumentkunskap",
    "history": "historia",
    "chemistry": "kemi",
    "modern languages": "moderna språk",
    "mother tongue": "modersmål",
    "music": "musik",
    "religion": "religionskunskap",
    "civics": "samhällskunskap",
    "crafts": "slöjd",
    "technology": "teknik",
    "english": "engelska",
    "mathematics": "matematik matte math maths",
    "swedish": "svenska",
    "swedish as a second language": "svenska andraspråk",
    "physical education and health": "idrott hälsa",
    "independent": "fristående friskola",
    "municipal": "kommunal kommunala",
    "women": "flickor girls",
    "men": "pojkar boys",
}


def lines(name):
    for line in (TOOLS / name).read_text().splitlines():
        if line and not line.startswith("#"):
            yield line.split("|")


def label(source, axis, parents):
    k, code, v = axis["dimension"], axis["code"], axis["label"]
    if source.startswith(("FOHM-", "CSN-")):
        if v.endswith("%"):
            return v
        return TERMS[v]
    if k == "Funktion" and code.startswith("11"):
        # ESSPROS function order. The source repeats "social protection benefits".
        fn = [
            "Sickness and health care",
            "Disability",
            "Old age",
            "Survivors",
            "Family and children",
            "Unemployment",
            "Housing",
            "Social exclusion",
        ][int(code[2]) - 1]
        return (
            fn
            + " · "
            + {"K": "Cash benefits", "N": "Benefits in kind"}.get(
                code[-1], "All benefits"
            )
        )
    if (
        k == "SocioEkmalNABS2007"
        and len(code) > 6
        and code.startswith(("NABS12", "NABS13"))
    ):
        v = (
            (
                "General university funds"
                if code.startswith("NABS12")
                else "Other funding"
            )
            + " · "
            + v
        )
    if k == "Bransch" and code.count(".") == 2:
        v = (
            parents[code.rsplit(".", 1)[0]].split(", TOTAL")[0].capitalize()
            + " · "
            + v.lstrip("- ")
        )
    if k == "AmneMiljo" and code in ("PM10", "TSP"):
        return (
            "Particulate matter (PM10)"
            if code == "PM10"
            else "Total suspended particles"
        )
    if k in ("sex", "Kon"):
        return {"total": "All", "females": "Women", "males": "Men"}.get(
            v.lower(), v.capitalize()
        )
    if k == "Alder":
        return v.removeprefix("total ").removesuffix(" years")
    if source == "TAB2891" and k == "ContentsCode":
        return {
            "1000s": "Count",
            "Percent": "Rate",
            "Margin of error ±, 1000s": "Count margin of error",
            "Margin of error ± percent": "Rate margin of error",
        }[v]
    if source == "TAB1010" and k == "Prodslag":
        return {
            "wind": "Wind",
            "solar": "Solar",
            "nuclear": "Nuclear",
            "hydro": "Hydro",
            "sum of supply": "Total supply",
        }.get(v, v)
    if source == "TAB1278":
        return v.capitalize()
    return v


def canonical_unit(source, s):
    unit = UNITS.get(s["unit"], s["unit"])
    if unit == "number of":
        unit = "count"
    if source == "TAB3276" and "1,000" in s["label"]:
        unit = "cars per 1,000 residents"
    if source in ("TAB7052", "TAB1374"):
        unit = "index (2020 = 100)" if source == "TAB7052" else "index (1968 = 100)"
    if source == "TAB2891" and s["id"].endswith("AM04011R"):
        unit = "percentage points"
    return unit


def search_aliases(group, names, values):
    aliases = " ".join(EXTRA.get(v.lower(), "") for v in values).strip()
    if group["field"] in ("networkAccess", "broadbandSpeeds"):
        aliases += " " + " ".join(
            {
                "Sparsely built": "glesbygd glesbyggt rural",
                "Densely built": "tätort tätbyggt urban",
                "Households": "hushåll",
                "Workplaces": "arbetsställen företag",
                "Fibre in building": "fiber fiberanslutning",
                "Cable TV in building": "kabel tv",
                "Cable DOCSIS 3.0 or 3.1": "kabel tv",
            }.get(v, "")
            for v in values
        )

    if names == ["Indicator", "Breakdown", "Group", "Population", "Sex", "Statistic"]:
        if "lonely" in values[0]:
            aliases += " ensamhet loneliness"
        if values[2].startswith("Income quintile"):
            aliases += " inkomst inkomstkvintil"
        aliases += " " + {
            "Economic circumstances": "ekonomi financial",
            "Birthplace": "födelseland country of birth",
            "Education": "utbildning",
            "Employment": "sysselsättning job",
        }.get(values[1], "")

    if group["field"] == "internationalMoves":
        aliases += " " + {
            "Immigration": "invandring invandrare",
            "Emigration": "utvandring utvandrare",
            "Net migration": "nettoinvandring flyttnetto invandringsöverskott",
        }.get(values[-1], "")
    if group["field"] in ("subjectPassRates", "subjectGrades", "nationalTestScores"):
        aliases += " åk årskurs " + " ".join(
            SCHOOL_TERMS.get(v.lower(), "") for v in values
        )
    if group["field"] == "farmNutrients" and "Balance" in values:
        aliases += " kvävebalans" if "Nitrogen" in values else " fosforbalans"
    if group["field"] == "unemployment" and "15–24" in values:
        aliases += " ungdomsarbetslöshet"
    return aliases


def group_dimensions(group, rows):
    axes = defaultdict(set)
    parents = {}
    for s in rows:
        for a in s["axes"]:
            axes[a["dimension"]].add(a["code"])
            if a["dimension"] == "Bransch":
                parents[a["code"]] = a["label"]

    keys = [k for k, codes in axes.items() if len(codes) > 1]
    projection = MAPPINGS.get(group["field"])
    names = (
        projection["dimensions"]
        if projection
        else [
            NAMES[k]
            if k in NAMES
            else "Response"
            if rows[0]["sourceId"].startswith("FOHM-")
            else NAMES[k]
            for k in keys
        ]
    )
    if not projection and len(group["inputs"]) > 1:
        names = [
            "Station"
            if group["field"] in ("airTemperature", "precipitation")
            else "Currency"
        ]
    if len(names) != len(set(names)):
        raise ValueError(names)
    return keys, parents, projection, names


def encode_group(group, rows, sources, shortcuts):
    keys, parents, projection, names = group_dimensions(group, rows)
    group["dimensions"] = names
    group["items"] = []
    seen = set()
    for s in rows:
        source = s["sourceId"]
        values = (
            categories.project(source, s["axes"], projection)
            if projection
            else [
                label(source, a, parents) for a in s["axes"] if a["dimension"] in keys
            ]
        )
        if not projection and len(group["inputs"]) > 1:
            values = [sources[source]["title"].split(" · ")[0]]

        key = tuple(v.casefold() for v in values)
        if key in seen or len(values) != len(names):
            raise ValueError((s["id"], key, "Ambiguous series"))
        seen.add(key)

        unit = canonical_unit(source, s)
        aliases = search_aliases(group, names, values)
        group["items"].append(
            dict(id=s["id"], values=values, unit=unit, aliases=aliases)
        )
        if s["id"] in shortcuts:
            shortcuts[s["id"]]["unit"] = unit


def review_evidence(rules, release, primary, headlines):
    """Allow a new publication of an existing definition without adding public vocabulary."""
    rows = {s["id"]: s for s in release["series"]}
    sources = {s["id"]: s for s in release["sources"]}
    claimed = set()
    for rule in rules:
        original = rows[headlines[rule["target"]]]
        if not rule["basis"].strip() or not rule["origin"] or not rule["alternatives"]:
            raise ValueError("Missing equivalence review")
        if original["id"] in claimed:
            raise ValueError("Duplicate target")
        claimed.add(original["id"])
        for binding in rule["alternatives"]:
            other = rows[binding["series"]]
            if (
                binding["policy"] != "public-observed"
                or not binding["origin"]
                or other["id"] in claimed
            ):
                raise ValueError("Unapproved or duplicate evidence")
            if UNITS.get(other["unit"], other["unit"]) != rule["unit"]:
                raise ValueError("Incompatible evidence unit")
            if (
                binding["origin"] == rule["origin"]
                and sources[original["sourceId"]]["publisher"]
                != sources[other["sourceId"]]["publisher"]
            ):
                raise ValueError("Review mirror publisher")
            claimed.add(other["id"])
    if any(
        s["id"] not in claimed for s in rows.values() if s["sourceId"] not in primary
    ):
        raise ValueError("Unmapped annual evidence")
    return rules


# The importer has no authority to publish GraphQL fields or enum members.
def mapping(name):
    return json.loads((TOOLS / "bindings" / name).read_text())


def read_topics(inputs, headlines):
    topics = {}
    selected = {}
    for row in lines("concepts.txt"):
        if row[0].startswith("@"):
            field, title, description = row
            field = field[1:]
            t = topics[field] = dict(
                field=field,
                name=title,
                description=description,
                type="Swedish" + field[0].upper() + field[1:],
                groups=[],
                headlines=[],
            )
        else:
            field, title, description, aliases = row
            keys = inputs.pop(field).split()
            if keys[0].startswith("FOHM-") and field not in MAPPINGS:
                description += " National survey by age and sex. Estimates and confidence limits are percentages. Response counts are separate."
            t["groups"].append(
                dict(
                    field=field,
                    name=title,
                    description=description,
                    aliases=aliases,
                    inputs=keys,
                )
            )

    for path, title, description, aliases in lines("headlines.txt"):
        id_ = headlines.pop(path)
        topic, field = path.split(".")
        # A measure and its shortcuts share the same GraphQL object type.
        if any(group["field"] == field for group in topics[topic]["groups"]):
            raise ValueError(f"Shortcut conflicts with a measure at {path}")
        h = dict(
            field=field, id=id_, name=title, description=description, aliases=aliases
        )
        topics[topic]["headlines"].append(h)
        if id_ in selected:
            raise ValueError("Duplicate shortcut")
        selected[id_] = h
    return topics, selected


def comparison_bindings(groups, release):
    bindings = mapping("legacy-choices.json")
    # Each station has its own input. Use station names directly for new comparisons.
    bindings["filters"]["precipitation"] = {
        "station": dict(dimension="Station", options={})
    }
    # New named comparisons reference canonical paths, independent of input identifiers.
    ids = mapping("headlines.json")
    for key, path in json.loads((TOOLS / "named.json").read_text()).items():
        if key in bindings["named"] or ids[path] in bindings["named"].values():
            raise ValueError("Duplicate named selection " + key)
        bindings["named"][key] = ids[path]

    for name, projection in MAPPINGS.items():
        if name in bindings["filters"] or set(projection["sources"]) != set(
            next(g["inputs"] for g in groups if g["field"] == name)
        ):
            raise ValueError("Invalid classification mapping for " + name)
        axes = {}
        for dim in projection["dimensions"]:
            prop = dim.split()[0].lower() + "".join(
                w.capitalize() for w in dim.split()[1:]
            )
            axes[prop] = dict(dimension=dim, options={})
        bindings["filters"][name] = axes

    if not set(bindings["named"].values()) <= {s["id"] for s in release["series"]}:
        raise ValueError("Missing legacy named series")
    return bindings


def discovery_metadata(panel):
    # The vocabulary depends on series labels, units and axes. Keeping years
    # of observations here would make compilation grow with the full panel.
    rows = read_panel(panel)
    sources = next(rows)["sources"]
    series = []
    for row in rows:
        del row["points"]
        series.append(row)
    return dict(sources=sources, series=series)


def main():
    panel = DATA / "national.json.gz"
    revision = digest(panel)
    release = discovery_metadata(panel)
    sources = {s["id"]: s for s in release["sources"]}
    by = defaultdict(list)
    for s in release["series"]:
        by[s["sourceId"]].append(s)

    inputs = mapping("concepts.json")
    headlines = mapping("headlines.json")
    topics, selected = read_topics(inputs, headlines)
    groups = [g for t in topics.values() for g in t["groups"]]
    primary = [k for g in groups for k in g["inputs"]]
    if len(primary) != len(set(primary)) or not set(primary) <= sources.keys():
        raise ValueError("Ambiguous primary input")

    evidence = review_evidence(
        mapping("evidence.json"), release, set(primary), mapping("headlines.json")
    )
    bindings = comparison_bindings(groups, release)
    del release
    # Each primary input belongs to one group. Release its axes as soon as
    # that group has its public classifications.
    for g in groups:
        encode_group(
            g, [s for k in g["inputs"] for s in by.pop(k, [])], sources, selected
        )
    topics = list(topics.values())
    if inputs or headlines:
        raise ValueError("Unbound source or field")

    bundle = dict(
        revision=revision,
        topics=topics,
        themes=THEMES,
        bindings=bindings,
        evidence=evidence,
    )
    encoded = gzip.compress(
        json.dumps(bundle, ensure_ascii=False, separators=(",", ":")).encode(), mtime=0
    )
    (DATA / "semantics.json.gz").write_bytes(encoded)
    print(
        len(groups),
        "groups,",
        len(selected),
        "shortcuts,",
        sum(len(g["items"]) for g in groups),
        "series",
    )
    print("Mapping", hashlib.sha256(encoded).hexdigest())


if __name__ == "__main__":
    main()
