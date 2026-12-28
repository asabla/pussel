"""Protect coverage and identity in the annual library survey."""

import unittest

import annual_libraries


class LibrarySurvey(unittest.TestCase):
    layout = {
        "files": {"2025": {}},
        "types": {"folkbib": "Public libraries"},
        "measures": {
            "Besok01": ["Physical visits", "visits"],
            "Arsverke99": ["Library staff", "full-time equivalents"],
        },
    }
    header = dict(
        A="Bibliotek", B="Sigel", C="Bibliotekstyp", D="Besok01", E="Arsverke99"
    )

    def read(self, *rows):
        records = enumerate([self.header, *rows], start=1)
        return {
            (axes[1][1], axes[2][1]): value
            for axes, _, _, value, _ in annual_libraries.annual_totals(
                records, 2025, self.layout
            )
        }

    def test_a_repeated_measure_cannot_hide_a_missing_column(self):
        rows = enumerate([dict(self.header, E="Besok01")], start=1)
        with self.assertRaisesRegex(ValueError, "measure"):
            list(annual_libraries.readings(rows, self.layout))

    def test_a_zero_counts_as_a_response_and_blanks_do_not(self):
        results = self.read(
            dict(B="A", C="folkbib", D="0", E="1.25"),
            dict(B="B", C="folkbib", D="135", E=""),
            dict(B="C", C="folkbib", E="0.5"),
            dict(B="D", C="skolbib", D="700"),
        )
        self.assertEqual(results["Physical visits", "Reported total"], 135)
        self.assertEqual(results["Physical visits", "Reporting organisations"], 2)
        self.assertEqual(results["Library staff", "Reported total"], 1.75)
        self.assertEqual(results["Library staff", "Reporting organisations"], 2)

    def test_no_response_has_no_total(self):
        results = self.read(dict(B="A", C="folkbib", E="1"))
        self.assertNotIn(("Physical visits", "Reported total"), results)
        self.assertEqual(results["Physical visits", "Reporting organisations"], 0)

    def test_duplicate_library_stops_projection(self):
        row = dict(B="A", C="folkbib", D="1")
        with self.assertRaisesRegex(ValueError, "identifier"):
            self.read(row, row)

    def test_invalid_visit_counts_stop_projection(self):
        for amount in ("-1", "99.5", "99999999", "NaN"):
            with self.subTest(amount=amount), self.assertRaises(ValueError):
                self.read(dict(B="A", C="folkbib", D=amount))

    def test_export_must_belong_to_the_reviewed_year_and_dataset(self):
        part = dict(
            portalUri="https://data.kb.se/dataset/r5zw3frhp30w5zpx",
            url="https://bibstat.kb.se/export?sample_year=2025",
        )
        self.assertTrue(annual_libraries.report_link("2025", part))
        self.assertFalse(annual_libraries.report_link("2024", part))
        self.assertFalse(
            annual_libraries.report_link("2025", dict(part, portalUri="other"))
        )


if __name__ == "__main__":
    unittest.main()
