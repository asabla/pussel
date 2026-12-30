"""Reporting periods, repeated headings, and map coverage must survive projection."""

import json
import sqlite3
import unittest
from contextlib import closing
from datetime import date, timedelta
from io import BytesIO
from unittest.mock import patch
from zipfile import ZipFile

import annual
import annual_activity
import annual_cases
import annual_medicines
import annual_public
import annual_regions
import annual_services
import balancing
import climate_factors
import heritage
import infection_reports
import public_inventories
import registers
import species
import sweref
import wildlife
import work_registers


class HistoricalPeriods(unittest.TestCase):
    def test_calendar_figures_exclude_overlapping_crop_years(self):
        self.assertEqual(
            annual.period_end("calendarSuffix", "1960/60", "1960/60"), 1960
        )
        with self.assertRaises(ValueError):
            annual.period_end("calendarSuffix", "1959/60", "1959/60")

    def test_grades_three_through_nine_form_a_single_seven_year_cohort(self):
        self.assertEqual(annual.period_end("sevenYear", "2014-2020", "2014-2020"), 2020)
        with self.assertRaises(ValueError):
            annual.period_end("sevenYear", "2015-2020", "2015-2020")


class LocalDecisions(unittest.TestCase):
    def test_suppressed_count_preserves_reported_amount_and_zero(self):
        spec = dict(
            report="exempt",
            encoding="cp1252",
            header=[
                "Year",
                "Month",
                "County",
                "Party",
                "Sex",
                "Debtors",
                "Cases",
                "Amount",
            ],
            months={"jan.": "01"},
            metrics=[("Debtors", "debtors"), ("Cases", "cases"), ("Amount", "SEK")],
        )
        raw = (
            "Year;Month;County;Party;Sex;Debtors;Cases;Amount\n"
            "2024;jan.;SAKNAS;Fysisk;Man;4;6;1000\n"
            "2024;jan.;ÖREBRO;Fysisk;Man;*;5;0\n"
        ).encode("cp1252")
        cells = list(annual_cases.enforcement(raw, spec))
        self.assertEqual(
            [cell[1:] for cell in cells],
            [
                ("debtors", 2024, None, "Suppressed"),
                ("cases", 2024, 5, None),
                ("SEK", 2024, 0, None),
            ],
        )
        self.assertEqual(
            cells[0][0][:2], (("County", "ÖREBRO", "Örebro"), ("Month", "01", "01"))
        )

    def test_median_uses_completed_decisions_including_same_day_cases(self):
        layout = dict(
            area="Town",
            date="decision",
            duration="days",
            unit="cases",
            categories={"Kind": "kind"},
        )
        rows = [
            dict(kind="Permit", decision="2023-12-31", days=0),
            dict(kind="Permit", decision="2023-12-31", days=7),
            dict(kind="Permit", decision=None, days=None),
            dict(kind="Permit", decision="2024-01-01", days=10),
        ]
        cells = annual_regions.local_records(json.dumps(rows).encode(), layout)
        self.assertEqual(
            [cell[1:4] for cell in cells],
            [
                ("days", 2023, 3.5),
                ("cases", 2023, 2),
                ("days", 2024, 10),
                ("cases", 2024, 1),
            ],
        )
        rows[0]["days"] = -1
        with self.assertRaisesRegex(ValueError, "processing time"):
            list(annual_regions.local_records(json.dumps(rows).encode(), layout))

    def test_stock_count_requires_a_nonnegative_integer(self):
        layout = dict(
            area="Town",
            categories={"Fuel": "fuel"},
            year="year",
            count="value",
            unit="vehicles",
        )
        for value in (True, -1, 0.5):
            raw = json.dumps([dict(fuel="Electric", year=2025, value=value)]).encode()
            with (
                self.subTest(value=value),
                self.assertRaisesRegex(ValueError, "stock count"),
            ):
                list(annual_regions.local_records(raw, layout))


def half_year_rows(periods, values):
    # Ordinals only describe storage order. An autumn-only table also starts at zero.
    labels = {str(i): label for i, label in enumerate(periods)}
    plan = dict(
        provider="CSN",
        publisher="Example",
        dimensions=["Kalenderår", "Measure"],
        period="halfYear",
        metric=dict(
            axis="Measure",
            labels={"A": "Recipients", "B": "Payments"},
            units={"A": "persons", "B": "SEK million"},
        ),
    )
    table = {
        "class": "dataset",
        "source": "Example",
        "label": "Aid",
        "id": plan["dimensions"],
        "dimension": {
            "Kalenderår": {
                "category": {"index": {k: int(k) for k in labels}, "label": labels}
            },
            "Measure": {
                "category": {
                    "index": {"A": 0, "B": 1},
                    "label": plan["metric"]["labels"],
                }
            },
        },
        "size": [len(periods), 2],
        "value": values,
        "status": {"2": ".."},
    }
    return {s["id"]: s for s in annual.jsonstat("aid", plan, json.dumps(table), {})}


