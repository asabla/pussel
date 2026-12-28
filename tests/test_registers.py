"""Protect the reporting unit and reference date of each series."""

import json
import unittest
from datetime import date

import annual
import registers

CAPTURED = date(2026, 12, 28)


def ride_table(counties):
    rows = ["Statistik", ",".join(registers.RIDE_COLUMNS)]
    rows.extend(f"Area {area},,10,5,20,7,100,10" for area in counties)
    rows.append("Area 1,Town,4,3,7,5,60,15")
    return "\n".join(rows).encode()


def station(area):
    return dict(
        municipalityCode=area, id="42", name="Station", longitude=15, latitude=60
    )


def network(*sites):
    raw = json.dumps(sites).encode()
    return next(registers.recycling("sites", raw, CAPTURED))


def listings(*rows):
    raw = "\n".join(["url,date,format,mg_per_pouch", *rows]).encode()
    return list(registers.pouches("contents", raw, CAPTURED))


class RegisterTests(unittest.TestCase):
    def test_counties_exclude_constituent_rows_and_keep_requests_separate(self):
        rows = list(registers.rides("rides", ride_table(range(21)), CAPTURED))
        self.assertEqual(len(rows), 126)
        self.assertEqual(rows[0]["points"], [dict(year=2026, value=10)])
        self.assertEqual(rows[1]["points"], [dict(year=2026, value=5)])

    def test_counties_must_be_complete_and_unique(self):
        for counties in (range(20), [*range(21), 1]):
            with self.assertRaises(ValueError):
                registers.county_totals(ride_table(counties))

    def test_station_number_is_unique_only_within_a_local_register(self):
        row = network(station("0126"), station("0180"))
        self.assertEqual([s["id"] for s in row["locations"]], ["0126:42", "0180:42"])
        self.assertEqual(row["snapshot"], "2026-12-28")
        with self.assertRaises(ValueError):
            network(station("0126"), station("0126"))

    def test_swapped_coordinates_are_rejected(self):
        with self.assertRaises(ValueError):
            network(station("0126") | dict(longitude=60, latitude=15))

    def test_zero_content_counts_towards_the_median_across_formats(self):
        rows = listings("a,2026-10-12,,0", "b,2026-12-28,Mini,10")
        self.assertEqual(rows[0]["points"], [dict(year=2026, value=2)])
        self.assertEqual(rows[1]["points"], [dict(year=2026, value=5)])
        self.assertEqual(rows[1]["unit"], "mg/pouch")

    def test_invalid_listings_cannot_shift_the_median(self):
        valid = "a,2026-12-28,Mini,10"
        for row in (valid, "b,2026-12-29,,1", "b,2026-12-28,,", "b,2026-12-28,,nan"):
            with self.subTest(row=row), self.assertRaises(ValueError):
                listings(valid, row)

    def test_reference_year_requires_the_expected_window(self):
        for period, valid, invalid in (
            ("crop", "2024/2025", "2023/2025"),
            ("fourYear", "2022-2025", "2023-2025"),
        ):
            self.assertEqual(annual.period_end(period, valid, valid), 2025)
            with self.assertRaises(ValueError):
                annual.period_end(period, invalid, invalid)


if __name__ == "__main__":
    unittest.main()
