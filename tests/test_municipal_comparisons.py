"""Reporting populations and statistics for municipal comparisons."""

import json
import unittest

import annual_services
import municipal_comparisons


def response(area, value, **attributes):
    point = dict(gender="T", value=value, status="", isdeleted=False)
    point.update(attributes)
    return dict(municipality=area, kpi="U09700", period=2025, values=[point])


class MunicipalComparisons(unittest.TestCase):
    def setUp(self):
        self.layout = dict(
            indicator="U09700",
            batch=["U09700", "U09701"],
            comparison="facilities",
            unit="facilities",
        )
        self.pages = [
            dict(count=0, values=[], next_url=None, previous_url=None)
            for _ in range(12)
        ]

    def readings(self, *rows):
        self.pages[0].update(count=len(rows), values=rows)
        return {
            axes[0][1]: (value, unit)
            for axes, unit, _, value, _ in annual_services.kolada(
                json.dumps(self.pages), self.layout
            )
        }

    def test_collection_covers_each_municipality_once(self):
        urls = []

        def fetch(url):
            urls.append(url)
            return json.dumps(self.pages[0])

        raw = municipal_comparisons.collect(self.layout, fetch)
        self.assertEqual(self.pages, json.loads(raw))
        areas = [url.rsplit("/", 1)[1].split(",") for url in urls]
        self.assertTrue(all(len(group) <= 25 for group in areas))
        codes = [area for group in areas for area in group]
        self.assertEqual(len(codes), 290)
        self.assertEqual(len(set(codes)), 290)
        self.assertNotIn("0000", codes)

    def test_only_valid_totals_contribute_including_zero(self):
        other = response("0114", 100)
        other["kpi"] = "U09701"
        values = self.readings(
            response("0114", 0),
            response("0115", 9),
            response("0115", 2, gender="K"),
            response("0117", 7, isdeleted=True),
            response("0120", 8, status="Missing"),
            response("0123", None),
            other,
        )
        self.assertEqual(values["reports"], (2, "municipalities"))
        self.assertEqual(values["median"], (4.5, "facilities"))
        self.assertEqual(values["total"], (9, "facilities"))

    def test_no_responses_do_not_imply_zero_provision(self):
        self.layout["comparison"] = "availability"
        self.assertEqual(self.readings(response("0114", None)), {})
        answers = self.readings(response("0114", 0), response("0115", 1))
        self.assertEqual(answers["yes"], (1, "municipalities"))
        self.assertEqual(answers["reports"], (2, "municipalities"))
        with self.assertRaisesRegex(ValueError, "yes or no"):
            self.readings(response("0114", 2))

    def test_rates_are_never_summed(self):
        self.layout.update(comparison="density", unit="facilities per 10000 residents")
        values = self.readings(response("0114", 1.2), response("0115", 3.8))
        self.assertEqual(values["median"], (2.5, self.layout["unit"]))
        self.assertNotIn("total", values)

    def test_duplicates_and_out_of_scope_geography_are_rejected(self):
        with self.assertRaisesRegex(ValueError, "Duplicate"):
            self.readings(response("0114", 2), response("0114", 2))
        with self.assertRaisesRegex(ValueError, "Unrequested"):
            self.readings(response("0000", 2))

    def test_truncated_batches_do_not_change_the_denominator_silently(self):
        self.pages[-1]["next_url"] = "more"
        with self.assertRaisesRegex(ValueError, "Incomplete"):
            self.readings(response("0114", 1))
        self.pages.pop()
        with self.assertRaises(ValueError):
            self.readings(response("0114", 1))


if __name__ == "__main__":
    unittest.main()