class ReserveDeliveries(unittest.TestCase):
    def readings(self, *rows):
        header = (
            "id,local,utc,zone,reserve,direction,price,price_unit,volume,volume_unit"
        )
        spec = dict(
            encoding="utf-8",
            delimiter=",",
            header=header.split(","),
            products={"FCRN": "Normal operation"},
        )
        raw = "\n".join([header, *rows]).encode()
        return list(balancing.activations(raw, spec))

    def test_autumn_clock_change_keeps_both_hours_and_a_reported_zero(self):
        energy, hours = self.readings(
            "1,2024-10-27T02:00:00,2024-10-27T00:00:00,SE3,FCRN,down,,,0,MWh",
            "2,2024-10-27T02:00:00,2024-10-27T01:00:00,SE3,FCRN,down,,,-2.5,MWh",
        )
        self.assertEqual(energy[1:4], ("MWh", 2024, -2.5))
        self.assertEqual(hours[1:4], ("hours", 2024, 2))

    def test_swedish_delivery_year_excludes_the_incomplete_archive_tail(self):
        energy, hours = self.readings(
            "1,2024-01-01T00:00:00,2023-12-31T23:00:00,SE1,FCRN,up,,,4,MWh",
            "2,2025-01-01T00:00:00,2024-12-31T23:00:00,SE1,FCRN,up,,,9,MWh",
        )
        self.assertEqual(energy[2:4], (2024, 4))
        self.assertEqual(hours[3], 1)

    def test_duplicate_delivery_and_mismatched_sign_or_unit_are_rejected(self):
        row = "1,2024-01-01T00:00:00,2023-12-31T23:00:00,SE1,FCRN,up,,,4,MWh"
        with self.assertRaisesRegex(ValueError, "Repeated"):
            self.readings(row, row)
        for invalid in [row.replace("up", "down"), row.replace("MWh", "MW")]:
            with self.assertRaisesRegex(ValueError, "volume"):
                self.readings(invalid)


class BenefitPeriods(unittest.TestCase):
    def test_general_dental_allowance_covers_two_years_ending_in_june(self):
        def year(label):
            return annual_services.insurance_year({"tidsperiod": label}, "tidsperiod")

        self.assertEqual(year("juli 2023 - juni 2025"), 2025)
        for label in ["juli 2024 - juni 2025", "juni 2023 - maj 2025"]:
            with self.assertRaisesRegex(ValueError, "period"):
                year(label)

    def test_birth_month_and_suppression_survive_child_allowance_projection(self):
        row = dict(
            dimensions=dict(row_nr="1", fod_ar="2023", fod_manad="12"),
            observations=dict(andel=dict(rojd=True, value=42)),
        )
        layout = dict(
            yearField="fod_ar",
            fixed={},
            axes={"fod_manad": {"12": "December"}},
            measures={"andel": ["Share", "percent"]},
        )
        (point,) = annual_services.insurance(json.dumps([row]), layout)
        self.assertEqual(point[0][0], ("fod_manad", "12", "December"))
        self.assertEqual(point[2:], (2023, None, "Suppressed"))


class ReportingBoundaries(unittest.TestCase):
    def weeks(self, *codes):
        plan = dict(provider="SCB", period="weekly")
        categories = {"Tid": {"label": {code: code for code in codes}}}
        return annual.time_columns("spending", plan, "Tid", codes, categories)

    def test_week_53_keeps_its_own_offset(self):
        self.assertEqual(
            self.weeks("2020V01", "2020V53", "2021V01"),
            {"01": [(0, 2020), (2, 2021)], "53": [(1, 2020)]},
        )

    def test_rejects_nonexistent_weeks(self):
        for code in ("2021V53", "2020V00", "2020V54", "2020V1"):
            with self.subTest(code=code), self.assertRaises(ValueError):
                self.weeks(code)

    def calendar_days(self, *codes):
        plan = dict(provider="SCB", period="daily")
        categories = {"Tid": {"label": {code: code for code in codes}}}
        return annual.time_columns("spending", plan, "Tid", codes, categories)

    def test_leap_day_does_not_shift_march(self):
        columns = self.calendar_days("2023D0301", "2024D0229", "2024D0301")
        self.assertEqual(columns["0301"], [(0, 2023), (2, 2024)])
        self.assertEqual(columns["0229"], [(1, 2024)])

    def test_rejects_nonexistent_calendar_dates(self):
        for code in ("2023D0229", "2024D0431", "2024D1301", "2024D0100"):
            with self.subTest(code=code), self.assertRaises(ValueError):
                self.calendar_days(code)

    def surveillance_weeks(self, labels):
        plan = dict(provider="FOHM", period="weekly")
        axis = "År och vecka"
        categories = {axis: {"label": labels}}
        return annual.time_columns("cases", plan, axis, list(labels), categories)

    def test_surveillance_weeks_keep_source_offsets(self):
        periods = {"2020W53": "2020 v 53", "2021W01": "2021 v 1"}
        columns = self.surveillance_weeks(periods)
        self.assertEqual(columns, {"53": [(0, 2020)], "01": [(1, 2021)]})

    def test_surveillance_requires_matching_iso_weeks(self):
        for code in ("2021W53", "2020W52", "2020V53"):
            with self.subTest(code=code), self.assertRaises(ValueError):
                self.surveillance_weeks({code: "2021 v 53"})

    def test_dental_year_ends_in_november(self):
        period = "decemberToNovember"
        self.assertEqual(
            annual.period_end(period, "2021-2022", "1 dec 2021 - 30 nov 2022"), 2022
        )
        with self.assertRaises(ValueError):
            annual.period_end(period, "2021-2022", "1 juli 2021 - 30 juni 2022")


