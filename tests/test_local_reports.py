"""Preserve reporting gaps, original totals and distinct units of observation."""

import tempfile
import unittest
from datetime import date
from pathlib import Path

import annual_local
import registers


def daily_readings(days, district="0508"):
    header = "Tidpunkt;Förbrukningstyp;Nyckelkod;Enhet;Detaljnivå;Period;Värde"
    records = [
        f"2024-02-{day:02}T00:00:00+00:00;{fuel};{district};kWh;Dag;202402;1.25"
        for day, fuel in days
    ]
    return "\n".join([header, *records]).encode()


class MonthlyConsumption(unittest.TestCase):
    def setUp(self):
        self.layout = dict(district="0508", area="Test district")
        self.days = [(day, "EL") for day in range(1, 30)]

    def test_leap_day_is_required_separately_for_each_energy_type(self):
        heating = [(day, "FJV") for day in range(1, 29)]
        raw = daily_readings(self.days + heating)
        (reading,) = annual_local.utility_months(raw, self.layout)
        axes, unit, year, usage, flag = reading
        self.assertEqual(
            [axis[2] for axis in axes], ["Test district", "Electricity", "02"]
        )
        self.assertEqual((unit, year, usage, flag), ("kWh", 2024, 36.25, None))

    def test_repeated_day_cannot_replace_the_missing_leap_day(self):
        raw = daily_readings(self.days[:-1] + [(1, "EL")])
        with self.assertRaisesRegex(ValueError, "Invalid daily"):
            list(annual_local.utility_months(raw, self.layout))

    def test_neighbouring_areas_cannot_be_substituted(self):
        with self.assertRaisesRegex(ValueError, "Invalid daily"):
            list(
                annual_local.utility_months(
                    daily_readings(self.days, "0509"), self.layout
                )
            )


class LocalReports(unittest.TestCase):
    def test_voucher_identity_is_scoped_to_the_month_and_gaps_are_absent(self):
        report = """datum;verifikationsnummer;kopare;belopp
2024-01-03;A;Varberg kommun;10,75
2024-01-03;A;Varberg kommun;-2,50
2024-03-10;A;Varberg kommun;1,00
"""
        with tempfile.TemporaryDirectory() as directory:
            cache = Path(directory)
            (cache / "ledger-2024").write_bytes(report.encode("latin-1"))
            readings = annual_local.supplier_activity(
                cache, "ledger", {"files": {"2024": {}}}
            )
            counts = {
                (axes[2][1], axes[1][1]): count for axes, _, _, count, _ in readings
            }
        self.assertEqual(
            counts,
            {
                ("01", "All lines"): 2,
                ("01", "Negative lines"): 1,
                ("01", "Distinct vouchers"): 1,
                ("03", "All lines"): 1,
                ("03", "Negative lines"): 0,
                ("03", "Distinct vouchers"): 1,
            },
        )

    def test_a_published_total_can_disagree_with_the_material_breakdown(self):
        raw = """Insamlade mängder från återvinningsstationer;
;
År;Förpackningar, totalt (ton);Glasförpackningar (ton);Pappersförpackningar (ton);Plastförpackningar (ton);Metallförpackningar (ton);
2022;50;5;4;3;2;
;
2022;14;5;4;3;2;
"""
        readings = annual_local.packaging_history(raw.encode())
        self.assertEqual([mass for _, _, _, mass, _ in readings], [50, 5, 4, 3, 2])

    def test_parking_records_preserve_unknown_status_and_ignore_bay_counts(self):
        layout = dict(column="Parkeringstyp", category="mc", service="Motorcycle")
        raw = b"OBJECTID;Parkeringstyp;Status;Antal\n1;mc;oppen;9\n2;mc;;4\n"
        rows = registers.service_listings("parking", raw, date(2026, 1, 1), layout)
        counts = {r["axes"][2]["label"]: r["points"][0]["value"] for r in rows}
        self.assertEqual(counts, {"All": 2, "Open": 1, "Unspecified": 1})

    def test_duplicated_identifier_cannot_inflate_a_register(self):
        layout = dict(column="skoltyp", category="forskola", service="Preschool")
        raw = "OBJECTID;skoltyp;huvudman\n" + "1;forskola;Fristående\n" * 2
        with self.assertRaisesRegex(ValueError, "Invalid service listing"):
            list(
                registers.service_listings(
                    "school", raw.encode(), date(2026, 1, 1), layout
                )
            )


if __name__ == "__main__":
    unittest.main()
