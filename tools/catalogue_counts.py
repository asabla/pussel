"""Count catalogue records at capture time without importing individual objects."""

from collections import Counter
from urllib.parse import quote
from xml.etree import ElementTree

HERITAGE_API = "https://kulturarvsdata.se/ksamsok/api"
HERITAGE = "{http://kulturarvsdata.se/ksamsok#}"
RDF = "{http://www.w3.org/1999/02/22-rdf-syntax-ns#}"
STANDARD = "http://purl.org/dc/terms/Standard"
SPECIFICATIONS = "{https://ngs.ehalsomyndigheten.se/schema/}"
AREA_PREFIX = "https://ngs.ehalsomyndigheten.se/terminologi/hslomr/"


def collection_query(institution):
    return f'serviceOrganizationFull="{institution}"'


def collection_link(url, linked, institution):
    query = quote(collection_query(institution), safe="")
    return HERITAGE_API in linked and url == (
        f"{HERITAGE_API}?method=search&query={query}&hitsPerPage=1"
    )


def collection_size(raw, institution):
    result = ElementTree.fromstring(raw)
    if (
        result.tag != "result"
        or result.find("error") is not None
        or result.findtext("echo/query") != collection_query(institution)
        or result.findtext("echo/method") != "search"
    ):
        raise ValueError("Unexpected heritage search")

    # The first result confirms the institution. Only the search total is a count.
    records = result.findall("records/record")
    if (
        len(records) != 1
        or records[0].findtext(f".//{HERITAGE}serviceOrganizationFull") != institution
    ):
        raise ValueError("Unexpected heritage collection")
    total = int(result.findtext("totalHits", "0"))
    if total < 1:
        raise ValueError("Invalid collection size")
    return total


def specification_areas(record):
    areas = [
        item.get(RDF + "resource", "")
        for item in record.findall(SPECIFICATIONS + "hslomr")
    ]
    if not areas or len(areas) != len(set(areas)):
        raise ValueError("Missing or repeated care area")
    for area in areas:
        if not area.startswith(AREA_PREFIX) or area == AREA_PREFIX:
            raise ValueError("Unknown care area vocabulary")
        yield area.removeprefix(AREA_PREFIX)


def care_specifications(raw):
    # Resource descriptors and contact points share the same RDF document.
    counts = Counter()
    seen = set()
    for record in ElementTree.fromstring(raw).findall(RDF + "Description"):
        types = {item.get(RDF + "resource") for item in record.findall(RDF + "type")}
        if STANDARD not in types:
            continue
        identity = record.get(RDF + "about")
        if not identity or identity in seen:
            raise ValueError("Missing or repeated specification identity")
        seen.add(identity)
        counts.update(specification_areas(record))

    if not seen:
        raise ValueError("Empty care specification register")
    # Areas overlap. Each specification contributes once to the total.
    return len(seen), counts