class CalendarHalves(unittest.TestCase):
    def columns(self, labels):
        plan = dict(provider="SCB", period="halfYear")
        return annual.time_columns(
            "prices", plan, "Tid", list(labels), {"Tid": {"label": labels}}
        )

    def test_first_publication_can_start_midyear(self):
        periods = ["2014H2", "2015H1", "2015H2"]
        self.assertEqual(
            self.columns({code: code for code in periods}),
            {"1": [(1, 2015)], "2": [(0, 2014), (2, 2015)]},
        )

    def test_rejects_mislabeled_or_invalid_halves(self):
        for label in ["2014H1", "2014H3", "2014K2"]:
            with self.subTest(label=label), self.assertRaises(ValueError):
                self.columns({"2014H2": label})
        with self.assertRaises(ValueError):
            self.columns({"2014H3": "2014H3"})


class StudyPeriods(unittest.TestCase):
    def test_calendar_labels_determine_halves_and_offsets(self):
        rows = half_year_rows(
            ["2025 halvår 2", "2024 halvår 2", "2025 halvår 1"], [0, 8, None, 3, 7, 4]
        )
        self.assertEqual(
            rows["aid:A:H2"]["points"],
            [
                dict(year=2024, value=None, flag=".."),
                dict(year=2025, value=0, flag=None),
            ],
        )
        self.assertEqual(rows["aid:B:H1"]["points"][0]["value"], 4)
        self.assertEqual(rows["aid:B:H1"]["unit"], "SEK million")

    def test_an_autumn_series_has_no_spring_estimate(self):
        rows = half_year_rows(["2025 halvår 2"], [5, 9])
        self.assertEqual(set(rows), {"aid:A:H2", "aid:B:H2"})

    def test_rejects_repeated_or_malformed_periods(self):
        for second in ("2024 halvår 1", "2024 halvår 3", "2024"):
            with self.subTest(second=second), self.assertRaises(ValueError):
                half_year_rows(["2024 halvår 1", second], [1, 2, 3, 4])


class PublishedComparisons(unittest.TestCase):
    def test_duplicate_headings_keep_both_scores_and_a_zero(self):
        layout = dict(
            edition=2022,
            headings=["Governance", "Governance"],
            scores=["Pillar", "Module"],
        )
        raw = b"iso,Governance,Governance,Country Name,Region Name,Sub Region Name\nSWE,0,50,Sweden,X,Y\nAVERAGE,60,30,AVERAGE,X,Y"
        rows = list(annual_regions.data_scores(raw, layout))
        self.assertEqual(
            [(axes[1][1], value) for axes, _, _, value, _ in rows],
            [("Pillar", 0), ("Module", 50), ("Pillar", 60), ("Module", 30)],
        )
        for invalid in (
            raw.split(b"\nAVERAGE")[0],
            raw.replace(b"50", b"101"),
            raw.replace(b"Governance", b"Gov", 1),
        ):
            with self.assertRaises(ValueError):
                list(annual_regions.data_scores(invalid, layout))

    def test_branch_gaps_are_distinct_from_zero(self):
        layout = dict(measure="Visits", years=[2025, 2024], unit="visits")
        raw = b"Bibliotek;Visits 2025;Visits 2024\nCentral;;0.0"
        (row,) = annual_regions.branch_activity(raw, layout)
        self.assertEqual(row[2:], (2024, 0, None))
        with self.assertRaises(ValueError):
            list(annual_regions.branch_activity(raw.replace(b"0.0", b"1.2"), layout))


