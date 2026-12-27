"""Protect national scope, reference periods and examination counts."""

import unittest

import annual_land


class InventoryTests(unittest.TestCase):
    def test_only_one_known_period_can_define_the_year(self):
        for period in annual_land.INVENTORY_PERIODS:
            self.assertEqual(annual_land.inventory_period(["Art", period]), period)

        for fields in (["År (Medel)"], ["År", "År (Treårsmedelvärde)"]):
            with self.assertRaises(ValueError):
                annual_land.inventory_period(fields)

    def test_a_county_cannot_stand_in_for_sweden(self):
        categories = {"Län": {"label": {"01": "Stockholm", "000": "Hela landet"}}}
        with self.assertRaisesRegex(ValueError, "national"):
            annual_land.inventory_notes({}, categories, {"Län": ["01"]}, "År")

        source = {"notes": []}
        annual_land.inventory_notes(source, categories, {"Län": ["000"]}, "År")
        self.assertIn("Annual estimates", source["method"])


class ExaminationTests(unittest.TestCase):
    header = b"SVA_ID;Species;Date_found;Source\n"
    layout = {
        "header": ["SVA_ID", "Species", "Date_found", "Source"],
        "encoding": "utf-8",
        "first": 2020,
        "last": 2025,
        "species": {"Phoca vitulina": "Harbour seal"},
        "origins": {"Stranded": "Stranded"},
    }

    def test_samples_are_counted_only_in_their_finding_year(self):
        raw = self.header + (
            b"a;Phoca vitulina;2019-12-31;Stranded\n"
            b"b;Phoca vitulina;;Stranded\n"
            b"c;Phoca vitulina;2020-01-01;Stranded\n"
            b"d;Phoca vitulina;2025-12-31;Stranded\n"
            b"e;Phoca vitulina;2026-01-01;Stranded\n"
        )
        cells = list(annual_land.marine_examinations(raw, self.layout))
        self.assertEqual(len(cells), 8)
        self.assertEqual({year for _, _, year, _, _ in cells}, {2020, 2025})
        self.assertTrue(all(value == 1 for _, _, _, value, _ in cells))

    def test_duplicate_and_missing_examination_ids_stop_the_import(self):
        record = b"a;Phoca vitulina;2025-12-31;Stranded\n"
        for rows in (record * 2, record[1:]):
            with self.assertRaisesRegex(ValueError, "identifier"):
                list(annual_land.marine_examinations(self.header + rows, self.layout))


if __name__ == "__main__":
    unittest.main()
