import unittest

from lake_fish import counts


class LakeFish(unittest.TestCase):
    def test_denominator_excludes_unsampled_lakes(self):
        rows = [{"D": "h"}, {"D": "H"}, {"D": "G"}, {}, {"D": ""}]
        result = dict(counts(rows, "D"))
        self.assertEqual(result["Assessed"], 3)
        self.assertEqual(result["High"], 2)
        self.assertEqual(result["Bad"], 0)

    def test_absence_is_distinct_from_zero(self):
        self.assertEqual(list(counts([{}], "D")), [])
        with self.assertRaisesRegex(ValueError, "Unknown"):
            list(counts([{"D": "?"}], "D"))


if __name__ == "__main__":
    unittest.main()
