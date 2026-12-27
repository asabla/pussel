"""Private adapters for reviewed category dimensions. Never infer fields from a table."""

import json
import re
from pathlib import Path

TRANSLATIONS = json.loads(Path(__file__).with_name("translations.json").read_text())

CATEGORY_LABELS = json.loads(
    (Path(__file__).parent / "bindings" / "labels.json").read_text()
)

LABELS = {
    "Hela landet": "Sweden",
    "Exkl. formellt skyddade områden": "Outside formally protected areas",
    "Utanför formellt skyddade områden": "Outside formally protected areas",
    "Inkl. formellt skyddade områden (2005-)": "Including formally protected areas from 2005",
    "All mark (1926-65 samt 2005)-": "All land, 1926–1965 and from 2005",
    "Tall": "Scots pine",
    "Contorta": "Lodgepole pine",
    "Gran": "Norway spruce",
    "Lövträd": "Broadleaves",
    "Alla trädslag": "All species",
    "Övr. lövträd": "Other broadleaves",
    "Björk": "Birch",
    "Total tillväxt": "Total growth",
    "Total avgång": "Total losses",
    "Avverkning av levande träd": "Felling of living trees",
    "Naturlig avgång": "Natural losses",
    "Exkl. fjäll": "Excluding mountains",
    "Inkl. fjäll (2017-)": "Including mountains from 2017",
    "Slutavverkning": "Final felling",
    "Gallring": "Thinning",
    "Röjning": "Cleaning",
    "Övriga huggningsarter": "Other methods",
    "Alla huggningsarter": "All methods",
    "Avverkad volym": "Volume felled",
    "Avverkad areal": "Area felled",
    "Privata AB": "Private companies",
    "Enskilda": "Individuals",
    "Övriga ägargrupper": "Other owners",
    "Alla ägargrupper": "All owners",
    "Levande träd - Tall": "Living Scots pine",
    "Levande träd - Gran": "Living Norway spruce",
    "Levande träd - Lövträd": "Living broadleaves",
    "Levande träd - Alla trädslag": "All living trees",
    "Döda träd - Alla trädslag": "All dead trees",
    "Levande och döda träd - Alla trädslag": "All living and dead trees",
    "Varav fällda kvarlämnade träd": "Of which felled trees left on site",
    "Number of filed cases": "Filed",
    "Number of determined cases": "Decided",
    "Number of pending cases December 31": "Pending at year-end",
    "Number of pending cases": "All pending",
    "Number of pending cases older than 6 months": "Over 6 months",
    "Number of pending cases older than 12 months": "Over 12 months",
    "Number of pending cases older than 24 months": "Over 24 months",
    "Number of filed bankruptcy matters": "Filed",
    "Number of concluded bankruptcy matters": "Concluded",
    "Number of pending bankruptcy matters December 31": "Pending at year-end",
    "Number of filed matters": "Filed",
    "Number of determined matters": "Decided",
    "Number of pending matters December 31": "Pending at year-end",
    "Administrative Courts of appeal": "Administrative Courts of Appeal",
    "total": "All",
    "totalt": "All",
    "sum": "All",
    "men": "Men",
    "women": "Women",
    "owner occupied, rented and tenant-owned dwellings": "All tenures",
    "share of enterprises, percent": "Estimate",
    "Share, percent": "Estimate",
    "share, percent": "Estimate",
    "Share of enterprises, percent": "Estimate",
    "Margin of error, ±": "Margin of error",
    "margin of error, ±": "Margin of error",
    "New rent per square metre": "New monthly rent per square metre",
    "New rent per dwelling": "New monthly rent per dwelling",
    "Median rent in rented dwellings": "Median",
    "Average rent in rented dwelling": "Mean",
    "Margin of error ±, median rent": "Median margin of error",
    "Margin of error ± , median rent": "Median margin of error",
    "Margin of error ± , average rent": "Mean margin of error",
    "Number of rooms including kitchen in completed dwellings in newly comstructed buildings": "Completed rooms including kitchens",
    "Completed dwellings in newly constructed buildings": "Completed dwellings",
    "use of at least one AI technology": "Any AI technology",
    "machinelearning": "Machine learning",
    "10 or more employees in total": "10 or more employees",
    "Monthly salary": "Mean",
    "Rated power capacity of batteries [MW]": "Rated power",
    "Storage capacity of batteries [MWh]": "Stored energy capacity",
}


