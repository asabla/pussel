"""A discharge year needs one approved daily mean per calendar day."""

import unittest
from datetime import date, timedelta

import annual_flow

STATION = {"station": "20", "name": "NIEMISEL"}


def archive(days=366, quality="G"):
    rows = [
        "Stationsnamn;StationsId",
        "NIEMISEL;20",
        "",
        "Parameternamn;Enhet",
        "Vattenföring (Dygn);m³/s",
        "",
        "Datum (svensk sommartid);Vattenföring (Dygn);Kvalitet;;",
    ]
    first = date(2024, 1, 1)
    for index in range(days):
        day = first + timedelta(days=index)
        rows.append(f"{day};{index - 1};{quality if index == 59 else 'G'};")
    return "\n".join(rows).encode("utf-8-sig")


class Discharge(unittest.TestCase):
    def test_leap_year_keeps_signed_daily_means(self):
        rows = list(annual_flow.discharge(archive(), STATION))
        self.assertEqual([row[3] for row in rows], [181.5, -1, 364])
        self.assertTrue(all(row[1:3] == ("m³/s", 2024) for row in rows))

    def test_incomplete_or_unapproved_year_has_no_summary(self):
        for raw in [archive(365), archive(quality="O"), archive(quality="Y")]:
            self.assertEqual(list(annual_flow.discharge(raw, STATION)), [])

    def test_duplicate_day_cannot_replace_a_missing_day(self):
        raw = archive().replace(b"2024-02-29", b"2024-02-28")
        with self.assertRaisesRegex(ValueError, "Duplicate"):
            list(annual_flow.discharge(raw, STATION))

    def test_station_units_and_quality_must_match(self):
        for raw in [
            archive().replace(b";20\n", b";21\n"),
            archive().replace("m³/s".encode(), b"litres"),
            archive(quality="X"),
            archive().replace(b";-1;", b";NaN;"),
        ]:
            with self.assertRaises(ValueError):
                list(annual_flow.discharge(raw, STATION))

    def test_station_must_belong_to_the_linked_parameter(self):
        root = annual_flow.ROOT
        linked = {f"{root}/latest/parameter/1.json"}
        url = f"{root}/1.0/parameter/1/station/20/period/corrected-archive/data.csv"
        self.assertTrue(annual_flow.archive_link("20", url, linked))
        self.assertFalse(annual_flow.archive_link("21", url, linked))
        self.assertFalse(annual_flow.archive_link("20", url, set()))


if __name__ == "__main__":
    unittest.main()
