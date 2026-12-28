"""Keep occupation links distinct from pay observations and job demand."""

import json
import unittest
from datetime import date

import export
import registers


def links(*skills):
    group = dict(
        id="jobs",
        type="ssyk-level-4",
        preferred_label="Teaching",
        related=list(skills),
    )
    raw = json.dumps(dict(data=dict(concepts=[group]))).encode()
    return list(registers.occupation_links("JobTech-skills", raw, date(2026, 12, 28)))


def salary(name, unit="SEK/month"):
    return dict(id="pay", values=["All", name, "All", "Monthly salary"], unit=unit)


def profiles(*salaries):
    groups = [
        dict(
            field="occupationLinks",
            items=[dict(id="links", values=["Teachers", "Skills"])],
        ),
        dict(field="payByOccupation", items=salaries),
    ]
    series = {
        "links": dict(points=[dict(year=2026, value=20)]),
        "pay": dict(points=[dict(year=2024, value=None), dict(year=2025, value=30000)]),
    }
    return list(export.occupation_profiles([dict(field="work", groups=groups)], series))


class OccupationTests(unittest.TestCase):
    def test_links_count_distinct_skills_within_an_occupation(self):
        rows = links(dict(id="a", type="skill"), dict(id="b", type="skill"))
        self.assertEqual(rows[0]["points"], [dict(year=2026, value=2)])
        self.assertEqual(rows[0]["unit"], "skills")

    def test_missing_duplicate_and_wrong_relation_types_fail(self):
        skill = dict(id="a", type="skill")
        for group in ([], [skill, skill], [dict(id="title", type="occupation-name")]):
            with self.subTest(group=group), self.assertRaises(ValueError):
                links(*group)

    def test_similar_occupations_do_not_inherit_pay(self):
        (row,) = profiles(salary("Preschool teachers"))
        self.assertEqual(row["skills"], 20)
        self.assertNotIn("payId", row)

    def test_pay_stays_in_the_survey_year_even_when_a_reading_is_suppressed(self):
        (row,) = profiles(salary("Teachers"))
        self.assertEqual(row["snapshotYear"], 2026)
        self.assertIsNone(row["monthlySEK2024"])
        self.assertEqual(row["monthlySEK2025"], 30000)
        self.assertNotIn("monthlySEK2026", row)

    def test_a_salary_requires_unique_evidence_and_monthly_units(self):
        with self.assertRaises(ValueError):
            profiles(salary("Teachers"), salary("Teachers"))
        with self.assertRaises(ValueError):
            profiles(salary("Teachers", "SEK/year"))


if __name__ == "__main__":
    unittest.main()
