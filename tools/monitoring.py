"""Public environmental monitoring sites from the Swedish station register."""

import json
from datetime import datetime, timezone
from urllib.parse import quote
from uuid import UUID


def request_url(endpoint, host):
    fields = "position,site_id,station_id,name,county_id,datahost_id,classified,uuid"
    scope = quote(f"datahost_id={host} AND classified=false")
    return (
        endpoint + "service=WFS&version=2.0.0&request=GetFeature"
        "&typeNames=stationsregistret:active_site&srsName=EPSG:4326"
        f"&outputFormat=application/json&propertyName={fields}&cql_filter={scope}"
    )


def verify_distribution(plan, record):
    links = {
        url
        for distribution in record["distributions"]
        for url in distribution["accessUrls"] + distribution["downloads"]
    }
    host = plan["layout"]["host"]
    base = "https://stationsregister.miljodatasamverkan.se/geoserver/stationsregistret/"
    endpoint = base + "wfs?"
    # The portal specifies each programme's filter on its map layer.
    layer = base + f"wms?cql_filter=(datahost_id={host})"
    if (
        endpoint not in links
        or layer not in links
        or record["publisher"] != plan["publisher"]
        or plan["url"] != request_url(endpoint, host)
    ):
        raise ValueError("Unlinked monitoring programme")


def point(geometry):
    coordinates = geometry["coordinates"]
    if geometry["type"] != "Point" or len(coordinates) != 2:
        raise ValueError("Expected a single point")
    lon, lat = coordinates
    # The register includes offshore sites. Reject reversed axes outside the
    # regional envelope without clipping points to administrative borders.
    if not (0 < lon < 35 and 50 < lat < 75):
        raise ValueError("Unexpected monitoring coordinates")
    return dict(longitude=lon, latitude=lat)


def locations(data, host):
    if (
        data["type"] != "FeatureCollection"
        or data["crs"]["properties"]["name"] != "urn:ogc:def:crs:EPSG::4326"
        or not data["numberMatched"] == data["numberReturned"] == len(data["features"])
    ):
        raise ValueError("Incomplete register or unexpected reference system")

    sites = {}
    seen = set()
    for feature in data["features"]:
        properties = feature["properties"]
        identity = str(UUID(properties["uuid"]))
        if (
            feature["type"] != "Feature"
            or properties["classified"] is not False
            or properties["datahost_id"] != host
            or identity in seen
        ):
            raise ValueError("Unexpected or repeated monitoring site")
        seen.add(identity)
        if feature["geometry"] is not None:
            sites[identity] = dict(
                id=identity, name=properties["name"], **point(feature["geometry"])
            )
    if not sites:
        raise ValueError("No mapped sites")
    return [sites[key] for key in sorted(sites)]


def snapshot(key, plan, raw, source, record):
    verify_distribution(plan, record)
    data = json.loads(raw)
    captured = datetime.fromisoformat(data["timeStamp"])
    if captured.tzinfo != timezone.utc or captured.year != 2026:
        raise ValueError("Review register snapshot date before extending coverage")
    sites = locations(data, plan["layout"]["host"])
    omitted = data["numberMatched"] - len(sites)
    source.update(
        updated=data["timeStamp"],
        licence="CC0 1.0",
        method="Count of distinct public site IDs with point coordinates at the snapshot date.",
        notes=[
            f"Excluded {omitted} records without geometry. Sites may share a station or position.",
            "Registration does not establish sampling activity or environmental quality.",
        ],
    )
    yield dict(
        id=key,
        axes=[],
        label=plan["title"],
        unit="sites",
        points=[dict(year=captured.year, value=len(sites))],
        locations=sites,
        snapshot=captured.date().isoformat(),
    )
