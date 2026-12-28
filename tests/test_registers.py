"""Protect the reporting unit and reference date of each series."""

import json
import unittest
from datetime import date

import annual
import registers

CAPTURED = date(2026, 12, 28)


def winter_table(place, days=30):
    periods = ";".join(f"{n}-dygn" for n in range(1, 31))
    values = ";".join(str(n) for n in range(-days, 0))
    return (
        f"SMHI på uppdrag av Boverket 2022\nOrt;Ortnr;Latitud;Longitud;{periods}\n"
        f"{place};{values}\n"
    ).encode()


def ride_table(counties):
    rows = ["Statistik", ",".join(registers.RIDE_COLUMNS)]
    rows.extend(f"Area {area},,10,5,20,7,100,10" for area in counties)
    rows.append("Area 1,Town,4,3,7,5,60,15")
    return "\n".join(rows).encode()


def station(area):
    return dict(
        municipalityCode=area, id="42", name="Station", longitude=15, latitude=60
    )


def network(*sites):
    raw = json.dumps(sites).encode()
    return next(registers.recycling("sites", raw, CAPTURED))


def listings(*rows):
    raw = "\n".join(["url,date,format,mg_per_pouch", *rows]).encode()
    return list(registers.pouches("contents", raw, CAPTURED))


def school_extracts():
    return {
        form: dict(
            data=dict(
                type="schoolunit",
                attributes=[dict(schoolUnitCode="12345678", status="AKTIV")],
            ),
            meta=dict(extractDate="2026-12-28T01:00:00+01:00"),
        )
        for form in registers.SCHOOL_FORMS
    }


class SchoolRegisterTests(unittest.TestCase):
    def test_all_forms_counts_each_unit_once(self):
        extracts = school_extracts()
        active = dict(schoolUnitCode="98765432", status="AKTIV")
        extracts["All"]["data"]["attributes"].append(active)
        rows = registers.school_units("schools", json.dumps(extracts), CAPTURED)
        counts = {row["label"]: row["points"][0]["value"] for row in rows}
        self.assertEqual(counts["All forms · Active"], 2)
        self.assertEqual(counts["Compulsory school · Active"], 1)
        self.assertEqual(counts["Preschool class · Active"], 1)
        self.assertEqual(counts["All forms · Closed"], 0)

    def test_register_rejects_missing_forms_and_mixed_capture_dates(self):
        extracts = school_extracts()
        extracts["GR"]["meta"]["extractDate"] = "2026-12-27T23:59:59+01:00"
        with self.assertRaisesRegex(ValueError, "date"):
            list(registers.school_units("schools", json.dumps(extracts), CAPTURED))

        del extracts["GR"]
        with self.assertRaisesRegex(ValueError, "coverage"):
            list(registers.school_units("schools", json.dumps(extracts), CAPTURED))

    def test_school_forms_must_agree_with_the_register(self):
        for code, status in (
            ("12345678", "PLANERAD"),
            ("98765432", "AKTIV"),
            ("12345678", "UNKNOWN"),
            ("invalid", "AKTIV"),
        ):
            extracts = school_extracts()
            row = extracts["GR"]["data"]["attributes"][0]
            row.update(schoolUnitCode=code, status=status)
            with self.subTest(code=code, status=status), self.assertRaises(ValueError):
                list(registers.school_units("schools", json.dumps(extracts), CAPTURED))

    def test_repeated_codes_are_rejected_within_one_extract(self):
        extracts = school_extracts()
        rows = extracts["All"]["data"]["attributes"]
        rows.append(rows[0])
        with self.assertRaisesRegex(ValueError, "duplicate"):
            list(registers.school_units("schools", json.dumps(extracts), CAPTURED))


