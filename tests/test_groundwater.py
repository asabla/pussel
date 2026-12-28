"""Keep changing site coverage and published measurement units visible."""

import unittest

import annual
import groundwater

NITRATE = dict(heading="Nitrate (mg/l)", unit="mg/L")


def worksheet(*sites):
    years = {str(year): str(year) for year in range(1996, 2022)}
    yield 1, {"A": "Groundwater"}
    yield 2, {"A": NITRATE["heading"]}
    yield 4, {"A": "ID", **years}
    yield from enumerate(sites, start=5)


class Groundwater(unittest.TestCase):
    def test_zero_counts_as_a_reading_and_blank_sites_leave_the_median(self):
        rows = worksheet(
            {"A": "9_1", "1996": "0", "1997": ""},
            {"A": "9_2", "1996": "2", "1997": "3"},
            {"A": "9_3", "1997": "10"},
            {"A": "9_4", "1997": "4"},
        )
        summaries = [
            (axes[1][1], year, unit, value)
            for axes, unit, year, value, _ in groundwater.observations(rows, NITRATE)
            if axes[0][1] == "Reporting sites"
        ]

        self.assertEqual(
            summaries,
            [
                ("Median", 1996, "mg/L", 1),
                ("Site count", 1996, "sites", 2),
                ("Median", 1997, "mg/L", 4),
                ("Site count", 1997, "sites", 3),
            ],
        )

    def test_duplicate_site_would_give_one_location_extra_weight(self):
        site = {"A": "9_1", "1996": "1"}
        with self.assertRaisesRegex(ValueError, "repeated"):
            list(groundwater.read_sites(worksheet(site, site), NITRATE))

    def test_wrong_indicator_cannot_inherit_the_expected_unit(self):
        with self.assertRaisesRegex(ValueError, "indicator or unit"):
            list(groundwater.read_sites(worksheet(), dict(heading="Chloride (mg/l)")))

    def test_missing_year_does_not_shift_later_readings(self):
        rows = list(worksheet())
        del rows[2][1]["1999"]
        with self.assertRaisesRegex(ValueError, "time axis"):
            list(groundwater.read_sites(rows, NITRATE))


class PublishedMetrics(unittest.TestCase):
    def test_reassigned_codes_cannot_exchange_shares_and_counts(self):
        metric = dict(
            axis="Mått",
            labels={"1": "Andel", "4": "Antal svar"},
            units={"1": "percent", "4": "responses"},
        )
        plan = dict(metric=metric)
        changed = {"Mått": {"label": {"4": "Andel", "1": "Antal svar"}}}
        with self.assertRaisesRegex(ValueError, "statistical measures"):
            annual.validate_scope("Survey", plan, {}, changed)


if __name__ == "__main__":
    unittest.main()
