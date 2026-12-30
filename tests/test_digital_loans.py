"""Digital circulation counts include reversals and exclude purchased licences."""

import unittest

from annual_libraries import check_months, loan_counts


class DigitalLoans(unittest.TestCase):
    def test_differently_named_reports_for_one_month_cannot_replace_another(self):
        months = "januari februrari mars apri maj juni juli augusti september oktober november december"
        reports = [f"2019/{month}_2019.xlsx" for month in months.split()]
        check_months("2019", reports)
        reports[-1] = "2019/2019_januari.xlsx"
        with self.assertRaisesRegex(ValueError, "repeated"):
            check_months("2019", reports)

    def test_quantity_can_move_and_corrections_reduce_the_total(self):
        for column, heading in (("E", "Antal"), ("F", "Antal lån")):
            rows = [
                {"C": "Format", column: heading},
                {"C": "E-bok : Accesslån", column: "4"},
                {"C": "E-bok : Accesslån", column: "-1"},
                {"C": "Ljudbok : Accesslån", column: "2"},
                {"C": "E-bok : Stycklicens", column: "1"},
                {column: "6"},
            ]
            self.assertEqual(
                loan_counts(enumerate(rows)), {"E-book": 3, "Audiobook": 2}
            )

    def test_unreviewed_format_fails_import(self):
        with self.assertRaisesRegex(ValueError, "Unknown"):
            loan_counts(
                enumerate([{"C": "Format", "F": "Antal"}, {"C": "New", "F": "4"}])
            )


if __name__ == "__main__":
    unittest.main()
