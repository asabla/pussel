"""Protect calendar alignment, quality flags and observed-day denominators."""

import json
import unittest
from datetime import date, timedelta

import annual
import annual_weather


def calendar_table(periods, values, period="monthly"):
    def dimension(codes):
        return {
            "category": {
                "index": {code: i for i, code in enumerate(codes)},
                "label": {code: code for code in codes},
            }
        }

    # The time axis is deliberately non-final. Each offset spans two measures.
    dimensions = {"Tid": dimension(periods), "ContentsCode": dimension(["A", "B"])}
    plan = {
        "provider": "SCB",
        "publisher": "Example",
        "period": period,
        "dimensions": list(dimensions),
        "measureUnits": {"A": "cars", "B": "cars"},
    }
    table = {
        "class": "dataset",
        "source": "Example",
        "label": "Registrations",
        "id": list(dimensions),
        "dimension": dimensions,
        "size": [len(periods), 2],
        "value": values,
        "status": {"2": ".."},
    }
    return list(annual.jsonstat("cars", plan, json.dumps(table), {}))


class PrescriptionCalendar(unittest.TestCase):
    def columns(self, axis, labels, period="monthly"):
        plan = dict(provider="FOHM", period=period)
        return annual.time_columns(
            "sales", plan, axis, list(labels), {axis: {"label": labels}}
        )

    def test_summer_months_keep_their_source_offsets(self):
        labels = {"2025M06": "2025 juni", "2024M07": "2024 jul", "2024M06": "2024 jun"}
        self.assertEqual(
            self.columns("Månad", labels),
            {"06": [(0, 2025), (2, 2024)], "07": [(1, 2024)]},
        )

    def test_quarter_labels_can_change_case(self):
        labels = {"2024Q3": "2024 Kvartal 3", "2025Q3": "2025 kvartal 3"}
        self.assertEqual(
            self.columns("År och kvartal", labels, "quarterly"),
            {"3": [(0, 2024), (1, 2025)]},
        )

    def test_conflicting_labels_cannot_move_a_prescription_rate(self):
        for label in ("2024 juni", "2025 juli", "2025 feb"):
            with self.subTest(label=label), self.assertRaises(ValueError):
                self.columns("År och månad", {"2025M06": label})
        with self.assertRaises(ValueError):
            self.columns("År och kvartal", {"2025Q3": "2025 Kvartal 4"}, "quarterly")


class CalendarQuarters(unittest.TestCase):
    def test_quarter_follows_source_offsets_across_years(self):
        rows = calendar_table(
            ["2025K1", "2024K1", "2024k4", "2026K1"],
            {"0": 0, "4": 12, "6": 50},
            "quarterly",
        )
        first, fourth = sorted(rows, key=lambda row: row["id"])
        self.assertEqual(first["id"], "cars:A:Q1")
        self.assertEqual(
            first["axes"][-1], dict(dimension="Quarter", code="1", label="Q1")
        )
        self.assertEqual(
            first["points"],
            [
                dict(year=2024, value=None, flag=".."),
                dict(year=2025, value=0, flag=None),
            ],
        )
        self.assertEqual(fourth["points"], [dict(year=2024, value=12, flag=None)])

    def test_case_variants_cannot_double_count_a_quarter(self):
        with self.assertRaisesRegex(ValueError, "duplicate period"):
            calendar_table(["2024k1", "2024K1"], [1, 2, 3, 4], "quarterly")

    def test_rejects_mixed_calendars_and_invalid_quarters(self):
        for code in ("2024K0", "2024K5", "2025", "2025M02", "2025K01"):
            with self.subTest(code=code), self.assertRaises(ValueError):
                calendar_table([code], [1, 2], "quarterly")


