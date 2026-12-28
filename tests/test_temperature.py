"""Reporting dates determine which weather and survey years are comparable."""

import unittest
from datetime import date, timedelta

import annual
import temperature


def leap_year():
    rows = [
        "Stationsnamn;Stationsnummer",
        "Test;123",
        "",
        "Parameternamn;Beskrivning;Enhet",
        "Lufttemperatur;max, 1 gång per dygn;celsius",
        "Från;Till;Representativt dygn;Lufttemperatur;Kvalitet",
    ]
    for offset in range(366):
        day = date(2020, 1, 1) + timedelta(days=offset)
        value = {0: -0.1, 1: 25, 2: 24.9}.get(offset, 0)
        flag = "Y" if offset == 59 else "G"
        rows.append(f";;{day};{value};{flag}")
    return rows


def station_series(rows):
    source = dict(
        provider="SMHI",
        publisher="SMHI",
        url=temperature.ARCHIVE
        + "/version/1.0/parameter/20/station/123/period/corrected-archive/data.csv",
    )
    record = dict(
        publisher="SMHI",
        title="Daily maximum",
        licences=["https://creativecommons.org/licenses/by/4.0/"],
        distributions=[dict(downloads=[], accessUrls=[temperature.CATALOGUES["20"]])],
    )
    raw = "\n".join(rows).encode()
    return list(temperature.extremes("SMHI-daily-20-123", raw, source, record))


class DailyExtremes(unittest.TestCase):
    def test_summer_includes_25_degrees_and_ice_excludes_zero(self):
        points = {
            s["axes"][1]["label"]: s["points"][0] for s in station_series(leap_year())
        }
        self.assertEqual(points["Summer days"]["value"], 1)
        self.assertEqual(points["Ice days"]["value"], 1)
        self.assertEqual(
            points["Maximum"], dict(year=2020, value=25, samples=366, flag="G,Y")
        )

    def test_frost_requires_a_strictly_negative_minimum(self):
        self.assertEqual(
            list(temperature.statistics("19", [-5, -0.1, 0, 1])),
            [("Minimum", "°C", -5), ("Frost days", "days", 2)],
        )

    def test_a_missing_leap_day_excludes_the_whole_year(self):
        rows = [row for row in leap_year() if "2020-02-29" not in row]
        self.assertEqual(station_series(rows), [])

    def test_repeated_reporting_dates_are_rejected(self):
        rows = leap_year()
        with self.assertRaisesRegex(ValueError, "Duplicate reporting day"):
            station_series([*rows, rows[-1]])

    def test_wrong_station_or_unknown_quality_cannot_supply_a_reading(self):
        for old, new in [("Test;123", "Test;124"), (";Y", ";Z")]:
            with self.subTest(old=old), self.assertRaises(ValueError):
                station_series([row.replace(old, new) for row in leap_year()])


class SurveyPeriods(unittest.TestCase):
    def test_waves_are_indexed_only_at_the_end_of_the_period(self):
        self.assertEqual(annual.period_end("academic", "1999/00", "1999/00"), 2000)
        self.assertEqual(annual.period_end("school", "2021-2022", "2021-2022"), 2022)
        self.assertEqual(annual.period_end("triennial", "2022-2024", "2022-2024"), 2024)

    def test_a_changed_label_or_span_requires_review(self):
        for kind, code, label in [
            ("academic", "2021/22", "2022/23"),
            ("academic", "2021/23", "2021/23"),
            ("school", "2021-2023", "2021-2023"),
            ("triennial", "2022-2023", "2022-2023"),
        ]:
            with self.subTest(code=code), self.assertRaises(ValueError):
                annual.period_end(kind, code, label)


if __name__ == "__main__":
    unittest.main()