SURVEY_LABELS = {
    "Totalt": "All",
    "Män": "Men",
    "Kvinnor": "Women",
    "Bor i inlandet": "Inland residents",
    "Bor i kustlandet": "Coastal residents",
    "16–30 år": "16–30 years",
    "31–50 år": "31–50 years",
    "51–80 år": "51–80 years",
    "Bor i Norrlandskusten": "Northern coast",
    "Bor i S.Ostkusten, Öland o Gotland": "Southern east coast including Öland and Gotland",
    "Bor i Sydkusten": "South coast",
    "Bor i Västkusten": "West coast",
    "Bor i S.Götalands inland": "Southern Götaland inland",
    "Bor i Götaland o Svealands slättbyggd": "Götaland and Svealand plains",
    "Bor i N.Götaland o Svealands inland": "Northern Götaland and Svealand inland",
    "Bor i Norrlands inland": "Norrland inland",
    "Bor i storstad": "Metropolitan residents",
    "Bor inte i storstad": "Outside metropolitan areas",
    "Abborre": "Perch",
    "Berggylta": "Ballan wrasse",
    "Blågylta": "Cuckoo wrasse",
    "Braxen": "Bream",
    "Gädda": "Pike",
    "Gös": "Pikeperch",
    "Harr": "Grayling",
    "Havsabborre": "Sea bass",
    "Havskräfta": "Norway lobster",
    "Hummer": "Lobster",
    "Karpfiskar (t.ex. mört, braxen)": "Carp family",
    "Övriga karpfiskar, t.ex. mört och asp": "Other carp species",
    "Krabbtaska": "Edible crab",
    "Lax": "Salmon",
    "Makrill": "Mackerel",
    "Pigghaj": "Spiny dogfish",
    "Piggvar": "Turbot",
    "Plattfisk/andra plattfiskar": "Flatfish",
    "Regnbåge": "Rainbow trout",
    "Röding": "Arctic char",
    "Signal- eller flodkräfta": "Signal or noble crayfish",
    "Sik": "Whitefish",
    "Sill/Strömming": "Herring",
    "Torsk": "Cod",
    "Övriga torskarter": "Other cod species",
    "Öring": "Trout",
    "Övriga arter": "Other species",
    "Inlandsfiske": "Inland",
    "Havs- och kustfiske": "Marine and coastal",
    "Utgifter för fiskeutrustning": "Fishing equipment",
    "Utgifter för kläder": "Clothing",
    "Utgifter för större inköp": "Major purchases",
    "Utgifter för resor": "Travel",
    "Utgifter för boende": "Lodging",
    "Utgifter för restaurangbesök": "Restaurants",
    "Utgifter för livsmedelsinköp": "Groceries",
    "Utgifter för fiskekort/tillstånd": "Permits",
    "Utgifter för guide/turbåt/hyrbåt": "Guides and boat hire",
    "Utgifter för drivmedel för båt": "Boat fuel",
    "Övriga utgifter, t.ex. båtplats": "Other",
    "Utgifter totalt (exkl. större inköp)": "Excluding major purchases",
    "Utgifter totalt (inkl. större inköp)": "Including major purchases",
    "Bottenhavet och Bottenviken": "Bothnian Sea and Bay",
    "Mellersta Östersjön": "Central Baltic",
    "Södra Östersjön": "Southern Baltic",
    "Öresund": "Öresund",
    "Kattegatt": "Kattegatt",
    "Skagerrak": "Skagerrak",
    "Vänern": "Vänern",
    "Vättern": "Vättern",
    "Mälaren": "Mälaren",
    "Hjälmaren": "Hjälmaren",
    "Götaland och Svealand (ej stora sjöarna)": "Götaland and Svealand excluding great lakes",
    "Norrlands inland (inkl. Storsjön)": "Norrland inland including Storsjön",
    "Samtliga områden": "All",
    "kväve": "Nitrogen",
    "fosfor": "Phosphorus",
    "tillförsel totalt": "Total input",
    "bortförsel totalt": "Total removal",
    "balans totalt": "Balance",
    "tillförsel med mineralgödsel": "Mineral fertilisers",
    "tillförsel med jordförbättringsmedel": "Soil improvers",
    "tillförsel med stallgödsel": "Manure",
    "tillförsel med betesgödsel": "Grazing manure",
    "tillförsel med utsäde": "Seed",
    "tillförsel med deposition": "Deposition",
    "tillförsel med slam": "Sewage sludge",
    "tillförsel med kvävefixering": "Nitrogen fixation",
    "bortförsel med skörd": "Harvest removal",
    "bortförsel med skörderester": "Residue removal",
    "balans därav ammoniakavgång": "Ammonia losses",
    "balans därav läckage": "Leaching",
    "Näringsbalansen i jordbruksmark, ton": "Total",
    "Näringsbalansen i jordbruksmark, kg per hektar": "Per hectare",
    "samtliga syften/ändamål": "All",
    "främjande av jordbruk, skogsbruk, jakt och fiske": "Agriculture forestry hunting and fishing",
    "främjande av industriell verksamhet": "Industry",
    "förbättring av energi- och vattenförsörjning": "Energy and water supply",
    "förbättring av transport och telekommunikationer": "Transport and telecommunications",
    "förbättring av boendemiljö och samhällsplanering": "Housing and planning",
    "förbättring av fysisk miljö och naturvård": "Environment and conservation",
    "förbättring av hälso- och sjukvård": "Health services",
    "förbättring av socialvård, social miljö, trygghet": "Social welfare",
    "förbättring av kulturutbud, massmedia, fritid": "Culture media and leisure",
    "förbättring av undervisning": "Education",
    "förbättring av arbetsmiljö och personalskydd": "Working environment",
    "förbättring av offentlig förvaltning, ekonomisk planering och övrig samhällsservice": "Public administration",
    "främjande av utforskning och utnyttjande av jorden och atmosfären": "Earth and atmosphere",
    "främjande av allmän vetenskaplig utveckling": "General advancement of knowledge",
    "främjande av allmän vetenskaplig utveckling: matematik/naturvetenskap": "Mathematics and natural sciences",
    "främjande av allmän vetenskaplig utveckling: teknik": "Engineering",
    "främjande av allmän vetenskaplig utveckling: medicin och hälsovetenskap": "Medicine and health",
    "främjande av allmän vetenskaplig utveckling: lantbruksvetenskap och veterinärmedicin": "Agriculture and veterinary medicine",
    "främjande av allmän vetenskaplig utveckling: samhällsvetenskap": "Social sciences",
    "främjande av allmän vetenskaplig utveckling: humaniora och konst": "Humanities and arts",
    "främjande av allmän vetenskaplig utveckling: tvärvetenskap": "Interdisciplinary",
    "allmän vetenskaplig utveckling som ej går att fördela på forskningsämnesområde": "General science",
    "främjande av rymdverksamhet": "Space",
    "förbättring av försvar": "Defence",
    "ej fördelat på ändamål": "Unallocated",
    "totalt": "All",
}
FISHING_STATS = {
    "TAB5435": {
        "Antal personer, tusental": "Estimate",
        "Felmarginal, tusental": "Margin of error",
    },
    "TAB4253": {
        "Utgifter, mnkr": "Estimate",
        "Felmarginal, utgifter för fritidsfisket, mnkr": "Margin of error",
    },
    "TAB4252": {
        "Antal ton behållen fångst": "Retained",
        "Felmarginal, antal ton behållen fångst": "Retained margin of error",
        "Antal ton återutsatt fångst": "Released",
        "Felmarginal, antal ton återutsatt fångst": "Released margin of error",
        "Antal ton fångst totalt": "Total",
        "Felmarginal, antal ton fångst totalt": "Total margin of error",
    },
    "TAB5470": {
        "Antal redskapsdagar i tusental med handredskap för fritidsfisket": "Hand-held",
        "Felmarginal, handredskap": "Hand-held margin of error",
        "Antal redskapsdagar i tusental med passiva redskap för fritidsfisket": "Passive",
        "Felmarginal, passiva redskap": "Passive margin of error",
    },
    "TAB4981": {
        "Antal dagar i tusental, totalt": "All",
        "Felmarginal, antal dagar i tusental totalt": "All margin of error",
        "Antal dagar i tusental varav med båt": "From a boat",
        "Felmarginal, antal dagar i tusental varav med båt": "From a boat margin of error",
    },
}


