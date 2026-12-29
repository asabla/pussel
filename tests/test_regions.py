"""Keep projection targets and map vintages distinct from observation dates."""

import json
import unittest
from datetime import date
from urllib.request import Request

import registers
import release
from annual_regions import county_bounds, population_projection, waste_services


class RegionalPopulation(unittest.TestCase):
    layout = {
        "areas": ["01", "02"],
        "years": ["2025", "2035"],
        "baseYear": 2025,
        "ages": ["90+"],
        "sexes": {"Kvinnor": "Women"},
        "edition": "A",
    }
    header = "År,Åldersgrupp_klartext,Kön_klartext,Kommunkod,Aktualitet,Folkmängd"
    components = [
        "2025,90+,Kvinnor,01,A,12",
        "2025,90+,Kvinnor,02,A,11",
        "2035,90+,Kvinnor,01,A,15.4",
        "2035,90+,Kvinnor,02,A,16.3",
    ]

    def project(self, components):
        raw = "\n".join([self.header, *components]).encode("utf-8-sig")
        return list(population_projection(raw, self.layout))

    def test_totals_preserve_fractions_and_identify_target_year(self):
        baseline, projected = self.project(self.components)
        self.assertEqual(baseline[1:], ("persons", 2025, 23, None))
        self.assertEqual(projected[1:], ("persons", 2025, 31.7, None))
        self.assertEqual(projected[0][0], ("Target", "2035", "2035"))

    def test_partial_or_missing_target_cannot_be_a_regional_total(self):
        for removed in (1, 2):
            with self.assertRaisesRegex(ValueError, "Incomplete"):
                self.project(self.components[:-removed])

    def test_duplicate_cannot_replace_missing_area(self):
        with self.assertRaisesRegex(ValueError, "Duplicate"):
            self.project([*self.components[:-1], self.components[-2]])

    def test_rejects_mixed_editions_and_invalid_values(self):
        for invalid in ("B,14", "A,NaN", "A,-1"):
            with self.assertRaises(ValueError):
                self.project([*self.components[:-1], f"2035,90+,Kvinnor,02,{invalid}"])


class CountyLimits(unittest.TestCase):
    layout = {"counties": ["Skåne"], "updated": "2014-09-16"}
    mainland = [[13, 55], [14, 56], [13, 56], [13, 55]]
    island = [[12, 55], [13, 55], [12, 56], [12, 55]]

    def bounds(self, rings, updated="2014-09-16"):
        feature = {
            "properties": {"name": "Skåne", "updated_at": updated},
            "geometry": {"type": "MultiPolygon", "coordinates": [[r] for r in rings]},
        }
        raw = json.dumps({"type": "FeatureCollection", "features": [feature]})
        return list(county_bounds(raw, self.layout))

    def test_islands_contribute_to_county_extent(self):
        cells = self.bounds([self.mainland, self.island])
        limits = {axes[1][1]: value for axes, _, _, value, _ in cells}
        self.assertEqual(limits, {"West": 12, "East": 14, "South": 55, "North": 56})

    def test_rejects_unclosed_boundaries_and_transposed_coordinates(self):
        for invalid in (self.mainland[:-1], [p[::-1] for p in self.mainland]):
            with self.assertRaises(ValueError):
                self.bounds([invalid])

    def test_rejects_unexpected_vintage(self):
        with self.assertRaisesRegex(ValueError, "vintage"):
            self.bounds([self.mainland], "2025-01-01")


class WasteServices(unittest.TestCase):
    layout = {
        "columns": ["Kommun", "År", "Material", "Andel"],
        "areas": ["Umeå"],
        "indicators": {"Mat": "Food"},
        "unit": "percent",
    }

    def cells(self, *rows):
        csv = "\n".join(["Kommun;År;Material;Andel", *rows])
        return list(waste_services(csv.encode("utf-8-sig"), self.layout))

    def test_blank_shares_remain_missing_and_zero_survives(self):
        (cell,) = self.cells("Umeå;2021;Mat;", "Umeå;2022;Mat;0")
        self.assertEqual(
            cell[0], (("Area", "Umeå", "Umeå"), ("Indicator", "Food", "Food"))
        )
        self.assertEqual(cell[1:], ("percent", 2022, 0, None))

    def test_rejects_unknown_area_and_invalid_shares(self):
        for row in ("Other;2021;Mat;2", "Umeå;2021;Mat;101", "Umeå;2021;Mat;-1"):
            with self.assertRaises(ValueError):
                self.cells(row)


class TransitMap(unittest.TestCase):
    def services(self, *entries):
        features = [
            {
                "properties": {
                    "service_id": key,
                    "service_type": "Bus",
                    "direction": direction,
                    "date_processed": day,
                }
            }
            for key, direction, day in entries
        ]
        layer = dict(type="FeatureCollection", boundary="Malmö stad", features=features)
        return list(
            registers.transit_services("map", json.dumps(layer), date(2026, 12, 29))
        )

    def test_directional_counts_keep_the_map_date(self):
        (row,) = self.services(("a", 0, "2026-12-28"), ("b", 1, "2026-12-28"))
        self.assertEqual(row["points"], [dict(year=2026, value=2)])
        self.assertEqual(row["snapshot"], "2026-12-28")

    def test_duplicate_services_and_mixed_dates_are_rejected(self):
        for second in (("a", 0, "2026-12-28"), ("b", 1, "2026-12-27")):
            with self.assertRaises(ValueError):
                self.services(("a", 0, "2026-12-28"), second)

    def test_transit_redirect_requires_the_expected_host_and_resource(self):
        resource = "cffa4c12-4fda-4b63-babc-5892d3c57b9b"
        request = Request(
            f"https://opendata-api.malmo.se/resource/{resource}/download/malmolinjer.geojson"
        )
        target = f"https://83025b28472d6aa2bf5ae59f3724aa78.eu.r2.cloudflarestorage.com/ckan-city-of-malmo-prod/resources/{resource}/malmolinjer.geojson"
        request.set_proxy("proxy.example:8080", "https")
        redirect = release.FixedHost().redirect_request
        self.assertIsNotNone(
            redirect(request, None, 302, "", {}, target + "?expires=1")
        )
        for url in (
            target.replace("https:", "http:"),
            target + ".old",
            target.replace(".com/", ".com.example/"),
        ):
            self.assertIsNone(redirect(request, None, 302, "", {}, url))


if __name__ == "__main__":
    unittest.main()
