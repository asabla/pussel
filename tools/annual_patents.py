"""Count dated Swedish patent publications in a complete ST.37 authority archive."""

from collections import Counter
from io import BytesIO
from xml.etree import ElementTree
from zipfile import ZipFile

CATALOGUE = "https://www.prv.se/sv/patent/databaser/dokumentlistor-authority-files/"
ARCHIVE = "https://www.prv.se/globalassets/dokument/patent/dokumentlistor/se_authority_files_20260917.zip"
EDITION = "20260917"


def publication_year(entry, kind, seen):
    document = entry.find("publication-reference/document-id")
    if (
        document is None
        or document.findtext("country") != "SE"
        or document.findtext("kind", "").strip() != kind
    ):
        raise ValueError("Unexpected patent publication reference")
    number = document.findtext("doc-number")
    if not number or number in seen:
        raise ValueError(
            "Missing or repeated publication number within a document kind"
        )
    seen.add(number)

    # A missing archive copy (M) still records a published document. Deleted,
    # paper announcements, unused numbers and unpublished entries do not.
    status = entry.findtext("exception-code")
    if status not in {"", "M", "D", "P", "W", "X"}:
        raise ValueError("Unknown patent publication status")
    stamp = document.findtext("date")
    if not stamp or status not in {"", "M"}:
        return None
    if len(stamp) != 8 or not stamp.isdigit() or stamp > EDITION:
        raise ValueError("Unexpected patent publication date")
    return int(stamp[:4])


def annual_counts(stream, kind):
    seen = set()
    counts = Counter()
    events = ElementTree.iterparse(stream, events=("start", "end"))
    _, root = next(events)
    if (
        root.tag != "authority-file"
        or root.get("country") != "SE"
        or root.get("date-produced") != EDITION
    ):
        raise ValueError("Unexpected authority file edition")
    for event, node in events:
        if event == "end" and node.tag == "authority-file-entry":
            year = publication_year(node, kind, seen)
            if year is not None:
                counts[year] += 1
            root.clear()
    if not seen:
        raise ValueError("Empty authority file")
    return counts


def publications(raw, layout):
    # The incremental file repeats part of the full edition. Read each full part once.
    kinds = layout["kinds"]
    with ZipFile(BytesIO(raw)) as archive:
        parts = [
            f"SE_authority_files_{EDITION}/SE_AF_{kind}-documents_{index}of24_{EDITION}.xml"
            for index, kind in enumerate(kinds, 1)
        ]
        names = [name for name in archive.namelist() if "-documents_" in name]
        if len(parts) != 24 or sorted(names) != sorted(parts):
            raise ValueError("Incomplete or repeated authority file parts")
        for kind, path in zip(kinds, parts, strict=True):
            with archive.open(path) as stream:
                counts = annual_counts(stream, kind)
            for year, count in sorted(counts.items()):
                yield (("Document", kind, kinds[kind]),), "documents", year, count, None
