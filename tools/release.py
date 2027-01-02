"""Build the read-only portal + annual bundle from a reviewed list of requests."""

import argparse
import gzip
import hashlib
import json
import tempfile
import time
from datetime import date, datetime, timezone
from pathlib import Path
from urllib import parse, request

import annual
import annual_medicines
import annual_public
import food
import municipal_comparisons
import portal
import registers

ROOT = Path(__file__).resolve().parents[1]
HOSTS = dict(
    Boras="catalog.boras.se",
    Botkyrka="data.botkyrka.se",
    Kungsbacka="kungsbacka.entryscape.net",
    Eslov="catalog.eslov.se",
    Essunga="catalog.essunga.se",
    Gavle="catalog.gavle.se",
    Gotene="catalog.gotene.se",
    Gullspang="catalog.gullspang.se",
    Kungalv="catalog.kungalv.se",
    Lidkoping="catalog.lidkoping.se",
    LillaEdet="catalog.lillaedet.se",
    Ulricehamn="catalog.ulricehamn.se",
    Harryda="catalog.harryda.se",
    Mariestad="catalog.mariestad.se",
    Molndal="catalog.molndal.se",
    Skara="catalog.skara.se",
    Stenungsund="catalog.stenungsund.se",
    Tjorn="catalog.tjorn.se",
    Tomelilla="data.tomelilla.se",
    Toreboda="catalog.toreboda.se",
    Vara="catalog.vara.se",
    Arbetsformedlingen="data.arbetsformedlingen.se",
    Karlskrona="service.karlskrona.se",
    Lomma="catalog.lomma.se",
    Lidingo="metadata.lidingo.se",
    Tierp="www.tierp.se",
    Alvkarleby="www.alvkarleby.se",
    Habo="www.habo.se",
    Varberg="varberg.se",
    Landskrona="cms.landskrona.se",
    Helsingborg="oppnadata.helsingborg.se",
    UmeaEnergi="opendata.umea.se",
    OpenKnowledge="free.entryscape.com",
    Umea="opendata.umea.se",
    Skovde="karta.skovde.se",
    Sodertalje="static-content.sodertalje.se",
    VGR="raw.githubusercontent.com",
    WestRegion="vgregion.entryscape.net",
    GovernmentDocuments="g0v.se",
    Goteborg="catalog.goteborg.se",
    NatureArchive="stationsregister.miljodatasamverkan.se",
    WestTourism="vgregion.entryscape.net",
    HeritageBoard="pub.raa.se",
    Anslutna="zenodo.org",
    RegionSkane="geodata.skane.se",
    Vakin="opendata.umea.se",
    Malmo="opendata-api.malmo.se",
    KSamsok="kulturarvsdata.se",
    EHealth="ngs.ehalsomyndigheten.se",
    Swedac="api2.swedac.se",
    Nobel="api.nobelprize.org",
    HydroObs="opendata-download-hydroobs.smhi.se",
    OceanObs="opendata-download-ocobs.smhi.se",
    SHARK="www.gbif.se",
    PRV="www.prv.se",
    MYH="qdb-external-api.myh.se",
    Avropa="www.avropa.se",
    MPA="docetp.mpa.se",
    FoodAgency="dataportal.livsmedelsverket.se",
    Skolverket="api.skolverket.se",
    Riksarkivet="filer.riksarkivet.se",
    JobTech="data.jobtechdev.se",
    Skjutsgruppen="resor.skjutsgruppen.se",
    Snusjakten="snusjakten.se",
    InvasiveSpecies="geodata.naturvardsverket.se",
    NV="stationsregister.miljodatasamverkan.se",
    KB="bibstat.kb.se",
    Heby="www.heby.se",
    CivicTech="raw.githubusercontent.com",
    SwedishPolls="raw.githubusercontent.com",
    Lansstyrelserna="catalog.lansstyrelsen.se",
    Vardbetyg="vardbetyg.se",
    Barnsakert="www.barnsakert.se",
    SVA="data.sva.se",
    PTS="statistik.pts.se",
    PRO="free.entryscape.com",
    Formas="stformdatalagret.gdp.formas.se",
    Vinnova="data.vinnova.se",
    Digg="catalog.digg.se",
    Svk="data.svk.se",
    Tillvaxtverket="oppnadata.tillvaxtverket.se",
    Skatteverket="skatteverket.entryscape.net",
    Boverket="www.boverket.se",
    HaV="www.havochvatten.se",
    Kolada="api.kolada.se",
    FK="www.forsakringskassan.se",
    EI="ei.entryscape.net",
    IAF="catalog.iaf.se",
    Kronofogden="kronofogden.entryscape.net",
    Transportstyrelsen="transportstyrelsen.entryscape.net",
    Courts="pxweb.etjanst.domstol.se",
    SLU="skogsstatistik.slu.se:443",
    CSN="statistik.csn.se:443",
    FOHM="fohm-app.folkhalsomyndigheten.se",
    SCB="statistikdatabasen.scb.se",
    Eurostat="ec.europa.eu",
    SMHI="opendata-download-metobs.smhi.se",
    Riksbank="api.riksbank.se",
)


