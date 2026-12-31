"""Check daily coverage and independent monthly means at gauging stations."""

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
    def test_water_level_requires_centimetres_and_a_complete_approved_year(self):
        station = dict(STATION, parameter="3")

        def levels(quality):
            return (
                archive(quality=quality)
                .decode("utf-8-sig")
                .replace("Vattenföring (Dygn)", "Vattenstånd")
                .replace("m³/s", "cm")
                .encode()
            )

        readings = list(annual_flow.discharge(levels("G"), station))
        self.assertEqual([r[3] for r in readings], [181.5, -1, 364])
        self.assertTrue(all(r[1] == "cm" for r in readings))
        self.assertEqual(list(annual_flow.discharge(levels("Y"), station)), [])
        with self.assertRaisesRegex(ValueError, "measurement"):
            list(annual_flow.discharge(archive(), station))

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


MONTHLY = """Stationsnamn;StationsId
NIEMISEL;20

Parameternamn;Enhet
Vattenföring (Månad);m³/s

Månad;Vattenföring (Månad);Kvalitet;;
"""


class MonthlyDischarge(unittest.TestCase):
    def read(self, rows):
        raw = (MONTHLY + rows).encode("utf-8-sig")
        return list(annual_flow.discharge(raw, dict(STATION, parameter="10")))

    def test_only_approved_months_contribute_even_with_reverse_flow(self):
        rows = self.read("2024-01;0;G\n2024-02;13;O\n2024-03;39;Y\n2024-04;-2;G")
        self.assertEqual(len(rows), 2)
        self.assertEqual(rows[0][0][1], ("Month", "01", "01"))
        self.assertEqual(rows[0][1:], ("m³/s", 2024, 0, "G"))
        self.assertEqual(rows[1][0][1], ("Month", "04", "04"))
        self.assertEqual(rows[1][3], -2)

    def test_ambiguous_or_invalid_months_fail_the_import(self):
        for row in ("2024-01;5;G", "2024-13;0;G", "2024-02;NaN;G", "2024-02;1;X"):
            with self.subTest(row=row), self.assertRaises(ValueError):
                self.read("2024-01;8;O\n" + row)

    def test_monthly_archive_cannot_use_the_daily_catalogue_entry(self):
        root = annual_flow.ROOT
        url = f"{root}/1.0/parameter/10/station/20/period/corrected-archive/data.csv"
        daily = {f"{root}/latest/parameter/1.json"}
        monthly = {f"{root}/latest/parameter/10.json"}
        self.assertFalse(annual_flow.archive_link("20", url, daily, "10"))
        self.assertTrue(annual_flow.archive_link("20", url, monthly, "10"))


if __name__ == "__main__":
    unittest.main()
