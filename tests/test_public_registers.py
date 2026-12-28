"""Protect snapshot completeness and the counting unit in public registers."""

import json
import unittest
from datetime import date
from uuid import UUID

import annual_registers
import registers

CAPTURED = date(2026, 12, 28)


def agreement_rows(*entries):
    headings = [f"Giltiga ramavtal {CAPTURED}"] * len(annual_registers.COLUMNS)
    rows = [",".join(headings), ",".join(annual_registers.COLUMNS), *entries]
    return "\r\n".join(rows).encode("utf-8-sig")


def agreement(number, supplier, area, end="2027-01-01"):
    return f'{number},"Example "Ltd"",{supplier},{area},Unit,2026-01-01,{end},'


def qualification_data():
    facets = {
        "status": {"Aktiv": 1, "Utgått": 0},
        "nivaseqf": {"4": 0, "5": 1},
        "kvalifikationstypNamn": {"Vocational": 1},
    }
    record = dict(
        id=str(UUID(int=1)),
        status="Aktiv",
        niva_seqf=5,
        kvalifikationstyp_namn="Vocational",
    )
    return dict(
        kvalifikationer=[record],
        page=1,
        total_pages=1,
        total_items=1,
        facets={
            name: [dict(data=[dict(value=k, count=str(v)) for k, v in values.items()])]
            for name, values in facets.items()
        },
    )


class AgreementCounts(unittest.TestCase):
    def test_only_the_identifiers_determine_national_counts(self):
        raw = agreement_rows(
            agreement("A", "123 ", "Travel"),
            agreement("A", "123", "Services"),
            agreement("B", "123", "Travel"),
            agreement("C", "456", "Services", CAPTURED.isoformat()),
        )
        numbers, suppliers = annual_registers.agreement_index(raw, CAPTURED)
        self.assertEqual(numbers["All"], {"A", "B", "C"})
        self.assertEqual(numbers["Travel"], {"A", "B"})
        self.assertEqual(suppliers["All"], {"123", "456"})
        self.assertEqual(suppliers["Travel"], {"123"})

    def test_date_and_validity_interval_must_match_capture(self):
        raw = agreement_rows(agreement("A", "123", "Travel", "2026-12-27"))
        with self.assertRaisesRegex(ValueError, "validity"):
            annual_registers.agreement_index(raw, CAPTURED)
        with self.assertRaisesRegex(ValueError, "date"):
            annual_registers.agreement_index(raw, date(2026, 12, 27))

    def test_empty_register_and_missing_identifiers_are_rejected(self):
        for raw in [agreement_rows(), agreement_rows(agreement("A", " ", "Travel"))]:
            with self.assertRaises(ValueError):
                annual_registers.agreement_index(raw, CAPTURED)


class QualificationCounts(unittest.TestCase):
    def test_published_empty_level_is_zero(self):
        raw = json.dumps(qualification_data()).encode()
        rows = list(registers.public_listings("MYH-qualifications", raw, CAPTURED))
        counts = {
            tuple(axis["code"] for axis in row["axes"]): row["points"][0]["value"]
            for row in rows
        }
        self.assertEqual(counts["All", "All", "All"], 1)
        self.assertEqual(counts["Aktiv", "5", "Vocational"], 1)
        self.assertEqual(counts["Aktiv", "4", "All"], 0)

    def test_a_single_page_must_cover_the_register(self):
        for field in ("page", "total_pages", "total_items"):
            data = qualification_data()
            data[field] = 2
            with self.assertRaisesRegex(ValueError, "Incomplete"):
                list(annual_registers.qualification_index(data))

    def test_duplicates_and_inconsistent_totals_are_rejected(self):
        data = qualification_data()
        data["kvalifikationer"][0]["status"] = "Utgått"
        with self.assertRaisesRegex(ValueError, "totals"):
            list(annual_registers.qualification_index(data))

        data["kvalifikationer"] *= 2
        data["total_items"] = 2
        with self.assertRaisesRegex(ValueError, "Duplicate"):
            list(annual_registers.qualification_index(data))


if __name__ == "__main__":
    unittest.main()
