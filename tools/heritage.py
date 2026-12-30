"""Count register entries at their published grain, independently of map geometry."""

import csv
import sqlite3
from collections import Counter
from contextlib import closing
from io import StringIO


def collection(raw):
    rows = csv.DictReader(StringIO(raw.decode("utf-8-sig")), strict=True)
    works = {}
    for row in rows:
        key = row["id"].strip()
        form = row["artform"].strip()
        if not key or not form or key in works:
            raise ValueError("Expected one art form per inventory number")
        works[key] = form
    if not works:
        raise ValueError("Empty art collection")
    return {"All": len(works), **Counter(works.values())}


def world_heritage(db):
    # A serial property such as the naval port has several polygon records.
    sites = {}
    parts = Counter()
    for identifier, name, year in db.execute(
        "SELECT id, sitename_eng, legalfoundationyear FROM varldsarv_sverige_polygon"
    ):
        if (
            not identifier
            or not name
            or not year
            or sites.setdefault(identifier, (name, year)) != (name, year)
        ):
            raise ValueError("Inconsistent World Heritage property")
        parts[name] += 1
    if not sites or len(sites) != len(parts):
        raise ValueError("World Heritage names must identify individual properties")
    yield dict(Site="All", Statistic="Sites"), "sites", len(sites)
    yield dict(Site="All", Statistic="Mapped parts"), "parts", parts.total()
    for name, year in sorted(sites.values()):
        yield dict(Site=name, Statistic="Mapped parts"), "parts", parts[name]
        yield dict(Site=name, Statistic="Inscription year"), "year", year


def protected_areas(db):
    kinds = {"BYGGNADSMINNE": "Individual", "STATLIGT_BYGGNADSMINNE": "State"}
    statuses = {0: "Current", 1: "Former"}
    areas = set()
    counts = Counter()
    for identifier, kind, ended in db.execute(
        "SELECT id, skyddstyp_id, havt_skydd FROM byggnadsminnen_skyddsomraden_sverige_polygon"
    ):
        if not identifier or identifier in areas:
            raise ValueError("Expected distinct protection areas")
        areas.add(identifier)
        counts[kinds[kind], statuses[ended]] += 1
    if not areas:
        raise ValueError("Empty protection register")
    for (kind, status), count in sorted(counts.items()):
        yield dict(Protection=kind, Status=status), "areas", count


def inventory(raw, layer):
    reader = {"world": world_heritage, "protection": protected_areas}[layer]
    with closing(sqlite3.connect(":memory:")) as db:
        db.deserialize(raw)
        db.execute("PRAGMA trusted_schema = OFF")
        db.execute("PRAGMA query_only = ON")
        if db.execute("PRAGMA application_id").fetchone() != (0x47504B47,):
            raise ValueError("Expected a GeoPackage")
        yield from reader(db)
