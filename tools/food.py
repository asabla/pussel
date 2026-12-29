"""Read food composition for a reviewed selection of edible portions."""

import json
from math import isfinite

API = "https://dataportal.livsmedelsverket.se/livsmedel/api/v1/livsmedel"
UNITS = {
    code: unit
    for unit, names in {
        "g": "PROT FAT CHO FIBT NACL WATER SUGAD SUGFR FAPU",
        "mg": "FE CA K MG NA ZN P VITC VITE VITB6",
        "µg": "VITB12 VITD FOL SE ID",
    }.items()
    for code in names.split()
}
# ENERC is repeated in two units. Use kilocalories throughout.
UNITS["ENERC"] = "kcal"


def collect(layout, fetch):
    page = json.loads(fetch(API + "?limit=3000"))
    foods = {str(item["nummer"]): item for item in page["livsmedel"]}
    if page["_meta"]["offset"] != 0 or len(foods) != page["_meta"]["totalRecords"]:
        raise ValueError("Incomplete food index")
    rows = []
    for number, name in layout["foods"].items():
        if not number.isdecimal() or foods[number]["namn"] != name:
            raise ValueError(f"Food identity changed for {number}")
        nutrients = json.loads(fetch(f"{API}/{number}/naringsvarden"))
        rows.append(dict(food=foods[number], nutrients=nutrients))
    return json.dumps(rows, ensure_ascii=False, separators=(",", ":")).encode()


def observations(raw, layout):
    remaining = layout["foods"].copy()
    for item in json.loads(raw):
        food = item["food"]
        name = food["namn"]
        if remaining.pop(str(food["nummer"]), None) != name or not name:
            raise ValueError("Unexpected food in snapshot")
        seen = set()
        for row in item["nutrients"]:
            code = row.get("euroFIRkod")
            if code not in UNITS or (code == "ENERC" and row["enhet"] == "kJ"):
                continue
            if not row.get("matrisenhetkod"):
                continue
            if (
                row["enhet"] != UNITS[code]
                or row["viktGram"] != 100
                or row["matrisenhetkod"] != "W"
                or code in seen
            ):
                raise ValueError(
                    f"Unexpected nutrient basis or duplicate for {name} {code}"
                )
            seen.add(code)
            # Omit traces, censored measurements and undocumented value types.
            value = row.get("varde")
            if value is None or row.get("vardetypkod") not in {
                "LZ",
                "BE",
                "AV",
                "MN",
                "W",
                "MD",
            }:
                continue
            if (
                not isfinite(value)
                or value < 0
                or (row["vardetypkod"] == "LZ" and value != 0)
            ):
                raise ValueError(f"Invalid nutrient value for {name} {code}")
            yield name, row["namn"], row["enhet"], value
        if not {"PROT", "FAT", "ENERC"} <= seen:
            raise ValueError(f"Missing core nutrients for {name}")
    if remaining:
        raise ValueError("Incomplete food snapshot")