class CalendarMonths(unittest.TestCase):
    def test_calendar_month_keeps_sparse_offsets_and_flagged_gaps(self):
        rows = calendar_table(
            ["2025M02", "2024M02", "2025M01", "2026M02"],
            {"0": 0, "1": 6, "3": 2, "4": 12, "6": 50},
        )
        by_id = {s["id"]: s["points"] for s in rows}
        self.assertEqual(
            by_id,
            {
                "cars:A:M01": [{"year": 2025, "value": 12, "flag": None}],
                "cars:A:M02": [
                    {"year": 2024, "value": None, "flag": ".."},
                    {"year": 2025, "value": 0, "flag": None},
                ],
                "cars:B:M02": [
                    {"year": 2024, "value": 2, "flag": None},
                    {"year": 2025, "value": 6, "flag": None},
                ],
            },
        )

    def test_month_codes_must_identify_a_single_calendar_month(self):
        for code in ("2024M00", "2024M13", "2025", "2025M2", "2025Q02"):
            with self.subTest(code=code), self.assertRaises(ValueError):
                calendar_table([code], [1, 2])

    def test_duplicate_periods_cannot_merge_two_cells(self):
        with self.assertRaises(ValueError):
            calendar_table(["2024M03", "2024M03"], [1, 2, 3, 4])


SNOW = """Stationsnamn;Stationsnummer
Station;42

Parameternamn;Beskrivning;Enhet
Snödjup;momentanvärde, 1 gång/dygn, kl 06;meter

Datum;Tid (UTC);Snödjup;Kvalitet
"""
RAIN = """Stationsnamn;Stationsnummer
Station;42

Parameternamn;Beskrivning;Enhet
Nederbördsmängd;summa 1 dygn, 1 gång/dygn, kl 06;millimeter

Från Datum Tid (UTC);Till Datum Tid (UTC);Representativt dygn;Nederbördsmängd;Kvalitet
"""


def summary(text, parameter):
    layout = {"station": "42", "name": "Station", "parameter": parameter}
    return {
        (year, axes[-1][1]): (value, unit)
        for axes, unit, year, value, _ in annual_weather.observations(
            text.encode(), layout
        )
    }


SUNSHINE = """Stationsnamn;Stationsnummer
Station;42

Parameternamn;Beskrivning;Enhet
Solskenstid;summa 1 timme, 1 gång/tim;sekund

Datum;Tid (UTC);Solskenstid;Kvalitet
"""


class SunshineDuration(unittest.TestCase):
    def leap_year(self):
        rows = [SUNSHINE]
        for offset in range(366):
            day = date(2024, 1, 1) + timedelta(days=offset)
            for hour in range(24):
                seconds = 1800 if hour == 12 else 0
                rows.append(f"{day};{hour:02}:00:00;{seconds};G\n")
        return "".join(rows)

    def test_seconds_are_converted_after_summing_complete_periods(self):
        totals = summary(self.leap_year(), "10")
        self.assertEqual(totals[2024, "02"], (14.5, "hours"))
        self.assertEqual(totals[2024, "year"], (183, "hours"))

    def test_unusable_hours_leave_other_months_intact(self):
        readings = self.leap_year()
        for replacement in ("", "3601;G", "-1;G", "0;Y", "0;O"):
            with self.subTest(replacement=replacement):
                first = "2024-01-01;00:00:00;"
                line = first + replacement if replacement else ""
                totals = summary(readings.replace(first + "0;G", line), "10")
                self.assertNotIn((2024, "01"), totals)
                self.assertNotIn((2024, "year"), totals)
                self.assertEqual(totals[2024, "02"], (14.5, "hours"))

    def test_repeated_or_misaligned_hours_are_rejected(self):
        for slot in ("01:00:00", "00:30:00"):
            with self.subTest(slot=slot), self.assertRaises(ValueError):
                summary(self.leap_year().replace("00:00:00", slot, 1), "10")


class MonthlyAirTemperature(unittest.TestCase):
    def test_december_keeps_its_reporting_year_and_quality(self):
        raw = """Stationsnamn;Stationsnummer
Example;42

Parameternamn;Beskrivning;Enhet
Lufttemperatur;medel, 1 gång per månad;celsius

Från Datum Tid (UTC);Till Datum Tid (UTC);Representativ månad;Lufttemperatur;Kvalitet
2024-12-01 00:00:01;2025-01-01 00:00:00;2024-12;-2.3;Y
2025-01-01 00:00:01;2025-02-01 00:00:00;2025-01;0;G
2025-02-01 00:00:01;2025-03-01 00:00:00;2025-02;5;O"""
        layout = dict(station="42", name="Example", parameter="22")
        station = ("Station", "42", "Example")
        self.assertEqual(
            list(annual_weather.observations(raw.encode(), layout)),
            [
                ((station, ("Month", "12", "12")), "°C", 2024, -2.3, "Y"),
                ((station, ("Month", "01", "01")), "°C", 2025, 0, "G"),
            ],
        )

    def test_ambiguous_or_invalid_monthly_values_fail(self):
        january = ["", "", "2025-01", "0", "G"]
        for rows in [
            [january, january],
            [["", "", "2025-13", "1", "G"]],
            [["", "", "2025-01", "NaN", "Y"]],
            [["", "", "2025-01", "3", "?"]],
        ]:
            with self.subTest(rows=rows), self.assertRaises(ValueError):
                list(
                    annual_weather.monthly_temperatures(
                        rows, ("Station", "42", "Example")
                    )
                )