class DistributionReport(unittest.TestCase):
    def setUp(self):
        self.layout = dict(name="Test species", localName="Testart")

    def collection(self, identities, name="Testart"):
        members = "".join(
            f"""<s:SpeciesDistributionUnit>
            <s:inspireId><b:Identifier><b:localId>{identifier}</b:localId></b:Identifier></s:inspireId>
            <s:speciesName><s:SpeciesNameType>
              <s:localSpeciesName>{name}</s:localSpeciesName>
            </s:SpeciesNameType></s:speciesName>
            <s:geometry><g:posList>1 2 3 4 5 6 1 2</g:posList></s:geometry>
            </s:SpeciesDistributionUnit>"""
            for identifier in identities
        )
        return f"""<g:FeatureCollection xmlns:g="http://www.opengis.net/gml/3.2"
            xmlns:s="http://inspire.ec.europa.eu/schemas/sd/4.0"
            xmlns:b="http://inspire.ec.europa.eu/schemas/base/3.3">
            <g:featureMembers>{members}</g:featureMembers>
        </g:FeatureCollection>""".encode()

    def test_report_counts_distinct_features_even_on_the_same_polygon(self):
        (cell,) = species.distribution(self.collection([1, 2]), self.layout)
        self.assertEqual(cell[1:], ("features", 2019, 2, None))

    def test_empty_reports_ambiguous_ids_and_other_species_are_rejected(self):
        for raw in (
            self.collection([]),
            self.collection([1, 1]),
            self.collection([1], "Other"),
        ):
            with self.subTest(raw=raw), self.assertRaises(ValueError):
                list(species.distribution(raw, self.layout))

    def test_shared_feed_does_not_authorise_another_species(self):
        record = {"title": "Invasiva främmande arter, rapportering 2019: Test species"}
        url = species.ARCHIVE + "Test_species.gml"
        self.assertTrue(species.linked(record, {species.FEED}, url, "Test species"))
        self.assertFalse(species.linked(record, {species.FEED}, url, "Other species"))
        self.assertFalse(species.linked(record, set(), url, "Test species"))


class LocalRegisterCounts(unittest.TestCase):
    def test_activities_count_entries_and_keep_missing_categories(self):
        layout = dict(
            inventory="activities",
            header=["Name", "Activity"],
            category="Activity",
            encoding="utf-8-sig",
            delimiter=";",
        )
        raw = b"Name;Activity\nA;Shop\nA;Shop\nB;\n"
        self.assertEqual(
            public_inventories.totals(raw, layout), {"Shop": 2, "Unspecified": 1}
        )
        for invalid in [
            b"Name;Activity\n",
            raw + b"C\n",
            raw.replace(b"Activity", b"Address"),
        ]:
            with self.subTest(invalid=invalid), self.assertRaises(ValueError):
                public_inventories.totals(invalid, layout)

    def test_eviction_suppression_is_distinct_from_zero(self):
        spec = dict(
            report="evictions",
            encoding="cp1252",
            header=["County", "Place", "Year", "Filed", "Completed"],
            outcomes=[("Applications", "applications"), ("Completed", "evictions")],
        )
        raw = b"County;Place;Year;Filed;Completed\nA;B;2025;*;0\nA;SAKNAS;2025;4;1\n"
        filed, completed = annual_cases.enforcement(raw, spec)
        self.assertEqual(filed[1:], ("applications", 2025, None, "Suppressed"))
        self.assertEqual(completed[1:], ("evictions", 2025, 0, None))
        with self.assertRaises(ValueError):
            list(annual_cases.enforcement(raw.replace(b"*", b"-1"), spec))

    def test_insurance_period_cannot_conflict_with_year_and_month(self):
        spec = dict(
            fixed={},
            axes={"manad": {"12": "December"}},
            measures={"antal": ["Recipients", "persons"]},
        )
        entry = dict(
            dimensions=dict(row_nr="1", ar="2024", manad="12", ar_manad="202501"),
            observations=dict(antal=dict(rojd=False, value=1)),
        )
        with self.assertRaisesRegex(ValueError, "reporting month"):
            list(annual_services.insurance(json.dumps([entry]), spec))


