"""Protect the distinction between register entries and disclosed organisations."""

import json
import unittest
from datetime import date

import registers


def register_page():
    return {
        "hits": [
            {"accNo": "101", "orgNumber": "123456-7890"},
            {"accNo": "102", "orgNumber": "123456-7890"},
            {"accNo": "103", "orgNumber": ""},
            {"accNo": "104", "orgNumber": ""},
        ],
        "totalCount": 4,
        "aggregations": {
            "countries": [{"key": "Sverige", "docCount": 4}],
            "areas": [{"key": "Kemisk analys", "docCount": 4}],
        },
    }


def counts(page):
    rows = registers.accreditations(
        "analysis", json.dumps(page), "Kemisk analys", date(2026, 12, 28)
    )
    return {row["label"]: row["points"][0]["value"] for row in rows}


class AccreditationTests(unittest.TestCase):
    def test_multiple_entries_and_blank_numbers_do_not_inflate_organisations(self):
        self.assertEqual(
            counts(register_page()),
            {
                "Accreditations": 4,
                "Identified organisations": 1,
                "Undisclosed organisation number": 2,
            },
        )

    def test_repeated_accreditation_is_rejected(self):
        page = register_page()
        page["hits"][1]["accNo"] = "101"
        with self.assertRaisesRegex(ValueError, "repeated accreditation"):
            counts(page)

    def test_incomplete_page_is_rejected(self):
        page = register_page()
        page["hits"].pop()
        with self.assertRaisesRegex(ValueError, "Incomplete"):
            counts(page)

    def test_each_filter_must_cover_every_result(self):
        for facet in ("countries", "areas"):
            page = register_page()
            page["aggregations"][facet][0]["docCount"] = 3
            with self.subTest(facet=facet), self.assertRaisesRegex(ValueError, "scope"):
                counts(page)

    def test_same_title_under_two_register_entries_is_ambiguous(self):
        area = dict(uri="first", publisher="Register", kind="DATASET", title="Pressure")
        other = dict(area, uri="second")
        self.assertFalse(registers.accreditation_area_is_unique(area, [area, other]))
        other["publisher"] = "Another publisher"
        self.assertTrue(registers.accreditation_area_is_unique(area, [area, other]))

    def test_request_must_match_the_portal_area(self):
        root = "https://api2.swedac.se"
        url = root + "/v2/accreditations?country=Sverige&area=Kemisk%20analys&limit=500"
        self.assertTrue(registers.accreditation_link(url, {root}, "Kemisk analys"))
        self.assertFalse(registers.accreditation_link(url, {root}, "Temperatur"))
        self.assertFalse(registers.accreditation_link(url, set(), "Kemisk analys"))


if __name__ == "__main__":
    unittest.main()