class RegisterTests(unittest.TestCase):
    def test_design_edition_and_coordinate_snapshot_are_separate(self):
        raw = winter_table("Kiruna;102014;67.85;20.25")
        rows = list(registers.design_temperatures("winter", raw, CAPTURED))
        self.assertEqual(len(rows), 30)
        self.assertEqual(rows[0]["points"], [dict(year=2022, value=-30)])
        self.assertEqual(rows[-1]["points"], [dict(year=2022, value=-1)])
        self.assertEqual(rows[-1]["axes"][1]["code"], "30")
        self.assertEqual(rows[0]["locations"][0]["longitude"], 20.25)
        self.assertEqual(rows[0]["snapshot"], CAPTURED.isoformat())

    def test_design_places_reject_reversed_axes_and_missing_days(self):
        for raw in (
            winter_table("Kiruna;102014;20.25;67.85"),
            winter_table("Kiruna;102014;67.85;20.25", days=29),
        ):
            with self.assertRaises(ValueError):
                list(registers.design_temperatures("winter", raw, CAPTURED))

    def test_dictionary_articles_preserve_missing_volumes_and_family_entries(self):
        raw = (
            b"Article id;Type of article;SBL volume number;Gender\n"
            b"10;Family article;2;m\n11;Person article;;M\n12;Person article;2;-\n"
        )
        counts = {
            tuple(a["code"] for a in row["axes"]): row["points"]
            for row in registers.biographies("articles", raw)
        }
        self.assertEqual(counts["All", "All persons"], [dict(year=2023, value=2)])
        self.assertEqual(counts["Unassigned", "Men"], [dict(year=2023, value=1)])
        self.assertEqual(counts["2", "Families"], [dict(year=2023, value=1)])
        self.assertNotIn(("2", "Men"), counts)

    def test_dictionary_article_cannot_be_counted_twice(self):
        header = b"Article id;Type of article;SBL volume number;Gender\n"
        raw = header + b"10;Person article;2;f\n" * 2
        with self.assertRaises(ValueError):
            list(registers.biographies("articles", raw))

    def test_academic_years_follow_labels_with_gaps_in_the_calendar(self):
        categories = {"Läsår": {"label": {"0": "2007/2008", "1": "2010/2011"}}}
        years = annual.observation_years("CSN", "Läsår", ["0", "1"], categories)
        self.assertEqual(years, [2008, 2011])
        with self.assertRaises(ValueError):
            annual.academic_year("2023/2025")

    def test_historical_crop_tables_require_the_national_label(self):
        plan = dict(provider="SCB", nationalCode="90")
        codes = dict(Region=["90"])
        labels = dict(Region=dict(label={"90": "Riket"}))
        annual.validate_scope("crop", plan, codes, labels)
        with self.assertRaises(ValueError):
            annual.validate_scope(
                "crop", plan, codes, dict(Region=dict(label={"90": "Stockholm"}))
            )

    def test_pay_requires_the_national_aggregate(self):
        plan = dict(provider="SCB", nationalCode="SE")
        codes = dict(Region=["SE"])
        labels = dict(Region=dict(label={"SE": "Riket"}))
        annual.validate_scope("pay", plan, codes, labels)
        with self.assertRaises(ValueError):
            annual.validate_scope("pay", plan, dict(Region=["SE11"]), labels)
        with self.assertRaises(ValueError):
            annual.validate_scope(
                "pay", plan, codes, dict(Region=dict(label={"SE": "Stockholm"}))
            )

    def test_takeoff_weight_boundaries_preserve_reported_zeroes(self):
        self.assertEqual(registers.weight_band(0), "Reported zero")
        self.assertEqual(registers.weight_band(999.99), "Under 1 tonne")
        self.assertEqual(registers.weight_band(1000), "1 to under 5.7 tonnes")
        self.assertEqual(registers.weight_band(5700), "5.7 tonnes or more")

    def test_aircraft_removal_cannot_precede_registration(self):
        entry = {
            "code": "test",
            "Registreringsdatum": "2023-01-02",
            "Avregistrerad": "2023-01-01",
        }
        with self.assertRaises(ValueError):
            list(registers.aircraft("aircraft", json.dumps([entry]), CAPTURED))

    def test_counties_exclude_constituent_rows_and_keep_requests_separate(self):
        rows = list(registers.rides("rides", ride_table(range(21)), CAPTURED))
        self.assertEqual(len(rows), 126)
        self.assertEqual(rows[0]["points"], [dict(year=2026, value=10)])
        self.assertEqual(rows[1]["points"], [dict(year=2026, value=5)])

    def test_counties_must_be_complete_and_unique(self):
        for counties in (range(20), [*range(21), 1]):
            with self.assertRaises(ValueError):
                registers.county_totals(ride_table(counties))

    def test_station_number_is_unique_only_within_a_local_register(self):
        row = network(station("0126"), station("0180"))
        self.assertEqual([s["id"] for s in row["locations"]], ["0126:42", "0180:42"])
        self.assertEqual(row["snapshot"], "2026-12-28")
        with self.assertRaises(ValueError):
            network(station("0126"), station("0126"))

    def test_swapped_coordinates_are_rejected(self):
        with self.assertRaises(ValueError):
            network(station("0126") | dict(longitude=60, latitude=15))

    def test_zero_content_counts_towards_the_median_across_formats(self):
        rows = listings("a,2026-10-12,,0", "b,2026-12-28,Mini,10")
        self.assertEqual(rows[0]["points"], [dict(year=2026, value=2)])
        self.assertEqual(rows[1]["points"], [dict(year=2026, value=5)])
        self.assertEqual(rows[1]["unit"], "mg/pouch")

    def test_invalid_listings_cannot_shift_the_median(self):
        valid = "a,2026-12-28,Mini,10"
        for row in (valid, "b,2026-12-29,,1", "b,2026-12-28,,", "b,2026-12-28,,nan"):
            with self.subTest(row=row), self.assertRaises(ValueError):
                listings(valid, row)

    def test_respiratory_season_requires_matching_july_and_june_boundaries(self):
        label = "1 juli 2023 - 30 juni 2024"
        self.assertEqual(annual.period_end("julyToJune", "2023-2024", label), 2024)
        for code, text in (
            ("2022-2024", label),
            ("2023-2024", "1 januari 2023 - 30 juni 2024"),
        ):
            with self.assertRaises(ValueError):
                annual.period_end("julyToJune", code, text)

    def test_reference_year_requires_the_expected_window(self):
        for period, valid, invalid in (
            ("livingConditions", "2025-2025", "2023-2025"),
            ("livingConditions", "2024-2025", "2026-2025"),
            ("crop", "2024/2025", "2023/2025"),
            ("fourYear", "2022-2025", "2023-2025"),
        ):
            self.assertEqual(annual.period_end(period, valid, valid), 2025)
            with self.assertRaises(ValueError):
                annual.period_end(period, invalid, invalid)


if __name__ == "__main__":
    unittest.main()