class PublicReports(unittest.TestCase):
    def test_letter_counts_distinguish_documents_products_and_links(self):
        def read(pairs):
            rows = "".join(
                f"<DocumentList><Typ>DHPC</Typ><DokumentLänk>{link}</DokumentLänk>"
                f"<NplId>{product}</NplId><PubliceringsDatum>2026-04-02</PubliceringsDatum></DocumentList>"
                for link, product in pairs
            )
            raw = f"<ArrayOfDocumentList>{rows}</ArrayOfDocumentList>".encode()
            return list(annual_medicines.safety_letters(raw, date(2026, 4, 3)))

        links = [("a", "1"), ("a", "2"), ("b", "1")]
        self.assertEqual(
            read(links),
            [
                ("Letters", "documents", 2),
                ("Products", "products", 2),
                ("Product links", "links", 3),
            ],
        )
        with self.assertRaises(ValueError):
            read(links + [links[0]])

    def test_classification_depth_and_unique_codes_define_the_count(self):
        spec = dict(
            category="occupation",
            code="number",
            depth=2,
            prefixes={"0": "First", "1": "Second"},
            prefixLength=1,
        )

        def read(codes):
            rows = [
                dict(type="occupation", preferred_label="Name", number=code)
                for code in codes
            ]
            return dict(
                work_registers.classification_counts(
                    json.dumps({"data": {"concepts": rows}}), spec
                )
            )

        self.assertEqual(read(["01", "02", "11"]), {"All": 3, "First": 2, "Second": 1})
        for codes in ([], ["1"], ["01", "01"]):
            with self.assertRaises(ValueError):
                read(codes)

    def test_human_notifications_must_reconcile_by_origin(self):
        raw = (
            b"Surveillance Activity;Year;Total cases;Domestic cases;Imported cases\n"
            b"campy_sweden_food_2019;2019;;;\n"
            b"campy_sweden_people_2019;2019;4;4;0\n"
        )
        self.assertEqual(
            [cell[3] for cell in infection_reports.campylobacter(raw)], [4, 4, 0]
        )
        with self.assertRaises(ValueError):
            list(infection_reports.campylobacter(raw.replace(b"4;4;0", b"4;3;0")))


class LabourMarketTraining(unittest.TestCase):
    def test_programme_and_module_titles_follow_case_insensitive_selectors(self):
        rows = [
            {
                "modulnamn": module,
                "arbetsmarknadsutbildningar_där_modulen_förekommer": [
                    {"utbildningsnamn": programme}
                ],
            }
            for programme, module in [
                ("A B", "Welding"),
                ("A   b", "WELDING"),
                ("a b", "Safety"),
            ]
        ]
        self.assertEqual(
            list(work_registers.training_modules(rows)), [(dict(Programme="A B"), 2)]
        )


class RegistrationCategories(unittest.TestCase):
    def test_population_registration_excludes_overlapping_county_rows(self):
        axis = "Folkbokföring län/kommun"
        labels = {"1": "-1 Ej folkbokförd i Sverige", "2": "00 Sverige"}
        plan = dict(provider="CSN")
        categories = {axis: dict(label=labels)}
        annual.validate_scope("aid", plan, {axis: list(labels)}, categories)

        labels["3"] = "01 Stockholms län"
        with self.assertRaisesRegex(ValueError, "registration categories"):
            annual.validate_scope("aid", plan, {axis: list(labels)}, categories)


class ChildSurveyYears(unittest.TestCase):
    def test_birth_cohorts_cannot_be_confused_with_calendar_years(self):
        plan = dict(provider="FOHM", yearAxis="Barnets födelseår")
        axes = ["Barnets födelseår", "Barnets ålder"]
        self.assertEqual(
            annual.time_dimension("survey", plan, axes), "Barnets födelseår"
        )
        with self.assertRaises(ValueError):
            annual.time_dimension("survey", plan, [*axes, "År"])


class ArchivedMap(unittest.TestCase):
    def project(self, coordinates, extra_layer=False):
        feature = dict(
            type="Feature",
            properties={},
            geometry=dict(type="Point", coordinates=coordinates),
        )
        collection = dict(type="FeatureCollection", features=[feature, feature])
        data = BytesIO()
        with ZipFile(data, "w") as archive:
            archive.writestr("places.json", json.dumps(collection))
            if extra_layer:
                archive.writestr("other.json", "{}")
        layout = dict(
            area="Area",
            feature="Pumps",
            format="geojson",
            archiveMember="places.json",
            latitude="latitude",
            longitude="longitude",
            zeroElevation=True,
            snapshotOrdinal=True,
        )
        return list(
            registers.mapped_locations("map", data.getvalue(), date(2026, 1, 1), layout)
        )

    def test_coincident_unnamed_points_remain_separate_listings(self):
        (row,) = self.project([17, 61, 0])
        first, second = row["locations"]
        self.assertNotEqual(first["id"], second["id"])
        self.assertIsNone(first["name"])
        self.assertEqual((first["latitude"], first["longitude"]), (61, 17))
        self.assertEqual(row["points"], [dict(year=2026, value=2)])

    def test_unreviewed_layers_and_elevations_are_rejected(self):
        with self.assertRaisesRegex(ValueError, "layers"):
            self.project([17, 61, 0], extra_layer=True)
        with self.assertRaisesRegex(ValueError, "elevation"):
            self.project([17, 61, 1])


