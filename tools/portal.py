"""Project DIGG's flat DCAT-AP-SE RDF/XML export. Never dereference a record."""

import hashlib
import re
import xml.etree.ElementTree as ET
from collections import defaultdict
from urllib.parse import parse_qsl, unquote, urlsplit

URL = "https://admin.dataportal.se/all.rdf"
R = "{http://www.w3.org/1999/02/22-rdf-syntax-ns#}"
D = "{http://www.w3.org/ns/dcat#}"
T = "{http://purl.org/dc/terms/}"
E = "http://entryscape.com/terms/"
F = "{http://xmlns.com/foaf/0.1/}"
LANG = "{http://www.w3.org/XML/1998/namespace}lang"
KINDS = {
    D[1:-1] + "Dataset": "DATASET",
    D[1:-1] + "DatasetSeries": "SERIES",
    D[1:-1] + "DataService": "SERVICE",
    D[1:-1] + "Distribution": "DISTRIBUTION",
}


def public_link(s):
    try:
        u = urlsplit(s)
        return (
            u.scheme in ("http", "https")
            and u.hostname
            and u.username is None
            and not re.search(r"[\s\\\x00-\x1f]", s)
            and not re.search(
                r"(?:[?&#]|&amp;)(?:api.?key|access.?token|token|key|auth|subscription-key|sig|secret|password)=",
                unquote(s),
                re.I,
            )
            and not any(
                re.search(
                    "token|api.?key|password|signature|secret|^key$|^sig$|auth|subscription",
                    k,
                    re.I,
                )
                for k, v in parse_qsl(u.query, keep_blank_values=True)
            )
        )
    except ValueError:
        return False


def validate_xml(path):
    digest = hashlib.sha256()
    with path.open("rb") as f:
        last = b""
        for block in iter(lambda: f.read(1024**2), b""):
            if b"<!DOCTYPE" in last + block or b"\x00" in block:
                raise ValueError("Expected UTF-8 RDF/XML without DTD")
            digest.update(block)
            last = block[-16:]
    return digest.hexdigest()


def read_catalogue(path):
    names, distributions, records = {}, {}, {}
    inverse = defaultdict(set)
    for _, node in ET.iterparse(path):
        if node.tag != R + "Description":
            continue
        uri = node.get(R + "about") or "_:" + node.get(R + "nodeID", "")
        types = {x.get(R + "resource") for x in node.findall(R + "type")}
        kind = next((v for k, v in KINDS.items() if k in types), None)

        def values(*tags):
            items = [x for tag in tags for x in node.findall(tag)]
            items.sort(
                key=lambda x: {"sv": 0, "en": 1, "": 2}.get(x.get(LANG, "").lower(), 3)
            )
            return list(
                dict.fromkeys(
                    v
                    for x in items
                    if (
                        v := (
                            x.get(R + "resource")
                            or (
                                "_:" + x.get(R + "nodeID")
                                if x.get(R + "nodeID")
                                else x.text or ""
                            )
                        ).strip()
                    )
                )
            )

        def links(*tags):
            return list(filter(public_link, values(*tags)))

        def first(*tags):
            return next(iter(values(*tags)), None)

        if name := first(F + "name", "{http://www.w3.org/2006/vcard/ns#}fn"):
            names[uri] = name
        if not kind:
            node.clear()
            continue
        if uri in distributions or uri in records or uri == "_:":
            raise ValueError("Missing or duplicate DCAT identifier")

        titles = values(T + "title")
        row = dict(
            uri=uri,
            title=next(iter(titles), uri),
            licences=[
                v
                for v in values(T + "license")
                if not v.startswith(("http:", "https:")) or public_link(v)
            ],
            endpoints=links(D + "endpointURL"),
            formats=[
                x.split("/file-type/")[-1]
                for x in values(T + "format", D + "mediaType")
            ],
        )
        if kind == "DISTRIBUTION":
            distributions[uri] = dict(
                row,
                accessUrls=links(D + "accessURL"),
                downloads=links(D + "downloadURL"),
                service=E + "ServiceDistribution" in types,
                services=values(D + "accessService"),
            )
        else:
            for dataset in values(D + "servesDataset"):
                inverse[dataset].add(uri)
            records[uri] = dict(
                row,
                kind=kind,
                titles=titles,
                keywords=values(D + "keyword"),
                publisher=first(T + "publisher"),
                modified=first(T + "modified"),
                landingPages=links(D + "landingPage"),
                themes=[x.split("/data-theme/")[-1] for x in values(D + "theme")],
                rights=values(T + "accessRights"),
                documentation=links(D + "endpointDescription"),
                services=values("{" + E + "}servedByDataService"),
                distributions=values(D + "distribution"),
            )
        node.clear()
    return records, names, distributions, inverse


def resolve_links(records, names, distributions, inverse):
    missing = 0
    for uri, row in records.items():
        pub = row["publisher"]
        row["publisher"] = names.get(pub, pub)
        ds = row["distributions"]
        row["distributions"] = [distributions[d] for d in ds if d in distributions]
        missing += len(ds) - len(row["distributions"])

        services = set(row["services"]) | inverse[uri]
        for dist in row["distributions"]:
            services.update(dist["services"])
        row["services"] = sorted(services)

        for field in ("formats", "licences", "endpoints"):
            combined = set(row[field])
            for dist in row["distributions"]:
                combined.update(dist[field])
            if field == "endpoints":
                for service in services:
                    if service in records and records[service]["kind"] == "SERVICE":
                        combined.update(records[service]["endpoints"])
            row[field] = sorted(combined)
    return missing


def project(path):
    checksum = validate_xml(path)
    records, names, distributions, inverse = read_catalogue(path)
    missing = resolve_links(records, names, distributions, inverse)

    rows = sorted(records.values(), key=lambda x: (x["title"].casefold(), x["uri"]))
    if any(
        not public_link(v)
        for row in rows
        for v in [row["uri"]]
        if v.startswith(("http:", "https:"))
    ):
        raise ValueError("Review unsafe primary identifier")
    if len(rows) < 25000 or len(distributions) < 30000 or missing > 1000:
        raise ValueError(
            "Unexpected catalogue coverage. Review the export before publishing."
        )

    return dict(
        source=URL,
        sha256=checksum,
        missingDistributions=missing,
        distributionCount=len(distributions),
        serviceDistributionCount=sum(d["service"] for d in distributions.values()),
        records=rows,
    )
