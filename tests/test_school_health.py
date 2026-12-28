"""Preserve the survey population when aligning school health statistics."""

import unittest

import export


class SchoolHealth(unittest.TestCase):
    def test_totals_do_not_cross_breakdowns_or_weight_categories(self):
        group = dict(
            field="pupilWeight",
            dimensions=["Category", "Breakdown", "Group", "Sex", "Statistic"],
            items=[],
        )
        series = {}
        for category, breakdown, statistic, value in [
            ("Overweight", "Age", "Share", 14),
            ("Overweight", "Age", "Responses", 112),
            ("Obesity", "Age", "Share", 0),
            ("Overweight", "Birthplace", "Share", 12),
        ]:
            key = len(series)
            series[key] = dict(
                sourceId=breakdown, points=[dict(year=2022, value=value)]
            )
            group["items"].append(
                dict(
                    id=key,
                    values=[category, breakdown, "All", "All", statistic],
                    unit="responses" if statistic == "Responses" else "%",
                )
            )

        topics = [dict(field="schoolLife", groups=[group])]
        rows = {
            (row["category"], row["breakdown"]): row
            for row in export.school_health(topics, series)
        }
        self.assertEqual(rows["Overweight", "Age"]["responses"], 112)
        self.assertEqual(rows["Obesity", "Age"]["estimate_pct"], 0)
        self.assertNotIn("responses", rows["Obesity", "Age"])
        self.assertNotIn("responses", rows["Overweight", "Birthplace"])


if __name__ == "__main__":
    unittest.main()
