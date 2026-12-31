"""Protect county identities, academic periods and the published report totals."""

import unittest

import annual
import annual_local


class CountySelection(unittest.TestCase):
    def setUp(self):
        self.axis = "Folkbokföring län"
        self.labels = {
            str(ordinal): f"{code}  {official}"
            for ordinal, (code, (_, official)) in enumerate(
                annual.COUNTIES.items(), start=3
            )
        }
        self.plan = dict(
            provider="CSN", countyAxis=self.axis, slice={self.axis: list(self.labels)}
        )
        self.categories = {self.axis: dict(label=self.labels)}
        self.codes = {self.axis: ["0", "1", "2", *self.labels]}

    def test_a_locality_must_match_both_the_code_and_the_name(self):
        for axis in ("Tatort", "Region"):

            def check(code, name):
                plan = dict(provider="SCB", localityAxis=axis, slice={axis: [code]})
                annual.validate_scope(
                    "town", plan, {axis: [code]}, {axis: dict(label={code: name})}
                )

            check("0380TC125", "Uppsala")
            for code, name in [
                ("0380", "Uppsala"),
                ("03", "Uppsala"),
                ("0380TC125", "Lund"),
            ]:
                with self.assertRaisesRegex(ValueError, "unexpected urban locality"):
                    check(code, name)

    def test_a_county_code_can_only_denote_sweden_in_a_national_table(self):
        plan = dict(provider="SCB", nationalCode="10")
        labels = {"10": "riket"}
        categories = dict(Region=dict(label=labels))
        annual.validate_scope("national", plan, {"Region": ["10"]}, categories)
        labels["10"] = "Blekinge län"
        with self.assertRaisesRegex(ValueError, "national total"):
            annual.validate_scope("national", plan, {"Region": ["10"]}, categories)

    def test_statistical_county_codes_must_agree_with_the_names(self):
        for axis in ("Region", "Lan", "RegionUtb", "RegionUtbBost", "Boenderegion"):
            names = {code: name for code, (_, name) in annual.COUNTIES.items()}
            plan = dict(provider="SCB", countyAxis=axis, slice={axis: list(names)})
            labels = {"00": "Riket", **names, "0180": "Stockholm"}
            codes = {axis: list(labels)}
            categories = {axis: dict(label=labels)}
            annual.validate_scope("county", plan, codes, categories)
            labels["01"] = labels["0180"]
            with self.assertRaisesRegex(ValueError, "unexpected county"):
                annual.validate_scope("county", plan, codes, categories)

    def test_eight_regions_require_agreement_between_codes_and_names(self):
        plan = dict(provider="SCB", statisticalRegions="NUTS2")
        labels = dict(annual.STATISTICAL_REGIONS)
        codes = {"Region": list(labels)}
        categories = {"Region": dict(label=labels)}
        annual.validate_scope("emissions", plan, codes, categories)
        labels["SE11"] = "Stockholms län"
        with self.assertRaisesRegex(ValueError, "statistical region"):
            annual.validate_scope("emissions", plan, codes, categories)

        plan["statisticalRegions"] = "RIKS"
        labels = {f"RIKS{i}": name for i, name in enumerate(labels.values(), 1)}
        categories = {"Region": dict(label=labels)}
        codes = {"Region": list(labels)}
        annual.validate_scope("output", plan, codes, categories)
        codes["Region"].pop()
        with self.assertRaisesRegex(ValueError, "statistical region"):
            annual.validate_scope("output", plan, codes, categories)

    def test_sliced_national_row_must_be_the_swedish_total(self):
        plan = dict(provider="SCB", nationalCode="SE", slice={"Region": ["SE"]})
        codes = {"Region": ["SE", "SE11"]}
        categories = {"Region": dict(label={"SE": "Riket", "SE11": "Stockholm"})}
        annual.validate_scope("jobs", plan, codes, categories)
        plan["slice"]["Region"] = ["SE11"]
        with self.assertRaisesRegex(ValueError, "national coverage"):
            annual.validate_scope("jobs", plan, codes, categories)

    def test_local_ordinals_are_checked_against_the_county_identity(self):
        self.assertEqual(self.labels["3"], "01  Stockholms län")
        annual.validate_scope("aid", self.plan, self.codes, self.categories)
        self.labels["3"], self.labels["4"] = self.labels["4"], self.labels["3"]
        with self.assertRaisesRegex(ValueError, "county"):
            annual.validate_scope("aid", self.plan, self.codes, self.categories)

    def test_combined_county_and_municipality_table_checks_each_selected_county(self):
        axis = "Folkbokföring län/kommun"
        labels = {
            str(3 + 9 * i): f"{code} {official}"
            for i, (code, (_, official)) in enumerate(annual.COUNTIES.items())
        }
        codes = {axis: list(labels)}
        plan = dict(provider="CSN", countyAxis=axis, slice=codes)
        categories = {axis: dict(label=labels)}
        annual.validate_scope("aid", plan, codes, categories)
        labels["12"] = "0114 Upplands Väsby"
        with self.assertRaisesRegex(ValueError, "county"):
            annual.validate_scope("aid", plan, codes, categories)

    def test_swedish_total_cannot_replace_a_county(self):
        self.plan["slice"][self.axis][0] = "2"
        with self.assertRaisesRegex(ValueError, "county"):
            annual.validate_scope("aid", self.plan, self.codes, self.categories)

    def test_production_areas_exclude_the_repeated_national_total(self):
        labels = {**annual.PRODUCTION_AREAS, "90": "Riket"}
        codes = {"Region": list(labels)}
        categories = {"Region": {"label": labels}}
        plan = dict(
            provider="SCB",
            productionAreas=True,
            slice={"Region": list(annual.PRODUCTION_AREAS)},
        )
        annual.validate_scope("farms", plan, codes, categories)
        plan["slice"]["Region"].append("90")
        with self.assertRaisesRegex(ValueError, "production areas"):
            annual.validate_scope("farms", plan, codes, categories)

    def test_official_county_name_must_match_the_survey_code(self):
        labels = {
            code: f"{code} {official}"
            for code, (_, official) in annual.COUNTIES.items()
        }
        codes = {"Län": ["00", *labels]}
        categories = {"Län": {"label": {"00": "00 Nationellt", **labels}}}
        plan = dict(
            provider="FOHM",
            countyAxis="Län",
            officialCountyNames=True,
            slice={"Län": list(labels)},
        )
        annual.validate_scope("care", plan, codes, categories)
        categories["Län"]["label"]["01"] = labels["03"]
        with self.assertRaisesRegex(ValueError, "county"):
            annual.validate_scope("care", plan, codes, categories)

    def test_school_survey_keeps_the_county_code_in_each_series(self):
        import json

        counties = {"00": "00 Riket"}
        counties.update(
            {
                code: f"{code} {official}"
                for code, (_, official) in annual.COUNTIES.items()
            }
        )

        def axis(labels):
            return dict(
                category=dict(index={k: i for i, k in enumerate(labels)}, label=labels)
            )

        dimensions = {
            "Region": axis(counties),
            "ContentsCode": axis({"EliminatedValue": "Share"}),
            "År": axis({"2021-2022": "2021-2022"}),
        }
        plan = dict(
            provider="FOHM",
            countyAxis="Region",
            publisher="Test",
            period="school",
            measureUnits={"EliminatedValue": "percent"},
            dimensions=list(dimensions),
            slice={"Region": list(annual.COUNTIES)},
        )
        table = dict(
            id=list(dimensions),
            size=[22, 1, 1],
            dimension=dimensions,
            source="Test",
            label="Survey",
            value=list(range(22)),
        )
        table["class"] = "dataset"
        rows = list(annual.jsonstat("survey", plan, json.dumps(table), {}))
        self.assertEqual(len({r["id"] for r in rows}), 21)
        self.assertEqual(rows[0]["id"], "survey:01")
        self.assertEqual(rows[0]["points"][0]["year"], 2022)
        self.assertEqual(rows[0]["points"][0]["value"], 1)

    def test_accented_half_year_label_is_specific_to_the_published_grant_table(self):
        plan = dict(provider="CSN", period="halfYear")
        labels = {"Kalenderhalvår": dict(label={"13": "2021 hálvår 2"})}
        args = plan, "Kalenderhalvår", ["13"], labels
        self.assertEqual(
            annual.time_columns("CSN-SURGSVA01a", *args), {"2": [(0, 2021)]}
        )
        with self.assertRaisesRegex(ValueError, "invalid half year"):
            annual.time_columns("another", *args)


class SupplierReports(unittest.TestCase):
    report = (
        "kopare(T);verifikationsnummer;datum;belopp\n"
        "Landskrona stad;A;2022-12-30;1 250,45\n"
        "Landskrona stad;A;2023-01-03;-0,10\n"
    )

    def test_signed_sum_includes_prior_entries_and_excludes_the_footer(self):
        raw = (self.report + ";;;1 250,35\n").encode("utf-8-sig")
        self.assertEqual(
            annual_local.supplier_totals(raw, 2023),
            {
                "Net amount": 1250.35,
                "Negative lines": 1,
                "Lines": 2,
                "Outside report year": 1,
            },
        )

    def test_missing_incorrect_or_repeated_total_is_rejected(self):
        for footer in ("", ";;;1 250,34\n", ";;;1 250,35\n;;;1 250,35\n"):
            with self.subTest(footer=footer), self.assertRaises(ValueError):
                annual_local.supplier_totals((self.report + footer).encode(), 2023)


if __name__ == "__main__":
    unittest.main()
