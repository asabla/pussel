"""Preserve the scope of the published commuting network and occupation assessments."""

import json
from collections import Counter, defaultdict
from datetime import date


def commuting(document):
    """Report only published pairs. An unlisted route can have commuters."""
    constraints = document["metadata"]["constraints"]
    if constraints != {"max_distance_km": 150, "min_commuters": 10}:
        raise ValueError("Unexpected commuting thresholds")
    areas = document["data"]
    labels = {code: area["preferred_label"].strip() for code, area in areas.items()}
    if not areas or not all(labels.values()) or len(set(labels.values())) != len(areas):
        raise ValueError("Missing or ambiguous commuting area")
    for origin, area in areas.items():
        seen = set()
        for destination in area["destinations"]:
            target = destination["id"]
            count = destination["commuters"]
            if (
                target == origin
                or target in seen
                or len(seen) >= 10
                or target not in labels
                or labels[target] != destination["preferred_label"]
                or type(count) is not int
                or count < constraints["min_commuters"]
            ):
                raise ValueError("Unexpected commuting destination")
            seen.add(target)
            yield dict(Origin=labels[origin], Destination=labels[target]), count


def occupation_outlook(document):
    """Several job profiles can share one forecast. Count each national assessment once."""
    national = {}
    for profile in document["data"].values():
        for occupation in profile["analysis_occupations"]:
            (country,) = [
                row
                for row in occupation["analyses"]
                if row["region"]["national_code"] == "00"
            ]
            identity = occupation["id"]
            assessment = country["recruitment_situation"], country["forecast"]
            if national.setdefault(identity, assessment) != assessment:
                raise ValueError("Conflicting national outlook for one occupation")

    recruitment = {
        "brist": "Shortage",
        "balans": "Balance",
        "överskott": "Surplus",
        "paradox": "Recruitment difficulties despite available labour",
        None: "Unassessed",
    }
    outlook = {
        "öka": "Rising",
        "minska": "Falling",
        "vara oförändrad": "Stable",
        None: "Unassessed",
    }
    for (situation, forecast), count in Counter(national.values()).items():
        yield dict(Recruitment=recruitment[situation], Demand=outlook[forecast]), count


def training_modules(document):
    """Count distinct module titles per programme title across local course IDs."""
    by_programme = defaultdict(set)
    display_names = {}
    for module in document:
        title = " ".join(module["modulnamn"].split())
        for programme in module["arbetsmarknadsutbildningar_där_modulen_förekommer"]:
            name = " ".join(programme["utbildningsnamn"].split())
            if not name or not title:
                raise ValueError("Missing training title")
            # Selectors ignore case. Merge spelling variants before counting.
            label = display_names.setdefault(name.casefold(), name)
            by_programme[label].add(title.casefold())
    for name, modules in by_programme.items():
        yield dict(Programme=name), len(modules)


def publication(raw, captured, report):
    document = json.loads(raw)
    if report == "training":
        # The mapping has no publication date. Keep the retrieval date.
        return captured, "module titles", training_modules(document)
    metadata = document["metadata"]
    field, unit, observations = {
        "routes": ("generated_at", "commuters", commuting),
        "outlook": ("source_date", "occupations", occupation_outlook),
    }[report]
    published = date.fromisoformat(metadata[field])
    if published.year != captured.year or published > captured:
        raise ValueError("Work register outside the snapshot period")
    return published, unit, observations(document)


def classification_counts(raw, layout):
    """Count codes at one depth. A parent and its children are overlapping scopes."""
    codes = set()
    counts = Counter()
    width = layout["depth"]
    prefixes = layout.get("prefixes")
    for entry in json.loads(raw)["data"]["concepts"]:
        code = entry[layout["code"]]
        if (
            entry["type"] != layout["category"]
            or not entry["preferred_label"].strip()
            or len(code) != width
            or not code.isalnum()
            or code in codes
        ):
            raise ValueError("Invalid or repeated classification code")
        codes.add(code)
        if prefixes:
            prefix = code[: layout["prefixLength"]]
            counts[prefixes[prefix]] += 1
    if not codes:
        raise ValueError("Empty classification")
    yield "All", len(codes)
    yield from sorted(counts.items())
