"""Protect survey denominators and missing statistics in the CSV export."""

import unittest

import export


def survey_item(identity, statistic, age):
    return dict(
        id=identity,
        unit="responses" if statistic == "Responses" else "%",
        values=["Yes", age, "All", statistic],
    )


def publication(value):
    return dict(sourceId="Survey", points=[dict(year=2023, value=value)])


class EnvironmentalSurvey(unittest.TestCase):
    def test_intervals_follow_the_statistic_label_when_sex_is_last(self):
        group = dict(
            field="workplaceNoise",
            dimensions=["Breakdown", "Group", "Statistic", "Sex"],
            items=[
                dict(id="women", values=["Age", "All", "Share", "Women"], unit="%"),
                dict(
                    id="men",
                    values=["Age", "All", "Responses", "Men"],
                    unit="responses",
                ),
            ],
        )
        topics = [dict(field="work", groups=[group])]
        series = {"women": publication(20), "men": publication(320)}
        men, women = export.survey_intervals(topics, series)
        self.assertEqual(men["responses"], 320)
        self.assertNotIn("estimate_pct", men)
        self.assertEqual(women["estimate_pct"], 20)
        self.assertNotIn("responses", women)

    def test_partial_estimates_never_borrow_counts_from_another_population(self):
        group = dict(
            dimensions=["Response", "Age", "Sex", "Statistic"],
            items=[
                survey_item("all", "Share", "All"),
                survey_item("count", "Responses", "All"),
                survey_item("younger", "Share", "18–29 years"),
                survey_item("missing", "Responses", "18–29 years"),
            ],
        )
        series = {
            "all": publication(87.2),
            "count": publication(312),
            "younger": publication(0),
            "missing": publication(None),
        }

        rows = export.survey_responses("access", group, series)
        by_age = {row["age"]: row for row in rows}
        self.assertEqual(by_age["All"]["estimate_pct"], 87.2)
        self.assertEqual(by_age["All"]["responses"], 312)
        self.assertEqual(by_age["18–29 years"]["estimate_pct"], 0)
        self.assertNotIn("responses", by_age["18–29 years"])

    def test_conflicting_estimates_cannot_overwrite_one_another(self):
        group = dict(
            dimensions=["Response", "Age", "Sex", "Statistic"],
            items=[survey_item(identity, "Share", "All") for identity in ("a", "b")],
        )
        series = {"a": publication(42), "b": publication(12)}
        with self.assertRaisesRegex(ValueError, "Ambiguous Share"):
            list(export.survey_responses("access", group, series))


if __name__ == "__main__":
    unittest.main()
