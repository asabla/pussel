"""Verify what a marine detection represents before grouping observations by year."""

import io
import unittest
from zipfile import ZipFile

import annual_marine


def archive(records):
    raw = io.BytesIO()
    with ZipFile(raw, "w") as data:
        data.writestr(
            "event.txt",
            "id\teventDate\ndeployment\t\nfirst\t2021-12-31\nsecond\t2022-01-01\n",
        )
        data.writestr(
            "occurrence.txt",
            "id\teventID\toccurrenceID\tscientificName\toccurrenceStatus\n" + records,
        )
    return raw.getvalue()


class MarineMonitoring(unittest.TestCase):
    def test_records_can_share_a_sample_and_repeat_a_name(self):
        raw = archive(
            "first\tfirst\ta\tAurelia aurita\tpresent\n"
            "first\tfirst\tb\tAurelia aurita\tdetected\n"
            "second\tsecond\tc\tAurelia aurita\tabsent\n"
        )
        result = {
            (year, axes[0][1], axes[1][1]): value
            for axes, _, year, value, _ in annual_marine.monitoring(raw, {})
        }

        self.assertEqual(result[2021, "samples", "all"], 1)
        self.assertEqual(result[2021, "names", "all"], 1)
        self.assertEqual(result[2021, "positive", "Aurelia aurita"], 2)
        self.assertEqual(result[2022, "records", "all"], 1)
        self.assertEqual(result[2022, "positive", "all"], 0)
        self.assertNotIn((2022, "positive", "Aurelia aurita"), result)

    def test_repeated_occurrence_is_rejected(self):
        record = "first\tfirst\ta\tPhoca vitulina\tpresent\n"
        with self.assertRaisesRegex(ValueError, "repeated marine occurrence"):
            list(annual_marine.monitoring(archive(record * 2), {}))

    def test_unknown_status_or_sample_cannot_contribute_a_count(self):
        for row in [
            "second\tsecond\ta\tPhoca vitulina\tunknown\n",
            "missing\tmissing\ta\tPhoca vitulina\tpresent\n",
            "first\tsecond\ta\tPhoca vitulina\tpresent\n",
        ]:
            with self.subTest(row=row), self.assertRaises(ValueError):
                list(annual_marine.monitoring(archive(row), {}))

    def test_archive_must_belong_to_the_linked_resource(self):
        links = {"http://www.gbif.se/ipt/resource?r=smhi-greyseal-nat"}
        url = "https://www.gbif.se/ipt/archive.do?r=smhi-greyseal-nat"
        self.assertTrue(annual_marine.archive_link("smhi-greyseal-nat", url, links))
        self.assertFalse(annual_marine.archive_link("another", url, links))


if __name__ == "__main__":
    unittest.main()
