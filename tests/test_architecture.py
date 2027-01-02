"""Offline gate for vocabulary, contract ownership and equivalent-source onboarding."""

import gzip
import json
import shutil
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "tools"))
import packages
import release
import semantics

root = Path(__file__).resolve().parents[1]


class Architecture(unittest.TestCase):
    def test_discovery_keeps_ordered_series_metadata_without_observations(self):
        sources = [{"id": "survey"}]
        rows = [
            dict(id=key, sourceId="survey", label=key, unit="persons", axes=[])
            for key in ("second", "first")
        ]
        panel = dict(
            sources=sources,
            records=[{"kind": "DATASET"}],
            series=[dict(row, points=[dict(year=2025, value=0)]) for row in rows],
        )
        with tempfile.TemporaryDirectory() as directory:
            path = Path(directory) / "panel.gz"
            path.write_bytes(gzip.compress(packages.encode(panel)))
            self.assertEqual(
                semantics.discovery_metadata(path), dict(sources=sources, series=rows)
            )

    def test_measure_and_shortcut_cannot_share_a_public_field(self):
        concepts = [
            ["@housing", "Housing", "Homes and rents."],
            ["rent", "Rent", "Rent by ownership.", "hyra"],
        ]
        shortcuts = [["housing.rent", "Mean rent", "Annual mean.", "medelhyra"]]
        with patch.object(semantics, "lines", side_effect=[concepts, shortcuts]):
            with self.assertRaisesRegex(ValueError, "conflicts.*housing.rent"):
                semantics.read_topics({"rent": "survey"}, {"housing.rent": "mean"})

    def test_all_planned_providers_have_an_approved_download_host(self):
        plans = json.loads((root / "tools/sources.json").read_text())
        self.assertLessEqual(
            {plan["provider"] for plan in plans.values()}, release.HOSTS.keys()
        )

    def test_domain_files_do_not_name_inputs(self):
        names = [
            root / "tools" / f for f in ("concepts.txt", "headlines.txt", "named.json")
        ] + [root / "Data/domain-model.json"]
        for f in names:
            self.assertNotRegex(
                f.read_text(),
                r"TAB\d+|FOHM-|SMHI\d+|sdg_\d+|Courts-|SLU-|IAF-|Kronofogden-|Transportstyrelsen-|Kolada-|FK-|EI-|Formas-|Vinnova-|Digg-|PTS-|PRO-|Svk-|SVA-|Vardbetyg-|Barnsakert-|CivicTech-|Riksarkivet-|JobTech-|FoodAgency-|Skolverket-|MPA-|Avropa-|MYH-|KSamsok-|EHealth-|Swedac-|HydroObs-|OceanObs-|RegionSkane-|GovernmentDocuments-|Goteborg-|NatureArchive-|HeritageBoard-|WestRegion-|WestTourism-|Anslutna-|VGR-|Arbetsformedlingen-|Karlskrona-|Tierp-|Alvkarleby-|Habo-|Landskrona-|Varberg-|Helsingborg-|UmeaEnergi-|OpenKnowledge-|Umea-|Skovde-|Sodertalje-|Vakin-|Malmo-|SHARK-|PRV-|Nobel-|Skjutsgruppen-|Snusjakten-|Boras-|Botkyrka-|Kungsbacka-|Eslov-|Essunga-|Gavle-|Gotene-|Gullspang-|Kungalv-|Lidkoping-|LillaEdet-|Ulricehamn-|Harryda-|Mariestad-|Molndal-|Skara-|Stenungsund-|Tjorn-|Tomelilla-|Toreboda-|Vara-|Lidingo-|Lomma-|Heby-|KB-|NV-|InvasiveSpecies-|SwedishPolls-|Lansstyrelserna-|https?://",
            )
        with gzip.open(root / "Data/semantics.json.gz") as f:
            metadata = json.load(f)
        groups = [g["field"] for t in metadata["topics"] for g in t["groups"]]
        concepts = json.loads(names[-1].read_text())
        keys = {concept["key"] for concept in concepts}
        self.assertEqual(len(keys), len(concepts))
        for concept in concepts:
            self.assertTrue(keys.issuperset(concept["related"]), concept["key"])

        self.assertCountEqual([k for c in concepts for k in c["measures"]], groups)
        self.assertEqual(len(set(groups)), len(groups))
        self.assertSetEqual(
            {t["field"] for t in metadata["topics"]}, {c["owner"] for c in concepts}
        )

        # A published margin must be selectable beside its estimate with the
        # same categories. Some estimates have no published uncertainty.
        for topic in metadata["topics"]:
            self.assert_survey_pairs(topic["groups"], concepts)

    def test_settlement_comparisons_select_places_without_an_age_filter(self):
        bindings = json.loads(
            (root / "tools/bindings/classifications.json").read_text()
        )
        surveys = {
            field: group
            for field, group in bindings.items()
            if field.endswith("BySettlement")
        }
        self.assertIn("weeklyDiscomfortBySettlement", surveys)
        # Housing surveys publish a separate settlement axis for each
        # classification. Keep its edition distinct from observation year.
        housing_editions = {"TAB2457": "2005", "TAB2458": "2011", "TAB2108": "2017"}
        housing = surveys["housingConditionsBySettlement"]
        self.assertCountEqual(housing["sources"], housing_editions)
        for field, group in surveys.items():
            with self.subTest(field=field):
                dimensions = group["dimensions"]
                self.assertIn("Settlement", dimensions)
                self.assertNotIn("Age", dimensions)
                for source, axes in group["sources"].items():
                    settlement = axes[dimensions.index("Settlement")]
                    self.assertNotIn("=Age", axes)
                    if field == "housingConditionsBySettlement":
                        edition = housing_editions[source]
                        self.assertEqual(settlement, "Kommungr" + edition)
                        self.assertEqual(
                            axes[dimensions.index("Classification")], "=" + edition
                        )
                    else:
                        self.assertEqual(settlement, "Region")

    def assert_survey_pairs(self, groups, concepts):
        measures = {group["field"]: group for group in groups}
        owners = {field: c["key"] for c in concepts for field in c["measures"]}
        for name, margin in measures.items():
            if not name.endswith("Margins"):
                continue
            field = name.removesuffix("Margins")
            estimate = measures[field]
            self.assertEqual(owners[name], owners[field])
            self.assertEqual(margin["dimensions"], estimate["dimensions"])
            choices = {tuple(row["values"]) for row in estimate["items"]}
            for row in margin["items"]:
                self.assertIn(tuple(row["values"]), choices, name)
                self.assertEqual(row["unit"], "percentage points")

    def test_classified_inputs_have_one_group_and_a_licensed_portal_dataset(self):
        release = next(packages.read_panel(root / "Data/national.json.gz"))
        with gzip.open(root / "Data/semantics.json.gz") as f:
            metadata = json.load(f)
        records = {r["uri"]: r for r in release["records"]}
        sources = {s["id"]: s for s in release["sources"]}
        groups = {g["field"]: g for t in metadata["topics"] for g in t["groups"]}
        linked = set()
        archives = set()
        for field, spec in semantics.MAPPINGS.items():
            group = groups[field]
            self.assertEqual(group["dimensions"], spec["dimensions"])
            self.assertCountEqual(group["inputs"], spec["sources"])
            for key in group["inputs"]:
                source = sources[key]
                record = records[source["portalUri"]]
                self.assertEqual(record["kind"], "DATASET")
                by = source["provider"] in (
                    "Anslutna",
                    "Ulricehamn",
                    "RegionSkane",
                    "OpenKnowledge",
                    "Helsingborg",
                    "Landskrona",
                    "SMHI",
                    "Snusjakten",
                    "Kolada",
                    "FK",
                    "Boverket",
                    "Svk",
                    "PTS",
                    "SHARK",
                    "HydroObs",
                    "OceanObs",
                    "SVA",
                    "Vardbetyg",
                    "Barnsakert",
                    "MPA",
                    "MYH",
                    "FoodAgency",
                )
                self.assertEqual(source["licence"], "CC BY 4.0" if by else "CC0 1.0")
                licence = "licenses/by/4.0/" if by else "publicdomain/zero/"
                self.assertTrue(any(licence in link for link in record["licences"]))
                if by:
                    self.assertEqual(source["publisher"], record["publisher"])
                    self.assertIn(
                        "creativecommons.org/licenses/by/4.0/",
                        " ".join(source["notes"]),
                    )
                # One measurement parameter can serve several station archives.
                if source["provider"] in ("SMHI", "HydroObs", "OceanObs"):
                    self.assertNotIn(source["url"], archives)
                    archives.add(source["url"])
                else:
                    self.assertNotIn(record["uri"], linked)
                linked.add(record["uri"])
        self.assertEqual(len(linked), 10973)
        named = set(metadata["bindings"]["named"].values())
        self.assertTrue(
            all(h["id"] in named for t in metadata["topics"] for h in t["headlines"])
        )

    def test_equivalent_input_and_new_category_do_not_generate_sdl(self):
        with tempfile.TemporaryDirectory() as tmp:
            sandbox = Path(tmp)
            shutil.copytree(
                root / "tools",
                sandbox / "tools",
                ignore=shutil.ignore_patterns("__pycache__"),
            )
            (sandbox / "Data").mkdir()
            (sandbox / "schema.graphql").write_bytes(
                (root / "schema.graphql").read_bytes()
            )
            # Exercise every classification without copying millions of unrelated
            # annual observations into the semantic compiler's sandbox.
            panel = packages.read_panel(root / "Data/national.json.gz")
            release = next(panel)
            release["series"] = []
            for row in panel:
                row["points"] = ()
                row.pop("locations", None)
                release["series"].append(row)
            primary = next(
                s for s in release["series"] if s["id"] == "TAB1010:Vind:EN0105A4"
            )
            extra = dict(primary, id="test-independent", sourceId="extra")
            release["series"].append(extra)
            release["sources"].append(
                dict(
                    next(s for s in release["sources"] if s["id"] == "TAB1010"),
                    id="extra",
                    publisher="Independent test publisher",
                )
            )
            rule = dict(
                target="energy.windPower",
                unit="GWh",
                basis="Sweden, annual net wind generation",
                origin="national",
                alternatives=[
                    dict(
                        series=extra["id"],
                        origin="independent",
                        preferred=False,
                        policy="public-observed",
                    )
                ],
            )
            bindings = sandbox / "tools/bindings/evidence.json"
            bindings.write_text(json.dumps(json.loads(bindings.read_text()) + [rule]))
            # A new occupation label is data, never an enum member.
            pay = next(
                s
                for s in release["series"]
                if s["sourceId"] == "TAB4271" and s["id"].split(":")[1] != "0000"
            )
            added = json.loads(json.dumps(pay))
            added["id"] = "test-category"
            axis = next(
                a for a in added["axes"] if a["code"] == pay["id"].split(":")[1]
            )
            axis.update(code="test", label="Test occupation")
            release["series"].append(added)
            with gzip.open(
                sandbox / "Data/national.json.gz", "wt", compresslevel=1
            ) as f:
                rows = release.pop("series")
                f.write(json.dumps(release)[:-1] + ',"series":[')
                for index, row in enumerate(rows):
                    if index:
                        f.write(",")
                    f.write(json.dumps(row, ensure_ascii=False, separators=(",", ":")))
                f.write("]}")
                del rows
            # Release the full panel before the compiler loads its own copy.
            del release
            subprocess.run(
                [sys.executable, "tools/semantics.py"], cwd=sandbox, check=True
            )
            self.assertEqual(
                (sandbox / "schema.graphql").read_bytes(),
                (root / "schema.graphql").read_bytes(),
            )
            with gzip.open(sandbox / "Data/semantics.json.gz") as f:
                metadata = json.load(f)
            self.assertIn(rule, metadata["evidence"])
            self.assertNotIn("Test occupation", json.dumps(metadata["bindings"]))
            self.assertIn("Test occupation", json.dumps(metadata["topics"]))

    def test_unknown_policy_and_incompatible_unit_are_blocked(self):
        release = dict(
            sources=[
                dict(id="x", publisher="agency"),
                dict(id="y", publisher="agency"),
            ],
            series=[
                dict(id="1", sourceId="x", unit="GWh"),
                dict(id="2", sourceId="y", unit="MW"),
            ],
        )
        item = dict(
            series="2", origin="second", preferred=False, policy="public-observed"
        )
        rules = [
            dict(
                target="electricity",
                unit="GWh",
                basis="net, Sweden",
                origin="first",
                alternatives=[item],
            )
        ]
        with self.assertRaisesRegex(ValueError, "unit"):
            semantics.review_evidence(rules, release, {"x"}, {"electricity": "1"})
        item["policy"] = "unreviewed"
        with self.assertRaisesRegex(ValueError, "Unapproved"):
            semantics.review_evidence(rules, release, {"x"}, {"electricity": "1"})


if __name__ == "__main__":
    unittest.main()