class MapCoverage(unittest.TestCase):
    def project(self, raw):
        layout = dict(
            area="Area",
            feature="Libraries",
            format="csv",
            delimiter=";",
            id="Id",
            name="Name",
            latitude="Y",
            longitude="X",
            allowMissingPair=True,
        )
        return list(
            registers.mapped_locations(
                "map", b"Id;Name;Y;X\n" + raw, date(2026, 1, 1), layout
            )
        )

    def test_colocated_listings_keep_distinct_ids(self):
        (row,) = self.project(b"1;A;60;18\n2;B;60;18\n3;C;;")
        self.assertEqual(row["points"], [dict(year=2026, value=2)])
        self.assertEqual([p["name"] for p in row["locations"]], ["A", "B"])

    def test_rejects_reused_ids_and_incomplete_or_swapped_coordinates(self):
        for extra in (b"1;B;61;18", b"2;B;;18", b"2;B;18;60"):
            with self.subTest(extra=extra), self.assertRaises(ValueError):
                self.project(b"1;A;60;18\n" + extra)


class SurveyWorkbooks(unittest.TestCase):
    def climate_rows(self, product):
        header = [
            "Resource ID",
            "Product name",
            "Category",
            "Version",
            "Updated",
            "A1-A3 resources climate impact, conservative value",
            "A4 transport climate impact GWP-GHG",
            "A5 average waste climate impact GWP-GHG, conservative value",
            "Unit for climate impact",
            "A1-A3 building product's climate impact GWP-GHG, typical value",
            "Energy product's climate impact GWP-GHG, typical value",
        ]
        rows = [(1, dict(zip("ABCDEFGHIJK", header, strict=True))), (2, product)]
        with patch.object(climate_factors, "sheet", return_value=iter(rows)):
            return list(climate_factors.factors(b"", "version"))

    def test_zero_waste_and_missing_energy_are_distinct(self):
        board = dict(
            A="one",
            B="Board",
            C="Boards",
            D="version",
            F="1.1",
            G="0.05",
            H="0",
            I="kg CO₂e/kg",
            J="1",
        )
        cells = {axes["Stage"]: v for axes, _, v in self.climate_rows(board)}
        self.assertEqual(cells["Construction waste conservative"], 0)
        self.assertNotIn("Energy typical", cells)
        with self.assertRaisesRegex(ValueError, "stages"):
            self.climate_rows(dict(board, K="1"))
        with self.assertRaisesRegex(ValueError, "denominator"):
            self.climate_rows(dict(board, I="kg"))

    def test_energy_factors_keep_the_published_basis(self):
        energy = dict(
            A="one", B="Power", C="Energy", D="version", I="kg CO₂e/kWh", K="0.04"
        )
        ((axes, unit, value),) = self.climate_rows(energy)
        self.assertEqual(
            (axes["Stage"], unit, value), ("Energy typical", "kg CO₂e/kWh", 0.04)
        )

    def test_receipt_year_excludes_later_analyses(self):
        layout = dict(
            columns={"F": "Date"},
            date="F",
            first=2021,
            last=2026,
            singleSpecies="Mussel",
        )
        # Two analyses received on 31 December 2025 and one received the next day.
        rows = [
            (1, {"F": "Date"}),
            (2, {"F": "46022"}),
            (3, {"F": "46022"}),
            (4, {"F": "46023"}),
        ]
        with patch.object(wildlife, "sheet", return_value=iter(rows)):
            (cell,) = wildlife.records(b"", layout)
        self.assertEqual(cell[2:4], (2025, 2))

    def test_seal_samples_require_distinct_identifiers(self):
        layout = dict(
            columns={"O": "ID"},
            identifier="O",
            visitYear=True,
            date="C",
            first=2008,
            last=2025,
            singleSpecies="Seal",
        )
        rows = [
            (1, {"O": "ID"}),
            (2, {"C": "2020", "O": "one"}),
            (3, {"C": "2021", "O": "one"}),
        ]
        with (
            patch.object(wildlife, "sheet", return_value=iter(rows)),
            self.assertRaisesRegex(ValueError, "repeated sample"),
        ):
            list(wildlife.records(b"", layout))