class DailyMeanTemperature(unittest.TestCase):
    def days(self, count):
        header = RAIN.replace("Nederbördsmängd", "Lufttemperatur").replace(
            "summa 1 dygn, 1 gång/dygn, kl 06;millimeter",
            "medelvärde 1 dygn, 1 gång/dygn, kl 00;celsius",
        )
        rows = [header]
        for offset in range(count):
            day = date(2024, 1, 1) + timedelta(days=offset)
            end = day + timedelta(days=1)
            mean = {0: -0.1, 365: 20}.get(offset, 0)
            rows.append(f"{day} 00:00:01;{end} 00:00:00;{day};{mean};Y\n")
        return "".join(rows)

    def test_leap_year_thresholds_include_the_last_day_and_preserve_quality(self):
        layout = dict(station="42", name="Station", parameter="2")
        rows = annual_weather.observations(self.days(366).encode(), layout)
        actual = {axes[-1][1]: (value, flag) for axes, _, _, value, flag in rows}
        self.assertEqual(
            actual,
            {"min": (-0.1, "Y"), "max": (20, "Y"), "cold": (1, "Y"), "warm": (1, "Y")},
        )

    def test_incomplete_or_rejected_days_cannot_lower_counts(self):
        self.assertEqual(summary(self.days(365), "2"), {})
        self.assertEqual(summary(self.days(366).replace(";Y", ";O", 1), "2"), {})

    def test_repeated_day_cannot_replace_a_missing_day(self):
        rows = self.days(365)
        with self.assertRaisesRegex(ValueError, "Repeated date"):
            summary(rows + rows.splitlines()[-1], "2")


class ObservedDays(unittest.TestCase):
    def test_snow_codes_and_unapproved_days_do_not_count(self):
        rows = (
            SNOW
            + """2024-01-01;06:00:00;0.1;G
2024-01-02;06:00:00;-0.01;G
2024-01-03;06:00:00;0;G
2024-01-04;06:00:00;1.5;Y
2024-01-05;06:00:00;1.1;O
2025-01-01;06:00:00;-0.02;G
"""
        )
        self.assertEqual(
            summary(rows, "8"),
            {
                (2024, "max"): (0.1, "m"),
                (2024, "days"): (2, "days"),
                (2024, "threshold"): (1, "days"),
            },
        )

    def test_new_year_rain_belongs_to_the_representative_day(self):
        rows = RAIN + "2024-12-31 06:00:01;2025-01-01 06:00:00;2024-12-31;10;G"
        self.assertEqual(
            summary(rows, "5"),
            {
                (2024, "max"): (10, "mm"),
                (2024, "days"): (1, "days"),
                (2024, "threshold"): (1, "days"),
            },
        )

    def test_invalid_dates_cannot_shift_a_daily_measurement(self):
        with self.assertRaises(ValueError):
            summary(
                RAIN + "2024-01-01 06:00:01;2024-01-03 06:00:00;2024-01-01;5;G", "5"
            )
        with self.assertRaises(ValueError):
            summary(SNOW + "2024-01-01;18:00:00;0.1;G", "8")

    def test_invalid_archive_cannot_change_a_station_summary(self):
        row = "2025-01-01;06:00:00;0.2;G\n"
        for text in (
            SNOW + row + row,
            SNOW.replace(";42", ";41") + row,
            SNOW.replace(";meter", ";mm") + row,
            SNOW + row.replace(";G", ";X"),
            SNOW + row.replace("0.2", "NaN"),
        ):
            with self.subTest(text=text), self.assertRaises(ValueError):
                summary(text, "8")


if __name__ == "__main__":
    unittest.main()
