"""Keep reviewed annual surveys separate from partial calendar years."""

import json
import unittest

import annual


def survey_rows(periods, values, *, key="employment", **options):
    def category(labels):
        codes = {label: index for index, label in enumerate(labels)}
        return {"category": {"index": codes, "label": {code: code for code in codes}}}

    time = "År" if options.get("period") == "fourYear" else "Tid"
    dimensions = {"ContentsCode": category(["estimate"]), time: category(periods)}
    table = {
        "class": "dataset",
        "source": "Survey",
        "label": "Employment",
        "id": list(dimensions),
        "dimension": dimensions,
        "size": [1, len(periods)],
        "value": values,
    }
    plan = {
        "provider": "FOHM" if time == "År" else "SCB",
        "publisher": "Survey",
        "dimensions": list(dimensions),
        "measureUnits": {"estimate": "percent"},
        **options,
    }
    return list(annual.jsonstat(key, plan, json.dumps(table), {}))


class SurveyWindow(unittest.TestCase):
    def test_single_year_table_rejects_mixed_historical_windows(self):
        self.assertEqual(
            annual.period_end("singleYearInterval", "1950-1950", "1950-1950"), 1950
        )
        for interval in ["1871-1875", "1886-1990"]:
            with self.subTest(interval=interval):
                with self.assertRaisesRegex(ValueError, "single reporting year"):
                    annual.period_end("singleYearInterval", interval, interval)

    def test_rolling_private_pay_snapshots_require_the_reviewed_month(self):
        for key in ["TAB4709", "TAB4710"]:
            with self.subTest(key=key):
                options = dict(key=key, period="monthly", throughYear=2026)
                rows = survey_rows(["2026M10"], [4], **options)
                self.assertEqual(rows[0]["points"][0]["year"], 2026)
                with self.assertRaisesRegex(ValueError, "publication window"):
                    survey_rows(["2026M11"], [5], **options)

    def test_income_follow_up_uses_the_last_year(self):
        for period, interval in [
            ("annualTransition", "2023/2024"),
            ("incomeTransition", "2019/2024"),
            ("incomeRetention", "2019-2024"),
        ]:
            with self.subTest(period=period):
                self.assertEqual(annual.period_end(period, interval, interval), 2024)

    def test_mismatched_income_intervals_cannot_change_the_cohort(self):
        for period, code, label in [
            ("annualTransition", "2019/2024", "2019/2024"),
            ("incomeTransition", "2019/2023", "2019/2023"),
            ("incomeTransition", "2019/2024", "2018/2023"),
            ("incomeRetention", "2019/2024", "2019/2024"),
        ]:
            with self.subTest(period=period, code=code):
                with self.assertRaises(ValueError):
                    annual.period_end(period, code, label)

    def test_early_testing_labels_only_apply_to_weeks_eight_to_thirty_nine(self):
        def columns(labels):
            return annual.time_columns(
                "FOHM-zPCRtestVhist",
                {"provider": "FOHM", "period": "weekly"},
                "Vecka",
                list(labels),
                {"Vecka": {"label": labels}},
            )

        self.assertEqual(
            columns({"2020W08": "V 8", "2020W39": "V 39"}),
            {"08": [(0, 2020)], "39": [(1, 2020)]},
        )
        for code, label in [
            ("2020W07", "V 7"),
            ("2020W40", "V 40"),
            ("2021W08", "V 8"),
            ("2020W08", "V 9"),
        ]:
            with self.subTest(code=code, label=label):
                with self.assertRaisesRegex(ValueError, "invalid weekly period"):
                    columns({code: label})

    def test_existing_releases_keep_their_cutoff(self):
        (row,) = survey_rows(["2026", "2025"], [42, 37])
        self.assertEqual(row["points"], [dict(year=2025, value=37, flag=None)])

    def test_reviewed_year_keeps_zero_and_excludes_later_years(self):
        (row,) = survey_rows(["2027", "2026"], [42, 0], throughYear=2026)
        self.assertEqual(row["points"], [dict(year=2026, value=0, flag=None)])

    def test_overlapping_windows_have_only_one_point_per_survey(self):
        (row,) = survey_rows(
            ["2023-2026", "2021-2024"], [61, 58], period="fourYear", throughYear=2026
        )
        self.assertEqual(
            row["points"],
            [
                dict(year=2024, value=58, flag=None),
                dict(year=2026, value=61, flag=None),
            ],
        )

    def test_survey_approval_does_not_open_partial_calendar_years(self):
        for period, code in [("monthly", "2026M01"), ("quarterly", "2026K1")]:
            with self.subTest(period=period):
                with self.assertRaisesRegex(ValueError, "publication window"):
                    survey_rows([code], [7], period=period, throughYear=2026)

    def test_prices_trade_and_growth_keep_their_reviewed_periods(self):
        months = [f"2026M{month:02}" for month in range(1, 13)]
        quarters = ["2026K1", "2026K2", "2026K3", "2026K4"]
        for key, period, codes, count in [
            ("TAB6479", "monthly", months, 11),
            ("TAB6964", "monthly", months, 10),
            ("TAB6730", "quarterly", quarters, 3),
        ]:
            with self.subTest(key=key):
                options = dict(key=key, period=period, throughYear=2026)
                rows = survey_rows(codes[:count], [7] * count, **options)
                self.assertEqual(len(rows), count)
                with self.assertRaisesRegex(ValueError, "publication window"):
                    survey_rows(codes[: count + 1], [7] * (count + 1), **options)
                with self.assertRaisesRegex(ValueError, "publication window"):
                    survey_rows(codes[1 : count + 1], [7] * count, **options)

    def test_income_history_must_be_continuous_through_september(self):
        periods = [
            f"{year}M{month:02}"
            for year, last in [(2025, 12), (2026, 9)]
            for month in range(1, last + 1)
        ]
        for key in ("TAB6809", "TAB6811"):
            with self.subTest(key=key):
                options = dict(key=key, period="monthly", throughYear=2026)
                rows = survey_rows(periods, list(range(21)), **options)
                self.assertEqual(len(rows), 12)
                for changed in [
                    periods[1:],
                    periods + ["2026M10"],
                    periods[:6] + periods[7:],
                ]:
                    with self.assertRaisesRegex(ValueError, "publication window"):
                        survey_rows(changed, [1] * len(changed), **options)

    def test_job_search_duration_ends_in_november_without_gaps(self):
        months = [
            f"{year}M{month:02}" for year in range(2005, 2027) for month in range(1, 13)
        ]
        options = dict(key="TAB2907", period="monthly", throughYear=2026)
        reviewed = months[:-1]
        rows = survey_rows(reviewed, [1] * len(reviewed), **options)
        self.assertEqual(len(rows), 12)
        for changed in [months, reviewed[1:], reviewed[:12] + reviewed[13:]]:
            with self.assertRaisesRegex(ValueError, "publication window"):
                survey_rows(changed, [1] * len(changed), **options)

    def test_hours_require_the_reviewed_frequency_and_quarters(self):
        quarters = [
            f"{year}K{quarter}" for year in range(2001, 2027) for quarter in range(1, 5)
        ]
        reviewed = annual.reviewed_calendar_window
        self.assertTrue(reviewed("TAB6522", "quarterly", quarters[:-1]))
        self.assertFalse(reviewed("TAB6522", "quarterly", quarters))
        self.assertFalse(reviewed("TAB6509", "quarterly", quarters[:-1]))
        self.assertFalse(reviewed("TAB6522", "quarterly", quarters[1:-1]))

    def test_unreviewed_year_requires_a_new_decision(self):
        with self.assertRaisesRegex(ValueError, "publication window"):
            survey_rows(["2027"], [7], throughYear=2027)


if __name__ == "__main__":
    unittest.main()
