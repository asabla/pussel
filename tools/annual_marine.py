"""Annual sampling effort and detections in Swedish marine monitoring archives."""

import csv
from collections import Counter, defaultdict
from datetime import date
from io import BytesIO, TextIOWrapper
from zipfile import ZipFile


def archive_link(resource, url, links):
    catalogue = "www.gbif.se/ipt/resource?r=" + resource
    return url == "https://www.gbif.se/ipt/archive.do?r=" + resource and any(
        link in links for link in ("http://" + catalogue, "https://" + catalogue)
    )


def rows(archive, member):
    with archive.open(member) as stream:
        with TextIOWrapper(stream, encoding="utf-8-sig", newline="") as text:
            yield from csv.DictReader(text, delimiter="\t", quoting=csv.QUOTE_NONE)


def sample_dates(archive):
    dates = {}
    for row in rows(archive, "event.txt"):
        sample = row["id"]
        if not sample or sample in dates:
            raise ValueError("Missing or repeated marine event")
        # A deployment may span several years. Use the date on the sample itself.
        dates[sample] = row["eventDate"]
    return dates


def observations(archive):
    dates = sample_dates(archive)
    seen = set()
    for row in rows(archive, "occurrence.txt"):
        sample = row["id"]
        record = row["occurrenceID"]
        if not record or record in seen:
            raise ValueError("Missing or repeated marine occurrence")
        seen.add(record)

        if sample not in dates or sample != row["eventID"]:
            raise ValueError("Marine occurrence has no matching event")

        status = row["occurrenceStatus"]
        name = row["scientificName"].strip()
        if not name or status not in {"present", "detected", "absent"}:
            raise ValueError("Unknown marine observation")
        yield date.fromisoformat(dates[sample]).year, sample, name, status != "absent"


def monitoring(raw, layout):
    samples = defaultdict(set)
    totals = Counter()
    detections = defaultdict(Counter)
    with ZipFile(BytesIO(raw)) as archive:
        for year, sample, name, detected in observations(archive):
            samples[year].add(sample)
            totals[year] += 1
            if detected:
                detections[year][name] += 1

    for year in sorted(totals):
        counts = detections[year]
        summary = [
            ("samples", "Samples", "samples", len(samples[year])),
            ("records", "Records", "records", totals[year]),
            ("positive", "Detections", "records", counts.total()),
            ("names", "Distinct names detected", "names", len(counts)),
        ]
        for code, label, unit, value in summary:
            axes = (("Statistic", code, label), ("Taxon", "all", "All"))
            yield axes, unit, year, value, None

        # No entry for a name does not establish that it was absent.
        for name, count in sorted(counts.items()):
            axes = (("Statistic", "positive", "Detections"), ("Taxon", name, name))
            yield axes, "records", year, count, None
