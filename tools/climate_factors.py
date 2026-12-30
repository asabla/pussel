"""Generic construction and energy factors in the climate declaration workbook."""

from annual_public import number, sheet

STAGES = {
    "F": "Production conservative",
    "G": "Transport",
    "H": "Construction waste conservative",
    "J": "Production typical",
    "K": "Energy typical",
}


def factors(raw, version):
    rows = sheet(raw, 1)
    _, header = next(rows)
    expected = [
        "Resource ID",
        "Product name",
        "Category",
        "Version",
        "Updated",
        "A1-A3 resources climate impact, conservative value",
        "A4 transport climate impact GWP-GHG",
        "A5 average waste climate impact GWP-GHG, conservative value",
        "Unit for climate impact",
        "A1-A3 building product's climate impact GWP-GHG, typical value",
        "Energy product's climate impact GWP-GHG, typical value",
    ]
    if [header.get(col) for col in "ABCDEFGHIJK"] != expected:
        raise ValueError("Unexpected climate database columns")

    seen = set()
    for _, row in rows:
        identity = row["A"]
        if not identity or identity in seen or row["D"] != version:
            raise ValueError("Missing or repeated resource or unexpected version")
        seen.add(identity)
        unit = row["I"]
        # Energy and construction materials use different reference quantities.
        # A blank stage has no factor, while zero waste is a reported value.
        if unit in ("kg CO₂e/MJ", "kg CO₂e/kWh"):
            columns = "K"
        elif unit in ("kg CO₂e/kg", "kg CO₂e/m²"):
            columns = "FGHJ"
        else:
            raise ValueError("Unknown emissions denominator")
        if {c for c in STAGES if row.get(c)} != set(columns):
            raise ValueError("Inconsistent life cycle stages")
        for col in columns:
            yield (
                dict(Category=row["C"], Product=row["B"], Stage=STAGES[col]),
                unit,
                number(row[col]),
            )
