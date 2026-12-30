"""Protect the publication boundaries used for comparisons across places."""

import json
import unittest
from datetime import date

import annual
import registers
import work_registers


class WorkRegisters(unittest.TestCase):
    def setUp(self):
        self.network = {
            "metadata": {
                "constraints": {"max_distance_km": 150, "min_commuters": 10},
                "generated_at": "2026-02-02",
            },
            "data": {
                "a": {
                    "preferred_label": "A",
                    "destinations": [
                        {"id": "b", "preferred_label": "B", "commuters": 10}
                    ],
                },
                "b": {"preferred_label": "B", "destinations": []},
            },
        }

    def test_published_direction_does_not_imply_a_reverse_count(self):
        published, unit, rows = work_registers.publication(
            json.dumps(self.network), date(2026, 12, 29), "routes"
        )
        self.assertEqual(published, date(2026, 2, 2))
        self.assertEqual(unit, "commuters")
        self.assertEqual(list(rows), [({"Origin": "A", "Destination": "B"}, 10)])

    def test_invalid_or_repeated_destinations_cannot_inflate_traffic(self):
        destinations = self.network["data"]["a"]["destinations"]
        for change in (dict(commuters=9), dict(id="c"), dict(preferred_label="A")):
            with self.subTest(change=change), self.assertRaises(ValueError):
                destinations[0] = dict(
                    {"id": "b", "preferred_label": "B", "commuters": 10}, **change
                )
                list(work_registers.commuting(self.network))
        destinations[0]["preferred_label"] = "B"
        destinations.append(destinations[0])
        with self.assertRaises(ValueError):
            list(work_registers.commuting(self.network))

    def test_changed_thresholds_require_a_new_interpretation(self):
        self.network["metadata"]["constraints"]["min_commuters"] = 20
        with self.assertRaisesRegex(ValueError, "thresholds"):
            list(work_registers.commuting(self.network))

    def test_profiles_sharing_an_occupation_must_agree_on_the_national_assessment(self):
        def profile(forecast):
            country = dict(
                region=dict(national_code="00"),
                recruitment_situation="brist",
                forecast=forecast,
            )
            regional = dict(country, region=dict(national_code="01"), forecast="minska")
            return dict(
                analysis_occupations=[dict(id="one", analyses=[regional, country])]
            )

        data = {"first": profile("öka"), "second": profile("öka")}
        self.assertEqual(
            list(work_registers.occupation_outlook(dict(data=data))),
            [({"Recruitment": "Shortage", "Demand": "Rising"}, 1)],
        )
        data["second"] = profile("minska")
        with self.assertRaisesRegex(ValueError, "Conflicting"):
            list(work_registers.occupation_outlook(dict(data=data)))


class Places(unittest.TestCase):
    def test_settlement_comparisons_reject_a_country_total_or_relabelled_group(self):
        labels = {
            "31": "Storstäder och storstadsnära kommuner",
            "32": "Större städer och kommuner nära större stad",
            "33": "Mindre städer/tätorter och landsbygdskommuner",
        }
        plan = dict(provider="FOHM", settlementGroups=True)
        cats = dict(Region=dict(label=labels))
        annual.validate_scope("survey", plan, dict(Region=list(labels)), cats)
        with self.assertRaisesRegex(ValueError, "settlement"):
            annual.validate_scope("survey", plan, dict(Region=["00"]), cats)
        labels["31"] = "Riket"
        with self.assertRaisesRegex(ValueError, "settlement"):
            annual.validate_scope("survey", plan, dict(Region=list(labels)), cats)

    def test_geojson_points_use_longitude_first(self):
        geometry = dict(type="Point", coordinates=[15.5, 56.1])
        feature = dict(type="Feature", properties=dict(name="Pump"), geometry=geometry)
        collection = dict(type="FeatureCollection", features=[feature])
        layout = dict(format="geojson")
        (row,) = registers.map_rows(json.dumps(collection), layout)
        self.assertEqual(row, dict(name="Pump", longitude=15.5, latitude=56.1))
        geometry["type"] = "LineString"
        with self.assertRaisesRegex(ValueError, "point"):
            list(registers.map_rows(json.dumps(collection), layout))

    def test_each_public_jetty_requires_exactly_one_point(self):
        point = [18.16, 59.34]
        geometry = dict(type="MultiPoint", coordinates=[point])
        feature = dict(type="Feature", properties=dict(id=1), geometry=geometry)
        collection = dict(type="FeatureCollection", features=[feature])
        layout = dict(format="geojson", singlePointCollection=True)
        (row,) = registers.map_rows(json.dumps(collection), layout)
        self.assertEqual(row, dict(id=1, longitude=18.16, latitude=59.34))
        for coordinates in [[], [point, point]]:
            geometry["coordinates"] = coordinates
            with self.assertRaisesRegex(ValueError, "one point"):
                list(registers.map_rows(json.dumps(collection), layout))

    def test_decimal_comma_is_local_to_the_declared_feed(self):
        raw = b"name;lat;lon\nPier;58,012;11,456\n"
        layout = dict(
            format="csv",
            delimiter=";",
            name="name",
            latitude="lat",
            longitude="lon",
            area="Coast",
            feature="Bathing sites",
        )
        with self.assertRaises(ValueError):
            list(registers.mapped_locations("sites", raw, date(2026, 12, 30), layout))
        layout["decimalComma"] = True
        (series,) = registers.mapped_locations("sites", raw, date(2026, 12, 30), layout)
        (site,) = series["locations"]
        self.assertEqual((site["latitude"], site["longitude"]), (58.012, 11.456))

    def test_legacy_bathing_file_preserves_accents_and_declared_coordinate_order(self):
        raw = "name;east;north\n;;\nSjö;60.64;17.474\n".encode("latin-1")
        layout = dict(
            format="csv",
            delimiter=";",
            encoding="latin-1",
            name="name",
            latitude="east",
            longitude="north",
            area="Coast",
            feature="Bathing sites",
        )
        (series,) = registers.mapped_locations("sites", raw, date(2026, 12, 29), layout)
        (site,) = series["locations"]
        self.assertEqual(site["name"], "Sjö")
        self.assertEqual((site["latitude"], site["longitude"]), (60.64, 17.474))


if __name__ == "__main__":
    unittest.main()
