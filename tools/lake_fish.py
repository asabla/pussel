"""Count classified survey lakes separately for each fish index and year."""

from collections import Counter

from annual_public import cell, sheet

INDICES = {6: "EQR8", 26: "AindexW5", 46: "EindexW3"}
STATUS = {"H": "High", "G": "Good", "M": "Moderate", "O": "Poor", "D": "Bad"}
COLUMNS = tuple("DEFGHIJKLMNOPQRSTUVWXYZ") + ("AA", "AB", "AC", "AD", "AE")


def counts(surveys, column):
    # Some high-status cells are lower case. An empty cell has no assessment.
    classes = Counter(row.get(column, "").strip().upper() for row in surveys)
    classes.pop("", None)
    if classes.keys() - STATUS.keys():
        raise ValueError("Unknown lake fish status")
    if classes:
        yield "Assessed", classes.total()
        for code, label in STATUS.items():
            yield label, classes[code]


def observations(rows):
    lakes = None
    for header, index in INDICES.items():
        if rows[header - 1]["D"] != index + "-klass per provfiskeår":
            raise ValueError("Unexpected lake fish index")
        surveys = [rows[n] for n in range(header + 1, header + 16)]
        identities = {(r["A"], r["B"], r["C"]) for r in surveys}
        if len(identities) != 15 or (lakes is not None and lakes != identities):
            raise ValueError("Lake survey roster changed")
        lakes = identities
        for year, column in enumerate(COLUMNS, start=1994):
            if rows[header][column] != str(year):
                raise ValueError("Unexpected lake survey year")
            for status, value in counts(surveys, column):
                yield cell({"Index": index, "Status": status}, year, "lakes", value)


def assessments(raw, spec):
    yield from observations(dict(sheet(raw, spec["sheet"])))
