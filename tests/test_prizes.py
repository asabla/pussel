"""Check award counts and money against international prize publication rules."""

import json
import unittest

from annual_programmes import prizes


def observations(*records, offset=0, count=1):
    page = {"meta": {"count": count, "offset": offset}, "nobelPrizes": records}
    spec = {"categories": {"Physics": 2025}}
    return {
        axes[1][1]: (value, unit)
        for axes, unit, _, value, _ in prizes(json.dumps(page), spec)
    }


class Prizes(unittest.TestCase):
    def setUp(self):
        self.shared = {
            "awardYear": "2025",
            "category": {"en": "Physics"},
            "prizeAmount": 11000000,
            "laureates": [{"id": "1"}, {"id": "2"}],
        }

    def test_shared_prize_has_one_amount_and_two_recipients(self):
        self.assertEqual(
            observations(self.shared),
            {
                "Awards": (1, "awards"),
                "Recipients": (2, "recipients"),
                "Prize amount": (11000000, "SEK"),
            },
        )

    def test_withheld_budget_is_not_an_award(self):
        del self.shared["laureates"]
        self.shared["topMotivation"] = {"en": "No Nobel Prize was awarded this year."}
        self.assertEqual(
            observations(self.shared),
            {"Awards": (0, "awards"), "Recipients": (0, "recipients")},
        )

    def test_missing_recipients_need_an_explicit_explanation(self):
        del self.shared["laureates"]
        self.shared["topMotivation"] = {"en": "Unknown"}
        with self.assertRaisesRegex(ValueError, "Unconfirmed"):
            observations(self.shared)

    def test_partial_or_duplicate_pages_cannot_supply_a_series(self):
        with self.assertRaisesRegex(ValueError, "Incomplete"):
            observations(self.shared, count=2)
        with self.assertRaisesRegex(ValueError, "Incomplete"):
            observations(self.shared, offset=1)
        with self.assertRaisesRegex(ValueError, "Missing"):
            observations(count=0)
        with self.assertRaisesRegex(ValueError, "duplicate"):
            observations(self.shared, self.shared, count=2)

    def test_duplicate_recipients_and_invalid_amounts_are_rejected(self):
        with self.assertRaisesRegex(ValueError, "recipients"):
            observations(dict(self.shared, laureates=[{"id": "2"}, {"id": "2"}]))
        with self.assertRaisesRegex(ValueError, "amount"):
            observations(dict(self.shared, prizeAmount=0))


if __name__ == "__main__":
    unittest.main()