class FixedHost(request.HTTPRedirectHandler):
    def redirect_request(self, req, fp, code, msg, headers, newurl):
        # The portal still links to the previous publication timestamp for this ledger.
        if (
            req.full_url
            == "https://varberg.se/download/18.64b3f6e618e0c092f3c82b18/1712569357891/Leverant%C3%B6rsreskontra2024.csv"
            and newurl
            == "https://varberg.se/download/18.64b3f6e618e0c092f3c82b18/1731319035567/Leverant%C3%B6rsreskontra2024.csv"
        ):
            return super().redirect_request(req, fp, code, msg, headers, newurl)

        # Malmö signs a temporary download URL for this single GeoJSON resource.
        target = parse.urlsplit(newurl)
        resource = "cffa4c12-4fda-4b63-babc-5892d3c57b9b"
        if (
            parse.urlsplit(req.full_url).netloc == HOSTS["Malmo"]
            and req.full_url.endswith(
                f"/resource/{resource}/download/malmolinjer.geojson"
            )
            and target.scheme == "https"
            and target.netloc
            == "83025b28472d6aa2bf5ae59f3724aa78.eu.r2.cloudflarestorage.com"
            and target.path
            == f"/ckan-city-of-malmo-prod/resources/{resource}/malmolinjer.geojson"
        ):
            return super().redirect_request(req, fp, code, msg, headers, newurl)
        return None


def download(cache, plans):
    opener = request.build_opener(FixedHost)
    cache.mkdir(parents=True, exist_ok=False)

    def fetch(key, url, maximum, provider=None, body=None):
        if provider:
            u = parse.urlsplit(url)
            host = HOSTS[provider]
            if provider == "Karlskrona" and key in (
                "Karlskrona-pumps",
                "Karlskrona-parking",
            ):
                host = "opendata.arcgis.com"
            if provider == "Transportstyrelsen" and key in (
                "Transportstyrelsen-emissions",
                "Transportstyrelsen-plates",
                "Transportstyrelsen-scrapping",
            ):
                host = "www.transportstyrelsen.se"
            annual.require(u.scheme == "https" and u.netloc == host, key)
            time.sleep({"Riksbank": 13, "Courts": 7, "SLU": 4}.get(provider, 1))
        print("Downloading", key, flush=True)
        if body:
            url = request.Request(
                url, json.dumps(body).encode(), {"Content-Type": "application/json"}
            )
        with opener.open(url, timeout=120) as r:
            data = r.read(maximum * 1024**2 + 1)
            annual.require(r.status == 200 and 0 < len(data) <= maximum * 1024**2, key)
            return data

    (cache / "all.rdf").write_bytes(fetch("all.rdf", portal.URL, 192))
    download_sources(cache, plans, fetch)
    return datetime.now(timezone.utc).date()


