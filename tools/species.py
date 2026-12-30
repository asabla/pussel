"""Count published distribution units in the Swedish 2019 invasive species report."""

import xml.etree.ElementTree as ET

FEED = "https://geodata.naturvardsverket.se/atom/inspire/sd/SE_SD_IAS_serviceFeed.xml"
ARCHIVE = "https://geodata.naturvardsverket.se/nedladdning/inspire/sd/SE_SD_IAS_2019_"
GML = "{http://www.opengis.net/gml/3.2}"
SD = "{http://inspire.ec.europa.eu/schemas/sd/4.0}"
BASE = "{http://inspire.ec.europa.eu/schemas/base/3.3}"


def linked(record, urls, url, name):
    """The portal links the shared Atom feed. Match the report and species too."""
    return (
        FEED in urls
        and record["title"] == "Invasiva främmande arter, rapportering 2019: " + name
        and url == ARCHIVE + name.replace(" ", "_") + ".gml"
    )


def distribution(raw, layout):
    # The referenceSpeciesName and description repeat across unrelated files.
    # Check every local name against the species reviewed for this distribution.
    if b"<!DOCTYPE" in raw:
        raise ValueError("Unexpected document type in distribution")
    root = ET.fromstring(raw)
    if root.tag != GML + "FeatureCollection":
        raise ValueError("Expected a species feature collection")
    (members,) = root.findall(GML + "featureMembers")
    identifiers = set()
    for feature in members:
        if feature.tag != SD + "SpeciesDistributionUnit":
            raise ValueError("Unexpected distribution feature")
        name = feature.findtext(
            f"{SD}speciesName/{SD}SpeciesNameType/{SD}localSpeciesName"
        )
        if name != layout["localName"]:
            raise ValueError("Unexpected local species name")
        identity = feature.findtext(f"{SD}inspireId/{BASE}Identifier/{BASE}localId")
        if not identity or identity in identifiers:
            raise ValueError("Ambiguous distribution identifier")
        if not feature.findtext(f"{SD}geometry//{GML}posList"):
            raise ValueError("Missing distribution geometry")
        identifiers.add(identity)
    if not identifiers:
        raise ValueError("Empty distribution")
    # Distinct identifiers can share a polygon. This is a count of features.
    yield (
        (("Species", layout["name"], layout["name"]),),
        "features",
        2019,
        len(identifiers),
        None,
    )
