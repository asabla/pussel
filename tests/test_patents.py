"""Protect publication scope, document identity and choice of year."""

import unittest
from io import BytesIO
from zipfile import ZipFile

import annual
import annual_patents
import annual_services


def document(number, stamp="20230214", status="", kind="A1"):
    return f"""
    <authority-file-entry>
      <publication-reference><document-id>
        <country>SE</country><doc-number>{number}</doc-number>
        <kind>{kind}</kind><date>{stamp}</date>
      </document-id></publication-reference>
      <exception-code>{status}</exception-code>
      <application-reference><filing-date>20190101</filing-date></application-reference>
    </authority-file-entry>
    """


def file_with(entries):
    xml = f'<authority-file country="SE" date-produced="20260917">{entries}</authority-file>'
    return BytesIO(xml.encode())


class PatentPublications(unittest.TestCase):
    def test_publication_date_wins_over_filing_date_even_for_a_missing_copy(self):
        entries = document("11") + document("12", status="M") + document("13", stamp="")
        self.assertEqual(
            annual_patents.annual_counts(file_with(entries), "A1"), {2023: 2}
        )

    def test_announcements_and_unused_numbers_do_not_count_as_publications(self):
        entries = "".join(document(status, status=status) for status in "DPWX")
        self.assertEqual(annual_patents.annual_counts(file_with(entries), "A1"), {})

    def test_duplicate_numbers_and_unexpected_statuses_are_rejected(self):
        for entries in (
            document("12") * 2,
            document("12", status="?"),
            document("12", kind="A2"),
        ):
            with self.subTest(entries=entries), self.assertRaises(ValueError):
                annual_patents.annual_counts(file_with(entries), "A1")

    def test_archive_must_contain_the_full_edition(self):
        buffer = BytesIO()
        with ZipFile(buffer, "w") as archive:
            archive.writestr("incremental.xml", file_with(document("12")).getvalue())
        with self.assertRaisesRegex(ValueError, "Incomplete"):
            list(
                annual_patents.publications(
                    buffer.getvalue(), {"kinds": {"A1": "Application"}}
                )
            )


class PublicationScope(unittest.TestCase):
    def test_demographic_indicator_uses_only_the_published_total(self):
        raw = b"""{"count":1,"next_url":null,"previous_url":null,"values":[
          {"municipality":"0000","kpi":"sample","period":2024,"values":[
            {"gender":"T","status":"","isdeleted":false,"value":22000},
            {"gender":"K","status":"","isdeleted":false,"value":9000}
          ]}
        ]}"""
        plan = dict(indicator="sample", unit="SEK/month", totalOnly=True)
        self.assertEqual(
            list(annual_services.kolada(raw, plan)),
            [((("Sex", "T", "All"),), "SEK/month", 2024, 22000, None)],
        )

    def test_five_year_rate_requires_five_inclusive_years(self):
        self.assertEqual(annual.period_end("fiveYear", "2021-2025", "2021-2025"), 2025)
        with self.assertRaises(ValueError):
            annual.period_end("fiveYear", "2022-2025", "2022-2025")


if __name__ == "__main__":
    unittest.main()