def pension_label(field, axis, text):
    if field == "Pensionssystem":
        return {
            "F": "Government employees, funded defined benefit schemes",
            "G": "Government employees, unfunded defined benefit schemes",
            "I": "All pension schemes",
            "J": "Resident households",
            "K": "Non-resident households",
        }.get(axis["code"], text)
    if field == "Bakgrund":
        return {"1": "Opening entitlements", "10": "Closing entitlements"}.get(
            text.split()[0], text
        )
    if field == "ContentsCode":
        return {
            "Current prices in SEK million": "Baseline",
            "Current prices, -1 percent in SEK million": "Lower rate",
            "Current prices, +1 percent in SEK million": "Higher rate",
        }[text]
    return LABELS.get(text, text)


def migration_label(field, axis, text):
    if field == "Kon":
        return {"1": "Men", "2": "Women", "1+2": "All", "00": "All", "TotSa": "All"}[
            axis["code"]
        ]
    if field == "Alder" and axis["code"] in ("SAMA", "TotSA"):
        return "All"
    if field == "UtInFlyttnLand" and axis["code"] == "TOT":
        return "All countries"
    if field == "ContentsCode":
        return {
            "Immigrations": "Immigration",
            "Emigrations": "Emigration",
            "Net Migration": "Net migration",
        }[text]
    return text[:1].upper() + text[1:]


