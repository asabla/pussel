"""Count published supply notices across the current list and its archive."""

import hashlib
import json
from collections import Counter
from datetime import date, datetime
from uuid import UUID
from xml.etree import ElementTree

NAMESPACE = "{http://eservices.lakemedelsverket.se/opendata/medicineshortage/v3/}"
LISTS = ("current", "historic")
TYPES = {"SHORTAGE": "Shortage", "CESSATION": "Cessation"}
GROUPS = {
    "A": "Alimentary tract and metabolism",
    "B": "Blood and blood forming organs",
    "C": "Cardiovascular system",
    "D": "Dermatologicals",
    "G": "Genitourinary system and sex hormones",
    "H": "Systemic hormones excluding sex hormones and insulins",
    "J": "Anti-infectives for systemic use",
    "L": "Antineoplastic and immunomodulating agents",
    "M": "Musculoskeletal system",
    "N": "Nervous system",
    "P": "Antiparasitic products",
    "Q": "Veterinary medicines",
    "R": "Respiratory system",
    "S": "Sensory organs",
    "V": "Various",
}


def index(cache, key):
    checksums = {}
    for name in LISTS:
        with (cache / f"{key}-{name}").open("rb") as stream:
            checksums[name] = hashlib.file_digest(stream, "sha256").hexdigest()
    return json.dumps(checksums, sort_keys=True).encode()


def publication(notice):
    identifier = UUID(notice.findtext(NAMESPACE + "MedicineShortageId"))
    kind = notice.findtext(NAMESPACE + "TypeOfShortage")
    published = date.fromisoformat(
        notice.findtext(NAMESPACE + "DateOfFirstPublication")
    )
    groups = {(code.text or "")[:1] for code in notice.iter(NAMESPACE + "ATC")}
    if kind not in TYPES or len(groups) != 1 or not groups <= GROUPS.keys():
        raise ValueError("Unexpected medicine notice classification")
    return identifier, (published, kind, groups.pop())


def read_notices(path, notices):
    with path.open("rb") as stream:
        events = ElementTree.iterparse(stream, events=("start", "end"))
        _, root = next(events)
        if root.tag != NAMESPACE + "OpenDataMedicineShortages":
            raise ValueError("Unexpected medicine register")

        issued = datetime.fromisoformat(root.attrib["creationDate"]).date()
        count = 0
        for event, node in events:
            if event != "end" or node.tag != NAMESPACE + "MedicineShortage":
                continue

            # One notice can cover many packs and remain in both lists.
            identifier, details = publication(node)
            if notices.setdefault(identifier, details) != details:
                raise ValueError("Conflicting medicine notice")
            count += 1
            node.clear()

        if not count:
            raise ValueError("Empty medicine register")
        return issued


def supply_notices(cache, key, raw):
    if index(cache, key) != raw:
        raise ValueError("Unverified medicine register")

    notices = {}
    dates = {read_notices(cache / f"{key}-{name}", notices) for name in LISTS}
    if len(dates) != 1:
        raise ValueError("Medicine lists have different issue dates")

    counts = Counter()
    for published, kind, group in notices.values():
        counts[kind, published.year, group] += 1
        counts[kind, published.year, "All"] += 1

    # Only emit zero for a group in a year with published notices of that type.
    for kind, year in sorted({(kind, year) for kind, year, _ in counts}):
        for code, label in {"All": "All groups", **GROUPS}.items():
            axes = (("Type", kind, TYPES[kind]), ("Group", code, label))
            yield axes, "notices", year, counts[kind, year, code], None


def safety_letters(raw, captured):
    """A letter may cover several products, and a product may have several letters."""
    root = ElementTree.fromstring(raw)
    if root.tag != "ArrayOfDocumentList" or not len(root):
        raise ValueError("Missing safety communications")
    dates = {}
    products = set()
    links = set()
    for entry in root:
        letter = entry.findtext("DokumentLänk")
        product = entry.findtext("NplId")
        published = date.fromisoformat(entry.findtext("PubliceringsDatum"))
        if (
            entry.tag != "DocumentList"
            or entry.findtext("Typ") != "DHPC"
            or not letter
            or not product
            or published > captured
            or dates.setdefault(letter, published) != published
            or (letter, product) in links
        ):
            raise ValueError("Inconsistent safety communication")
        products.add(product)
        links.add((letter, product))
    yield "Letters", "documents", len(dates)
    yield "Products", "products", len(products)
    yield "Product links", "links", len(links)
