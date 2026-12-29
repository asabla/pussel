"""Preserve the scope of the published commuting network and occupation assessments."""

import json
from collections import Counter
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


def publication(raw, captured, report):
    document = json.loads(raw)
    metadata = document["metadata"]
    field, unit, observations = {
        "routes": ("generated_at", "commuters", commuting),
        "outlook": ("source_date", "occupations", occupation_outlook),
    }[report]
    published = date.fromisoformat(metadata[field])
    if published.year != captured.year or published > captured:
        raise ValueError("Work register outside the snapshot period")
    return published, unit, observations(document)