def health_label(source, field, axis, text):
    if source.endswith(("beko", "cfod", "esys", "futb")):
        return TRANSLATIONS[text]
    if field == "Kön":
        return {"1+2": "All", "1": "Women", "2": "Men"}[axis["code"]]
    if field == "Ålder":
        age = (
            re.sub(r"^Totalt,? ", "", text)
            .replace(" år", "")
            .replace(" åldersstandardiserad", " (age-standardised)")
        )
        return re.sub(r"(?<=\d)-(?=\d)", "–", re.sub(r"-(?= |$)", "+", age))
    return LABELS.get(text, text)


def environment_label(source, field, text):
    if field == "Exploateringstyp" or field == "BehTyp":
        return text.capitalize()
    if field == "ContentsCode" and text.startswith("direct"):
        return "Direct and indirect" if "indirect" in text else "Direct"
    if field == "ContentsCode" and source == "TAB4422":
        return text.split(",")[0]
    return {
        "total (excluding overlap)": "All without overlap",
        "Area hectar": "Area",
        "Area in hectares": "Area",
        "Percentage share": "Share",
        "SCI Sites of Community Importance)": "Sites of Community Importance",
        "Protected sea water in hectare": "Protected area",
        "Total sea water in hectare": "Total area",
        "Share of protected sea water, in percent": "Protected share",
        "taxes on transportatioin": "Transport taxes",
        "all types of water sources": "All",
        "all wastewater disposal method": "All",
        "public water supply": "Public supply",
        "public wastewater disposal": "Public sewer",
        "total": "All",
    }.get(text, text[:1].upper() + text[1:])


def trade_and_population_label(source, field, axis, text):
    # Product names can be identical at different levels. Keep the published
    # classification next to the readable product, without requiring codes as input.
    if source in (
        "TAB1643",
        "TAB4749",
        "TAB6695",
        "TAB6696",
        "TAB5992",
        "TAB5994",
    ) and field not in ("ContentsCode", "Tid", "Region"):
        return f"{text} ({axis['code']})"
    if (
        source in ("TAB3195", "TAB1643", "TAB4749", "TAB5992", "TAB5994")
        and field == "ContentsCode"
    ):
        return "Imports" if "imports" in text.lower() else "Exports"
    if source in ("TAB2707", "TAB2791"):
        return {
            "ME0104B8": "Riksdag",
            "ME0104C5": "Regional councils",
            "ME0104C6": "Municipal councils",
            "ME0109AC": "European Parliament",
        }[axis["code"]]
    if source in ("TAB5390", "TAB5148"):
        return {
            "Total imports, SEK million": "Imports",
            "Total exports, SEK million": "Exports",
            "Net Trade of goods, SEK million": "Balance",
            "export": "Exports",
            "import": "Imports",
            "net": "Balance",
            "trade in services, total": "All services",
        }.get(text, text)
    if source.startswith("IAF-"):
        return {
            "-24": "Under 25",
            "men": "Men",
            "women": "Women",
            "basic benefits": "Basic benefit",
            "income-based benefits": "Income-based benefit",
        }.get(text, text)
    if source in ("TAB6640", "TAB6671", "TAB6757") and field == "Alder":
        # Disclosure control can produce different totals for each age classification.
        for suffix, label in [
            ("1", "single years"),
            ("5", "five-year groups"),
            ("10", "ten-year groups"),
        ]:
            if axis["code"] in ("100+" + suffix, "TOT" + suffix):
                return (
                    ("100+ years" if text.startswith("100") else "All ages")
                    + " ("
                    + label
                    + ")"
                )
    if source in ("TAB6641", "TAB6655", "TAB6640", "TAB6671", "TAB6757", "TAB6660"):
        return {
            "total, all men and women": "All",
            "total, all ages": "All",
            "total, all couples": "All",
            "Total, all domestic migration": "All",
        }.get(text, LABELS.get(text, text))
    return LABELS.get(text, text)