def download_sources(cache, plans, fetch):
    batches = {}
    for key, plan in plans.items():
        annual.require(Path(key).name == key, key)
        provider, url = plan["provider"], plan["url"]
        if files := plan.get("layout", {}).get("files"):
            for year, item in files.items():
                annual.require(
                    provider
                    in (
                        "Skatteverket",
                        "Digg",
                        "Transportstyrelsen",
                        "KB",
                        "Heby",
                        "Varberg",
                        "Landskrona",
                    )
                    and len(year) == 4
                    and year.isdigit(),
                    key,
                )
                (cache / (key + "-" + year)).write_bytes(
                    fetch(key, item["url"], 32, provider)
                )
            data = annual_public.build_index(files, cache, key)
        elif provider == "EI" and "urls" in plan["layout"]:
            files = [
                fetch(key, u, 1, provider).decode("utf-8-sig")
                for u in plan["layout"]["urls"].values()
            ]
            data = json.dumps(files, ensure_ascii=False).encode()
        elif provider == "MPA" and "urls" in plan["layout"]:
            for name in annual_medicines.LISTS:
                endpoint = plan["layout"]["urls"][name]
                (cache / f"{key}-{name}").write_bytes(
                    fetch(key, endpoint, 128, provider)
                )
            data = annual_medicines.index(cache, key)
        elif provider == "FoodAgency":
            data = food.collect(
                plan["layout"], lambda endpoint: fetch(key, endpoint, 12, provider)
            )
        elif provider == "Skolverket":
            data = registers.school_register(
                url, lambda endpoint: fetch(key, endpoint, 12, provider)
            )
        elif provider == "Kolada":
            # Each evidence record keeps the checksum of its original multi-indicator response.
            if url not in batches:
                if "comparison" in plan["layout"]:
                    batches[url] = municipal_comparisons.collect(
                        plan["layout"],
                        lambda endpoint: fetch(key, endpoint, 12, provider),
                    )
                else:
                    batches[url] = fetch(key, url, 12, provider)
            data = batches[url]
        else:
            data = fetch(
                key,
                url,
                {
                    "Riksarkivet": 48,
                    "PRV": 24,
                    "PRO": 24,
                    "Svk": 140,
                    "Formas": 112,
                    "FK": 64
                    if key
                    in (
                        "FK-compensation-type",
                        "FK-stress-caseload",
                        "FK-dental-subscriptions",
                        "FK-child-care-applications",
                        "FK-dental-procedures",
                    )
                    else 32,
                    "Tillvaxtverket": 80,
                    "Skatteverket": 32,
                }.get(provider, 12),
                provider,
                plan.get("body"),
            )
        (cache / key).write_bytes(data)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument(
        "cache", type=Path, help="Fresh directory for raw inputs, outside the project"
    )
    parser.add_argument(
        "--offline",
        type=date.fromisoformat,
        metavar="YYYY-MM-DD",
        help="Use existing files with this UTC retrieval date",
    )
    parser.add_argument(
        "--output", type=Path, default=ROOT / "Data" / "national.json.gz"
    )
    args = parser.parse_args()
    plans = json.loads((ROOT / "tools" / "sources.json").read_text())
    retrieved = args.offline or download(args.cache, plans)
    catalogue = portal.project(args.cache / "all.rdf")
    rows = {r["uri"]: r for r in catalogue["records"]}
    panel = annual.build(args.cache, plans, rows, retrieved)
    n = sum(p["value"] is not None for s in panel["series"] for p in s["points"])
    annual.require(
        n >= 710000 and len(panel["series"]) >= 55000, "Unexpected annual coverage loss"
    )
    release = dict(retrieved=str(retrieved), **catalogue, **panel)
    binary = gzip.compress(
        json.dumps(
            release, separators=(",", ":"), ensure_ascii=False, allow_nan=False
        ).encode(),
        compresslevel=6,
        mtime=0,
    )
    with tempfile.NamedTemporaryFile(dir=args.output.parent, delete=False) as f:
        f.write(binary)
    Path(f.name).replace(args.output)
    print(len(rows), "records,", len(panel["series"]), "series,", n, "values")
    print(hashlib.sha256(binary).hexdigest(), args.output)


if __name__ == "__main__":
    main()
