"""Protect reporting periods, agency identities and passenger counts."""

import json
import unittest

import annual_activity


class StationReadings(unittest.TestCase):
    def read(self, months):
        header = "station;id\nTest;7\n\n\nNederbördsmängd;summa, 1 gång per månad;millimeter\n"
        rows = [f";;2020-{month:02};0.1;G" for month in range(1, 12)]
        raw = (header + "\n".join(rows + months)).encode()
        return annual_activity.annual_precipitation(raw, "7")

    def test_only_complete_years_contribute_and_all_quality_codes_survive(self):
        station, points = self.read([";;2020-12;0.2;Y", ";;2021-01;5;G"])
        self.assertEqual(station, "Test")
        self.assertEqual(points, [dict(year=2020, value=1.3, flag="G,Y", samples=12)])

    def test_duplicate_month_cannot_replace_a_missing_month(self):
        with self.assertRaisesRegex(ValueError, "Repeated"):
            self.read([";;2020-11;2;G"])

    def test_negative_or_nonfinite_amount_is_invalid(self):
        for amount in ("-1", "NaN", "Infinity"):
            with (
                self.subTest(amount=amount),
                self.assertRaisesRegex(ValueError, "amount"),
            ):
                self.read([f";;2020-12;{amount};G"])


class AgencyStaff(unittest.TestCase):
    measures = {
        "employees": ["Employees", "persons"],
        "fte": ["Full-time equivalents", "full-time equivalents"],
    }
    entry = dict(esv=dict(id=14, employees={"2024": 9}, fte={"2024": 6}))

    def read(self, agencies):
        raw = json.dumps(agencies)
        return list(annual_activity.staffing(raw, dict(measures=self.measures)))

    def test_staffing_keeps_units_separate_and_skips_unrelated_registers(self):
        rows = self.read({"Office": self.entry, "Other": {"employees": 6}})
        self.assertEqual(
            {(unit, value) for _, unit, _, value, _ in rows},
            {("persons", 9), ("full-time equivalents", 6)},
        )

    def test_renamed_agency_cannot_count_twice(self):
        with self.assertRaisesRegex(ValueError, "repeated agency"):
            self.read({"Office": self.entry, "New name": self.entry})


class AirportTraffic(unittest.TestCase):
    header = "year;quarter;month;airport;service;country;route;passengers;seats;type;direction"
    layout = dict(
        header=header.split(";"),
        encoding="utf-8",
        airports={"A": "Airport A"},
        markets={"inrikes": "Domestic", "okänd": "Unclassified"},
        measures={"Passengers": 7, "Seats": 8},
    )

    def read(self, months, extra=()):
        rows = [f"2024;;{m};A;Linjefart;;Inrikes;8;10;;Avgång" for m in months]
        raw = "\n".join([self.header, *rows, *extra]).encode()
        return annual_activity.airport_totals(raw, self.layout, "2024")

    def test_apply_corrections_without_double_counting_the_return_leg(self):
        totals = self.read(
            range(1, 13),
            [
                "2024;;1;A;Linjefart;;Inrikes;-2;0;;Avgång",
                "2024;;2;A;Charter;;Okänd;4;5;;Avgång",
                "2024;;3;A;Charter;;Inrikes;3;5;;Ankomst",
            ],
        )
        self.assertEqual(totals["Airport A", "Domestic", "Departure", "Passengers"], 94)
        self.assertEqual(
            totals["All airports", "All routes", "Departure", "Passengers"], 98
        )
        self.assertEqual(
            totals["All airports", "All routes", "Departure", "Seats"], 125
        )
        self.assertEqual(
            totals["All airports", "All routes", "Arrival", "Passengers"], 3
        )

    def test_missing_month_or_unreviewed_route_stops_aggregation(self):
        with self.assertRaisesRegex(ValueError, "Incomplete"):
            self.read(range(1, 12))
        with self.assertRaises(KeyError):
            self.read(range(1, 13), ["2024;;1;A;Charter;;New;1;2;;Ankomst"])


if __name__ == "__main__":
    unittest.main()
