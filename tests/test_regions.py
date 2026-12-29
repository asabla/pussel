"""Keep projection targets and map vintages distinct from observation dates."""

import json
import unittest

from annual_regions import county_bounds, population_projection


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


if __name__ == "__main__":
    unittest.main()