class RegionalRegisters(unittest.TestCase):
    def test_projected_metres_use_the_reviewed_column_order(self):
        # Independent EPSG:3006 to EPSG:4326 reference points from PROJ.
        self.assertEqual(
            sweref.geographic(6399935.254, 377161.203), (57.724742, 12.937444)
        )
        self.assertEqual(sweref.geographic(6501684, 283949), (58.601641, 11.281128))
        with self.assertRaisesRegex(ValueError, "grid"):
            sweref.geographic(283949, 6501684)

    def test_several_polygons_can_belong_to_one_property(self):
        with closing(sqlite3.connect(":memory:")) as db:
            db.execute("PRAGMA application_id = 0x47504B47")
            db.execute(
                "CREATE TABLE varldsarv_sverige_polygon (id, sitename_eng, legalfoundationyear)"
            )
            db.executemany(
                "INSERT INTO varldsarv_sverige_polygon VALUES (?, ?, ?)",
                [(1, "Port", 1998), (1, "Port", 1998)],
            )
            rows = list(heritage.inventory(db.serialize(), "world"))
            self.assertEqual([value for _, _, value in rows], [1, 2, 2, 1998])
            db.execute("INSERT INTO varldsarv_sverige_polygon VALUES (1, 'Port', 2000)")
            with self.assertRaisesRegex(ValueError, "Inconsistent"):
                list(heritage.inventory(db.serialize(), "world"))

    def test_artwork_numbers_cannot_be_counted_in_two_categories(self):
        raw = b"id,artform\nVG1,Grafik\nVG1,Textil\n"
        with self.assertRaisesRegex(ValueError, "inventory number"):
            heritage.collection(raw)

    def test_published_national_row_is_not_added_to_local_rows(self):
        layout = dict(header=list("abcdefg"), encoding="utf-8", year=2025)
        raw = b"a;b;c;d;e;f;g\n00;Riket;100;10;20;40;40.0\n01;Other;10;1;2;4;40.0\n"
        cells = list(annual_public.flat_vintages(raw, layout))
        self.assertEqual([v for _, _, _, v, _ in cells], [100, 10, 20, 40, 40])
        with self.assertRaisesRegex(ValueError, "share"):
            list(annual_public.flat_vintages(raw.replace(b"40.0", b"39.0"), layout))


