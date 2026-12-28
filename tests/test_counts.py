"""Protect the reporting populations behind annual record counts."""

import json
import unittest

import annual_counts


def table(header, **options):
    return dict(header=header.split(","), encoding="utf-8", delimiter=",", **options)


class PartySupport(unittest.TestCase):
    header = "PublYearMonth,house,A,B"
    layout = table(header, houses=["East", "West"], parties={"A": "Alpha", "B": "Beta"})

    def read(self, rows):
        raw = f"{self.header}\n{rows}\n".encode()
        return {
            (tuple(code for _, code, _ in axes), year): value
            for axes, _, year, value, _ in annual_counts.party_support(raw, self.layout)
        }

    def test_each_party_has_its_own_denominator_and_each_report_counts_once(self):
        points = self.read(
            "2022-K2,East,0,NA\n2022-jun,East,15,NA\n2022-jun,West,25,30\n2023-jan,West,NA,31"
        )
        self.assertEqual(points[("all", "A", "mean"), 2022], 13.3333)
        self.assertEqual(points[("East", "A", "mean"), 2022], 7.5)
        self.assertEqual(points[("all", "A", "reports"), 2022], 3)
        self.assertEqual(points[("all", "B", "reports"), 2022], 1)
        self.assertEqual(points[("all", "B", "mean"), 2022], 30)
        self.assertNotIn((("East", "B", "mean"), 2022), points)
        self.assertNotIn((("all", "A", "mean"), 2023), points)

    def test_unreviewed_house_period_or_invalid_share_stops_projection(self):
        for row in (
            "2022-jan,all,1,2",
            "2022-jan,South,1,2",
            "2022-K5,East,1,2",
            "2022-jan,East,101,2",
            "2022-jan,East,NaN,2",
        ):
            with self.subTest(row=row), self.assertRaises(ValueError):
                self.read(row)


class CountyCases(unittest.TestCase):
    header = "lan,ar,Verksamhetsområde,inkomna"
    layout = table(
        header,
        areas={"Test": "Test"},
        stages={"inkomna": "Incoming"},
        years=[2019],
        counties=["AB", "C"],
    )

    def read(self, second):
        raw = f"{self.header}\nAB,2019,Test,12\n{second}\n".encode()
        return list(annual_counts.county_cases(raw, self.layout))

    def test_only_complete_partitions_produce_national_figures(self):
        self.assertEqual(self.read("C,2019,Test,3")[0][3], 15)
        for row in ("C,2019,Test,", "C,2018,Test,1", "AB,2019,Test,9", "D,2019,Test,1"):
            with self.subTest(row=row), self.assertRaises(ValueError):
                self.read(row)


class PrimaryCareSurvey(unittest.TestCase):
    header = "hsa_id,measurement_period,huvudman,invited,answered"
    layout = table(
        header,
        year=2025,
        operators={"privat": "Private"},
        measures={
            "clinics": ["Clinics", "clinics"],
            "invited": ["Invitations", "invitations"],
            "answered": ["Responses", "responses"],
        },
    )

    def read(self, second):
        raw = f"{self.header}\nx,2025,privat,50,12\n{second}\n".encode()
        return list(annual_counts.patient_survey(raw, self.layout))

    def test_clinics_without_a_survey_do_not_inflate_the_denominator(self):
        national = {
            axes[1][1]: value
            for axes, _, _, value, _ in self.read("y,,privat,,")
            if axes[0][1] == "all"
        }
        self.assertEqual(national, {"clinics": 1, "invited": 50, "answered": 12})

    def test_repeated_clinics_and_impossible_counts_are_rejected(self):
        for row in ("x,2025,privat,50,12", "y,2025,privat,5,6", "y,,privat,20,5"):
            with self.subTest(row=row), self.assertRaises(ValueError):
                self.read(row)


class SeatTests(unittest.TestCase):
    layout = dict(
        groups={"Baby": "Infant", "Kind": "Child"},
        grades={"gut": "Good", "mangelhaft": "Poor"},
    )
    record = dict(
        testDate="2024-05", fullName="Seat", ageGroup="Baby", descriptor="gut"
    )

    def read(self, *products):
        data = json.dumps(dict(totalProducts=len(products), products=products))
        return list(annual_counts.seat_tests(data, self.layout))

    def test_an_absent_grade_and_an_untested_group_are_distinct(self):
        counts = {
            (group[1], grade[1]): value
            for (group, grade), _, _, value, _ in self.read(self.record)
        }
        self.assertEqual(counts["Baby", "mangelhaft"], 0)
        self.assertEqual(counts["all", "all"], 1)
        self.assertNotIn(("Kind", "all"), counts)

    def test_a_retest_requires_a_distinct_month(self):
        with self.assertRaisesRegex(ValueError, "Duplicate"):
            self.read(self.record, self.record)
        rows = self.read(self.record, dict(self.record, testDate="2024-10"))
        self.assertEqual(
            next(
                value
                for axes, _, _, value, _ in rows
                if axes[0][1] == axes[1][1] == "all"
            ),
            2,
        )


if __name__ == "__main__":
    unittest.main()