def readable_label(source, field, axis, text):
    overrides = CATEGORY_LABELS.get(source, {}).get(field, {})
    if axis["code"] in overrides:
        return overrides[axis["code"]]

    if source in FISHING_STATS and field == "ContentsCode":
        return FISHING_STATS[source][text]
    if source in (*FISHING_STATS, "TAB3035", "TAB3565"):
        return SURVEY_LABELS.get(text, text)
    if source == "TAB6831" and field == "BakgrVar":
        prefix = {
            "1": "Settlement background",
            "3": "Country of birth",
            "4": "Family background",
        }[axis["code"][0]]
        return prefix + " · " + text
    if source == "TAB1776":
        return pension_label(field, axis, text)

    if source in (
        "TAB6243",
        "TAB6244",
        "TAB6246",
        "TAB6247",
        "TAB6248",
        "TAB6249",
        "TAB6831",
    ):
        return {
            "boys and girls": "All",
            "girls": "Girls",
            "boys": "Boys",
            "total": "All",
            "total, women and men": "All",
        }.get(text, text[:1].upper() + text[1:])
    if (
        source in ("TAB5143", "TAB4887", "TAB4915", "TAB6411", "TAB6416", "TAB3677")
        and field == "ContentsCode"
    ):
        return "Margin of error" if "margin" in text.lower() else "Estimate"
    if (
        source in ("TAB6017", "TAB6062", "TAB4672", "TAB4673")
        and field == "ContentsCode"
    ):
        return {
            "Number of companies": "Number of enterprises",
            "Of which organisations whit economic activity": "Economically active organisations",
            "Of which organisation with economic activity": "Economically active organisations",
        }.get(text, text)
    if source in (
        "TAB6039",
        "TAB6656",
        "TAB4050",
        "TAB4389",
        "TAB5189",
        "TAB6673",
        "TAB6670",
    ):
        return migration_label(field, axis, text)
    if source.startswith("FOHM-"):
        return health_label(source, field, axis, text)

    if field == "SNI2007" and source in (
        "TAB6017",
        "TAB6062",
        "TAB6262",
        "TAB6272",
        "TAB6790",
        "TAB6791",
    ):
        if axis["code"].startswith("Total_"):
            return "All covered industries"
        return text[:1].upper() + text[1:]
    if source in (
        "TAB6829",
        "TAB6830",
        "TAB4308",
        "TAB6827",
        "TAB5361",
        "TAB4422",
        "TAB4562",
        "TAB4563",
        "TAB4560",
        "TAB4561",
        "TAB5502",
        "TAB4312",
        "TAB4617",
        "TAB4631",
        "TAB4634",
        "TAB5639",
    ):
        return environment_label(source, field, text)

    return trade_and_population_label(source, field, axis, text)


def project(source, axes, mapping):
    by = {a["dimension"]: a for a in axes}
    values = []
    for field in mapping["sources"][source]:
        if field.startswith("="):
            values.append(field[1:])
            continue
        a = by[field]
        # Courts publishes English names as category keys and Swedish labels as values.
        raw = a["code"] if source.startswith("Courts-") else a["label"]
        text = re.sub(r"\s+", " ", raw).strip()
        values.append(readable_label(source, field, a, text))
    return values
