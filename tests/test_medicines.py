"""Protect the distinction between notices, medicine packs and register snapshots."""

import unittest
from pathlib import Path
from tempfile import TemporaryDirectory
from uuid import UUID

import annual
import annual_medicines as medicines


def notice(number, kind="SHORTAGE", published="2024-12-31", codes=("A01", "A02")):
    packs = "".join(f"<Product><ATC>{code}</ATC></Product>" for code in codes)
    return (
        f"<MedicineShortage><MedicineShortageId>{UUID(int=number)}</MedicineShortageId>"
        f"<TypeOfShortage>{kind}</TypeOfShortage>"
        f"<DateOfFirstPublication>{published}</DateOfFirstPublication>"
        f"{packs}</MedicineShortage>"
    )


class MedicineNotices(unittest.TestCase):
    def setUp(self):
        directory = TemporaryDirectory()
        self.addCleanup(directory.cleanup)
        self.cache = Path(directory.name)
        self.write("current", notice(1))

    def write(self, name, content, issued="2026-01-02"):
        (self.cache / f"supply-{name}").write_text(
            f'<OpenDataMedicineShortages xmlns="{medicines.NAMESPACE[1:-1]}" '
            f'creationDate="{issued}T09:00:00">{content}</OpenDataMedicineShortages>'
        )

    def rows(self):
        raw = medicines.index(self.cache, "supply")
        return {
            (kind[1], group[1], year): count
            for (kind, group), _, year, count, _ in medicines.supply_notices(
                self.cache, "supply", raw
            )
        }

    def test_packs_and_archive_overlap_count_once_in_publication_year(self):
        self.write(
            "historic", notice(1) + notice(2, "CESSATION", "2025-01-02", ("Q01",))
        )
        rows = self.rows()
        self.assertEqual(rows["SHORTAGE", "All", 2024], 1)
        self.assertEqual(rows["SHORTAGE", "A", 2024], 1)
        self.assertEqual(rows["SHORTAGE", "Q", 2024], 0)
        self.assertEqual(rows["CESSATION", "Q", 2025], 1)
        self.assertNotIn(("CESSATION", "All", 2024), rows)

    def test_conflicting_publication_details_stop_the_import(self):
        for other in (
            notice(1, "CESSATION"),
            notice(1, published="2025-01-01"),
            notice(1, codes=("B01",)),
        ):
            self.write("historic", other)
            with self.assertRaisesRegex(ValueError, "Conflicting"):
                self.rows()

    def test_ambiguous_or_missing_therapeutic_group_cannot_be_allocated(self):
        for codes in (("A01", "B01"), (), ("Z01",)):
            self.write("historic", notice(2, codes=codes))
            with self.assertRaisesRegex(ValueError, "classification"):
                self.rows()

    def test_both_lists_must_come_from_the_same_snapshot(self):
        self.write("historic", notice(2), "2026-01-01")
        with self.assertRaisesRegex(ValueError, "issue dates"):
            self.rows()
        raw = medicines.index(self.cache, "supply")
        self.write("historic", notice(3))
        with self.assertRaisesRegex(ValueError, "Unverified"):
            list(medicines.supply_notices(self.cache, "supply", raw))


class ReportingPeriods(unittest.TestCase):
    def test_cohorts_and_survey_waves_use_their_ending_year(self):
        self.assertEqual(
            annual.period_end("academicCohort", "2018/2019", "2018/2019"), 2019
        )
        self.assertEqual(
            annual.period_end("gamblingSurvey", "2008-2009", "2008-2009"), 2009
        )
        self.assertEqual(annual.period_end("gamblingSurvey", "2021", "2021"), 2021)

    def test_unrecognised_waves_and_skipped_school_years_fail(self):
        for method, period in (
            ("academicCohort", "2018/2020"),
            ("gamblingSurvey", "2019-2020"),
        ):
            with self.assertRaises(ValueError):
                annual.period_end(method, period, period)


if __name__ == "__main__":
    unittest.main()
