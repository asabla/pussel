"""Protect units, food identity and the distinction between zero and missing."""

import json
import unittest

import food


class FoodComposition(unittest.TestCase):
    def setUp(self):
        self.layout = {"foods": {"1": "Oats"}}
        self.rows = [
            dict(
                namn=code,
                euroFIRkod=code,
                enhet=unit,
                viktGram=100,
                matrisenhetkod="W",
                varde=value,
                vardetypkod=kind,
            )
            for code, unit, value, kind in [
                ("ENERC", "kJ", 400, "BE"),
                ("ENERC", "kcal", 96, "BE"),
                ("PROT", "g", 10, "MN"),
                ("FAT", "g", 0, "LZ"),
                ("VITC", "mg", 0, "BL"),
                ("FE", "mg", 0, "BQ"),
                ("CA", "mg", None, "BE"),
                ("NA", "mg", 0, None),
            ]
        ]

    def readings(self):
        raw = json.dumps([dict(food=dict(nummer=1, namn="Oats"), nutrients=self.rows)])
        return list(food.observations(raw, self.layout))

    def test_only_documented_values_per_edible_portion(self):
        self.assertEqual(
            self.readings(),
            [
                ("Oats", "ENERC", "kcal", 96),
                ("Oats", "PROT", "g", 10),
                ("Oats", "FAT", "g", 0),
            ],
        )

    def test_duplicates_and_unit_changes_stop_the_import(self):
        self.rows.append(self.rows[2])
        with self.assertRaises(ValueError):
            self.readings()
        self.rows.pop()
        self.rows[2]["matrisenhetkod"] = "T"
        with self.assertRaises(ValueError):
            self.readings()

    def test_reassigned_id_stops_collection(self):
        page = dict(
            _meta=dict(offset=0, totalRecords=1),
            livsmedel=[dict(nummer=1, namn="Rice")],
        )
        with self.assertRaisesRegex(ValueError, "identity"):
            food.collect(self.layout, lambda _: json.dumps(page))


if __name__ == "__main__":
    unittest.main()