class PublicRecords(unittest.TestCase):
    def test_reported_vehicle_total_takes_precedence_over_quarter_sums(self):
        layout = dict(
            header=["Year", "Q1", "Q2", "Q3", "Q4", "Total"],
            record="Scrappage certificates",
            unit="vehicles",
            through=2025,
        )
        raw = b"""
        <table>
          <tr><th>Year</th><th>Q1</th><th>Q2</th><th>Q3</th><th>Q4</th><th>Total</th></tr>
          <tr><th>2026</th><td>12</td><td>13</td><td>14</td><td></td><td>39</td></tr>
          <tr><th>2025</th><td>300</td><td>400</td><td>500</td><td>600</td><td>1 799</td></tr>
        </table>
        """
        (result,) = annual_activity.vehicle_records(raw, layout)
        self.assertEqual(result[1:], ("vehicles", 2025, 1799, None))
        with self.assertRaisesRegex(ValueError, "headings"):
            list(
                annual_activity.vehicle_records(raw.replace(b"Total", b"Mean"), layout)
            )

    def test_car_emissions_keep_reported_totals_and_zeroes(self):
        layout = dict(
            report="newCarEmissions",
            through=2020,
            fuels={"El": "Electric", "Summa": "All"},
        )
        page = """
        <p>Statistik över koldioxidutsläpp från personbilstrafiken 2020.</p>
        <table>
          <tr><th>Typ av bil</th><th>Antal</th><th>Genomsnittligt koldioxidutsläpp</th></tr>
          <tr><td>El</td><td>1&nbsp;005</td><td>0,00 gram/km</td></tr>
          <tr><th>Summa</th><td>1 300</td><td>21,15 gram/km</td></tr>
        </table>
        """.encode()
        rows = list(annual_activity.vehicle_records(page, layout))
        self.assertEqual([row[3] for row in rows], [1005, 0, 1300, 21.15])
        with self.assertRaisesRegex(ValueError, "unit"):
            list(
                annual_activity.vehicle_records(page.replace(b"gram/km", b"kg"), layout)
            )
        with self.assertRaisesRegex(ValueError, "Missing WLTP"):
            list(
                annual_activity.vehicle_records(page.replace(b"2020", b"2019"), layout)
            )

    def test_vehicle_debt_excludes_subtotals_and_unlocated_cases(self):
        layout = dict(charges={"fordonsskatt": "Vehicle tax"})
        case = dict(
            A="Stockholm", B="Solna", C="2025", D="Fordonsskatt", F="3", G="700"
        )
        rows = [
            (2, case),
            (3, dict(case, B="SAKNAS")),
            (4, dict(case, D="Totalt fordonsrelaterade")),
            (5, dict(case, B="Nacka", D="FORDONSSKATT", F="1", G="120")),
        ]
        amounts = {
            unit: value
            for _, unit, _, value, _ in annual_cases.vehicle_debts(rows, layout)
        }
        self.assertEqual(amounts, {"cases": 4, "SEK": 820})
        with self.assertRaisesRegex(ValueError, "Repeated"):
            list(annual_cases.vehicle_debts(rows + [(6, case)], layout))

    def test_supplementary_directive_still_counts_as_a_publication(self):
        path = "/rattsliga-dokument/kommittedirektiv/"
        initial = dict(title="Uppdrag", published="2025-01-03", url=path + "1")
        extension = dict(
            title="Tilläggsdirektiv till utredningen",
            published="2025-11-03",
            url=path + "2",
        )
        raw = json.dumps([initial, extension]).encode()
        values = {
            axes[0][1]: value
            for axes, _, _, value, _ in annual_cases.directives(raw, {})
        }
        self.assertEqual(values, {"All": 2, "Supplementary": 1})
        with self.assertRaisesRegex(ValueError, "duplicate"):
            list(annual_cases.directives(json.dumps([initial, initial]), {}))

    def test_missing_channel_is_not_a_published_zero(self):
        spec = dict(
            encoding="ascii",
            header=list("abcdefg"),
            months={"jan": "January"},
            sex={"K": "Women"},
            ages={"65-": "65+"},
        )
        header = b"a;b;c;d;e;f;g\n"
        row = b"2019;jan;K;65-;12;12;"
        cells = list(annual_cases.applications(header + row, spec))
        self.assertEqual([axis[-1][1] for axis, _, _, _, _ in cells], ["All", "Paper"])
        self.assertEqual(
            list(annual_cases.applications(header + row + b"0", spec))[-1][3], 0
        )
        with self.assertRaisesRegex(ValueError, "reconcile"):
            list(annual_cases.applications(header + row + b"1", spec))

    def test_calendar_rejects_duplicate_days_and_missing_leap_day(self):
        layout = dict(year=2024, city="Stockholm")
        start = date(2024, 1, 1)
        dates = [start + timedelta(days=i) for i in range(366)]
        rows = [
            ["Stockholm", "2024", day.strftime("%B"), str(day.day), "Yes"]
            for day in dates
        ]
        self.assertEqual(public_inventories.taxable_days(rows, layout)["February"], 29)
        with self.assertRaisesRegex(ValueError, "Incomplete"):
            public_inventories.taxable_days(rows[:59] + rows[60:], layout)
        with self.assertRaisesRegex(ValueError, "Unexpected"):
            public_inventories.taxable_days(rows + [rows[0]], layout)

    def test_only_the_highest_charge_at_each_point_counts(self):
        rows = [
            ["Göteborg", "10", "06.00", "Yes", "9"],
            ["Göteborg", "10", "07.00", "Yes", "22"],
            ["Göteborg", "10", "17.00", "Yes", "22"],
            ["Göteborg", "11", "06.00", "No", "0"],
        ]
        self.assertEqual(
            public_inventories.peak_tolls(rows, dict(city="Göteborg")),
            {"22 SEK": 1, "0 SEK": 1},
        )

    def test_certificates_and_holders_are_different_counts(self):
        layout = dict(header=list("abcde"), groups={"Deck": "Deck officers"})
        row = ["Deck", "Qualification", "County", "7", "9"]
        self.assertEqual(public_inventories.permit_counts([row], layout)["All"], 9)
        with self.assertRaisesRegex(ValueError, "repeated"):
            public_inventories.permit_counts([row, row], layout)
        with self.assertRaisesRegex(ValueError, "Empty"):
            public_inventories.permit_counts([], layout)

    def test_monitoring_programme_must_match_the_published_feed(self):
        name = "SE_EF_StnReg_DV_Grundvatten"
        root = f"https://stationsregister.miljodatasamverkan.se/docs/atom/{name}"
        linked = {f"{root}/atomDatasetFeed-{name}.xml"}
        url = f"{root}/{name}.zip"
        layer = name + ".gml"
        self.assertTrue(public_inventories.monitoring_link(layer, url, linked))
        self.assertFalse(public_inventories.monitoring_link(layer, url, set()))
        self.assertFalse(
            public_inventories.monitoring_link(layer, url + ".zip", linked)
        )

    def test_monitoring_archives_require_one_reviewed_layer(self):
        data = BytesIO()
        with ZipFile(data, "w") as archive:
            archive.writestr("other.gml", b"")
        with self.assertRaisesRegex(ValueError, "Unexpected monitoring layer"):
            public_inventories.monitoring_sites(
                data.getvalue(), dict(layer="sites.gml")
            )


if __name__ == "__main__":
    unittest.main()
