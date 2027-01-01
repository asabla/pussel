"""Small offline regression tests for the release importer."""

import sys
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "tools"))
import json

import annual
import annual_cases
import annual_connectivity
import annual_csv
import annual_programmes
import annual_public
import annual_services
import balancing
import export
import portal


class ProjectionTests(unittest.TestCase):
    def test_rent_schedule_keeps_value_year_separate_from_assessment_round(self):
        part = {
            "encoding": "latin1",
            "delimiter": ",",
            "quotedHeader": True,
            "header": ["Område", "Värdeår 1929", "Värdeår 1960"],
            "validFrom": "2016",
            "columns": {"1929": 1, "1960": 2},
            "areas": 2,
        }
        header = '"Område,""Värdeår 1929"",""Värdeår 1960"""'
        raw = (header + "\n123;X,800,1250\n456,900,1350").encode("latin1")
        with self.assertRaises(ValueError):
            annual_public.valuation_areas(raw, "2016", part)

        valid = raw.replace(b"123;X", b"123")
        bands = annual_public.valuation_areas(valid, "2016", part)
        self.assertEqual(bands, {"1929": [800, 900], "1960": [1250, 1350]})
        with self.assertRaises(ValueError):
            annual_public.valuation_areas(valid, "1929", part)
        with self.assertRaises(ValueError):
            annual_public.valuation_areas(valid.replace(b"1960", b"1970"), "2016", part)

    def test_grid_denominators_exclude_blanks_but_include_zero(self):
        header = "REL_ID;Variable;Year;Value"
        spec = {
            "header": header.split(";"),
            "urls": {"2024": "annual"},
            "indicators": {"Sh_tdtariffs": "Time-based tariffs"},
        }

        def counts(extra):
            report = [
                header,
                "REL01;Sh_tdtariffs;2024;1",
                "RER01;Sh_tdtariffs;2024;0",
                "RER02;Sh_tdtariffs;2024;0,25",
                extra,
            ]
            raw = json.dumps(["\n".join(report)])
            return list(annual_services.electricity_market(raw, spec))

        rows = counts("RER03;Sh_tdtariffs;2024;")
        self.assertEqual(
            {axes[1][1]: value for axes, _, _, value, _ in rows},
            {"Reporting": 2, "Positive": 1},
        )
        for extra in [
            "RER02;Sh_tdtariffs;2024;",
            "RER03;Sh_tdtariffs;2024;1,1",
            "RER03;Sh_tdtariffs;2023;0",
            "RER03;Sh_tdtariffs;2024;NaN",
        ]:
            with self.subTest(extra=extra), self.assertRaises(ValueError):
                counts(extra)
        with self.assertRaises(ValueError):
            annual_services.regional_response("No_DLR", "0.5")

    def test_valuation_medians_weight_each_distinct_area_once(self):
        part = {
            "encoding": "utf-8",
            "delimiter": ";",
            "header": ["Zone", "Start", "Value", "Unused"],
            "start": 1,
            "columns": {"Land": 2},
            "areas": 2,
            "optionalTail": True,
        }
        spec = {"files": {"2025": part}, "valuation": {"Land": "SEK"}}
        with tempfile.TemporaryDirectory() as directory:
            cache = Path(directory)

            def read(last):
                text = "Zone;Start;Value;Unused\n1 234;2025;1 000,5;\n" + last
                (cache / "land-2025").write_text(text)
                return list(annual_public.tax_reports(cache, "land", spec))

            rows = read("1235;2025;2 000,5")
            results = {axes[1][1]: (unit, value) for axes, unit, _, value, _ in rows}
            self.assertEqual(results["Median"], ("SEK", 1500.5))
            self.assertEqual(results["Areas"], ("areas", 2))
            for last in ["", "1234;2025;5", "1235;2024;5", "1235;2025", "1235;2025;-1"]:
                with self.subTest(last=last), self.assertRaises(ValueError):
                    read(last)

    def test_network_counts_reject_duplicate_units_and_incomplete_totals(self):
        header = "Year;REL_ID;Customer_cat;Num_all"
        spec = {
            "header": header.split(";"),
            "urls": {"2025": "annual"},
            "categories": {"Industry": "Industry", "Household": "Households"},
            "counts": {"Num_all": "All points"},
            "unit": "points",
        }

        def counts(extra):
            report = [header, "2025;A;Industry;5", "2025;A;Household;4", extra]
            raw = json.dumps(["\n".join(report)])
            return list(annual_services.electricity_market(raw, spec))

        totals = counts("2025;B;Industry;3")
        self.assertEqual([row[3] for row in totals], [4, 8])
        for extra in ["2025;A;Industry;5", "2024;B;Industry;5", "2025;B;Industry;"]:
            with self.subTest(extra=extra), self.assertRaises(ValueError):
                counts(extra)

    def test_public_claims_sum_cases_and_amounts_but_never_medians(self):
        header = "id;name;year;month;type;cases;total;median;principal;medianPrincipal"
        spec = {
            "report": "publicClaims",
            "header": header.split(";"),
            "encoding": "latin1",
            "months": {"1": "January"},
            "respondents": {"fysisk person": "Individual"},
        }
        raw = "\n".join(
            [
                header,
                "1;A;2025;1;Fysisk Person;1;300;300;240;240",
                "2;B;2025;1;Fysisk person;2;500;250;300;150",
            ]
        )
        rows = annual_cases.enforcement(raw.encode(), spec)
        self.assertEqual(
            {axes[-1][1]: (unit, value) for axes, unit, _, value, _ in rows},
            {
                "Cases": ("cases", 3),
                "Total claimed": ("SEK", 800),
                "Principal": ("SEK", 540),
            },
        )

    def test_multiline_auction_title_is_one_sale_at_the_paid_price(self):
        header = "type;title;asking;opening;delivery;method;place;closed;paid;shipping"
        spec = {
            "report": "auctionSales",
            "header": header.split(";"),
            "encoding": "latin1",
            "months": {"6": "June"},
        }
        raw = (
            header + '\nLot;"One\nlot";500;10;Collection;Online;Town;2025-06-30;450;No'
        )
        rows = annual_cases.enforcement(raw.encode(), spec)
        self.assertEqual(
            [(axes[0][1], year, unit, value) for axes, unit, year, value, _ in rows],
            [("June", 2025, "SEK", 450), ("June", 2025, "sales", 1)],
        )

    def test_tax_lines_use_only_final_national_individual_counts(self):
        header = "År;Län;Kommun;Typ av skattebetalare (fysiker);Genus;Debiteringsuppgifter;Antal;Belopp, kr"
        part = dict(
            encoding="utf-8", header=header.split(";"), category="Debiteringsuppgifter"
        )
        lines = {"Slutlig skatt": "Final tax"}
        national = "2024;Hela riket;;Fysiska personer (samtliga);"
        report = [
            national + "Alla;Slutlig skatt;3;1,23E+06",
            national + "Kvinnor;Slutlig skatt;2;1230000",
            national + "Män;Slutlig skatt;1;0",
        ]

        def read(rows):
            raw = "\n".join([header, *rows]).encode()
            return list(annual_public.national_tax_lines(raw, "2024", part, lines))

        local = report[0].replace("Hela riket;", "Stockholm;Solna")
        subset = report[0].replace("(samtliga)", "som ej deklarerat")
        results = read([local, subset, *report])
        self.assertEqual([cell[3] for cell in results], [3, 1230000, 2, 1230000, 1, 0])
        self.assertEqual([cell[1] for cell in results], ["number", "SEK"] * 3)
        for invalid in [
            report[:-1],
            [*report, report[0]],
            [report[0].replace("2024", "2023"), *report[1:]],
            [report[0].replace(";3;", ";-1;"), *report[1:]],
        ]:
            with self.subTest(rows=invalid):
                with self.assertRaises(ValueError):
                    read(invalid)

    def test_forecast_runs_cannot_replace_approved_returns(self):
        header = (
            "Län;Kommun;Genus;Körningstillfälle;Godkända deklarationer;Antal;Belopp, kr"
        )
        part = dict(
            encoding="utf-8",
            header=header.split(";"),
            category="Godkända deklarationer",
        )
        raw = (header + "\nHela riket;;Alla;Prognos 1;Lön;7;1200").encode()
        with self.assertRaisesRegex(ValueError, "final tax outcomes"):
            list(annual_public.national_tax_lines(raw, "2017", part, {"Lön": "Pay"}))

    def contribution_report(self, rows, **options):
        header = "Typ av skattebetalare;Genus;Avgift;Belopp före nedsättning;Belopp efter nedsättning;Nedsatt belopp;Antal"
        part = dict(
            encoding="utf-8",
            fees={"Allmän löneavgift": "Payroll levy"},
            header=header.split(";"),
            **options,
        )
        lines = [header]
        for sex, amounts in rows:
            lines.append(f"Fysiska personer;{sex};Allmän löneavgift;{amounts}")
        return annual_public.contribution_rows("\n".join(lines).encode(), part, "2024")

    def test_fee_reductions_preserve_zero_and_reconcile_by_sex(self):
        rows = [("Män", "4;4;0;0"), ("Alla", "9;6;3;1"), ("Kvinnor", "5;2;3;1")]
        report = self.contribution_report(rows)
        self.assertEqual(report["Payroll levy", "Men"], (4, 4, 0, 0))
        with self.assertRaisesRegex(ValueError, "Missing contribution breakdown"):
            self.contribution_report(rows[:-1])
        with self.assertRaisesRegex(ValueError, "Inconsistent contribution totals"):
            self.contribution_report(rows[:-1] + [("Kvinnor", "5;3;2;1")])
        with self.assertRaisesRegex(ValueError, "Inconsistent contribution reduction"):
            self.contribution_report(rows[:-1] + [("Kvinnor", "5;2;2;1")])

    def test_corrected_levy_publishes_only_the_reduction(self):
        report = self.contribution_report([("Alla", ";;23;")], levyCorrection=True)
        self.assertEqual(report, {("Payroll levy", "All"): (None, None, 23, None)})
        with self.assertRaisesRegex(ValueError, "Unexpected payroll levy correction"):
            self.contribution_report([("Alla", ";;-23;")], levyCorrection=True)

    def test_national_code_requires_the_country_label(self):
        plan = dict(provider="SCB", nationalCode="SE0")
        region = {"Region": ["SE0"]}
        labels = {"Region": {"label": {"SE0": "Sverige"}}}
        annual.validate_national_region("test", plan, region, labels)
        labels["Region"]["label"]["SE0"] = "Stockholm"
        with self.assertRaisesRegex(ValueError, "national total"):
            annual.validate_national_region("test", plan, region, labels)

    def test_survey_export_keeps_scale_and_population_when_a_margin_is_missing(self):
        group = dict(
            field="housingSurvey",
            dimensions=["Indicator", "Age", "Sex", "Statistic"],
            items=[
                dict(
                    id="count",
                    values=["Insured", "16+", "All", "People"],
                    unit="thousand people",
                ),
                dict(
                    id="margin",
                    values=["Insured", "16+", "All", "Count margin of error"],
                    unit="thousand people",
                ),
                dict(id="share", values=["Insured", "16+", "Women", "Share"], unit="%"),
            ],
        )
        series = {
            key: dict(sourceId="survey", points=[dict(year=2025, value=value)])
            for key, value in (("count", 120), ("margin", 4), ("share", 93))
        }

        topics = [dict(field="housing", groups=[group])]
        all_people, women = export.living_conditions_estimates(topics, series)
        self.assertEqual(all_people["people_thousands"], 120)
        self.assertEqual(all_people["margin_thousands"], 4)
        self.assertNotIn("share_pct", all_people)
        self.assertEqual(women["share_pct"], 93)
        self.assertNotIn("margin_pp", women)

    def test_poll_archive_credit_requires_the_reviewed_distribution(self):
        plan = dict(provider="SwedishPolls", publisher=None, layout={})
        uri = "https://github.com/MansMeg/SwedishPolls"
        url = "https://raw.githubusercontent.com/MansMeg/SwedishPolls/master/Data/Polls.csv"
        record = dict(
            publisher=None,
            licences=["https://creativecommons.org/publicdomain/zero/1.0/"],
            distributions=[dict(downloads=[url], accessUrls=[])],
        )
        source = dict(portalUri=uri, url=url)
        annual.verify_layout("polls", plan, source, {uri: record})
        self.assertEqual(source["publisher"], "SwedishPolls (MansMeg/SwedishPolls)")

        other = url.replace("Polls.csv", "Other.csv")
        record["distributions"][0]["downloads"] = [other]
        with self.assertRaisesRegex(ValueError, "unlinked distribution"):
            annual.verify_layout("polls", plan, source, {uri: record})

        source["url"] = other
        with self.assertRaisesRegex(ValueError, "unrecognised polling archive"):
            annual.verify_layout("polls", plan, source, {uri: record})

    def test_overseas_study_year_must_match_the_published_label(self):
        periods = {"Studieår": {"label": {"2024": "2024", "2025": "2024"}}}
        self.assertEqual(
            [2024], annual.observation_years("CSN", "Studieår", ["2024"], periods)
        )
        with self.assertRaisesRegex(ValueError, "Unexpected study year"):
            annual.observation_years("CSN", "Studieår", ["2025"], periods)

    def test_survey_share_changes_and_margins_use_percentage_points(self):
        metric = dict(
            axis="status",
            labourSurvey=True,
            units={"share": "percent", "count": "thousand persons"},
        )
        for statistic in ("O_DATA", "O_FEL_NIVÅ", "O_FÖR_ÅR", "O_FEL_ÅR"):
            expected = "percent" if statistic == "O_DATA" else "percentage points"
            self.assertEqual(
                annual.metric_unit(metric, dict(status="share", TypData=statistic)),
                expected,
            )
            self.assertEqual(
                annual.metric_unit(metric, dict(status="count", TypData=statistic)),
                "thousand persons",
            )

    def test_reduced_payments_require_year_end_dates(self):
        axis = "Skuldberäkningsdatum"
        categories = {axis: {"label": {"0": "2025-12-31", "1": "2025-01-01"}}}
        self.assertEqual(
            annual.observation_years("CSN", axis, ["0"], categories, "repaymentReview"),
            [2025],
        )
        with self.assertRaises(ValueError):
            annual.observation_years("CSN", axis, ["1"], categories, "repaymentReview")

    def test_student_debt_uses_january_labels_instead_of_position_codes(self):
        axis = "Skuldberäkningsdatum"
        labels = {"1": "2010-01-01", "2": "2011-01-01"}
        categories = {axis: {"label": labels}}
        self.assertEqual(
            annual.observation_years("CSN", axis, ["2", "1"], categories),
            [2011, 2010],
        )
        labels["1"] = "2010-12-31"
        with self.assertRaisesRegex(ValueError, "reference date"):
            annual.observation_years("CSN", axis, ["1"], categories)

    def test_mapped_units_must_match_the_publication(self):
        plan = {"provider": "SCB", "publishedUnits": {"A": "Antal"}}
        codes = {"ContentsCode": ["A"]}
        categories = {"ContentsCode": {"unit": {"A": {"base": "Andel"}}}}
        with self.assertRaisesRegex(ValueError, "publication units"):
            annual.validate_scope("sample", plan, codes, categories)

    def test_maternity_screening_requires_the_national_total(self):
        codes = {"Landsting": ["00", "01"]}
        categories = {"Landsting": {"label": {"00": "Riket", "01": "Stockholm"}}}
        plan = {"provider": "SCB", "slice": {"Landsting": ["00"]}}
        annual.validate_scope("care", plan, codes, categories)
        plan["slice"]["Landsting"] = ["01"]
        with self.assertRaisesRegex(ValueError, "national maternity"):
            annual.validate_scope("care", plan, codes, categories)

    def test_broadband_requires_national_rows_and_explicit_units(self):
        from unittest.mock import patch

        header = {
            "A": "Bas",
            "B": "Aggregerat på",
            "C": "Område",
            "D": "Årtal",
            "E": "Sverige",
            "I": "Har 10 Mbit/s",
        }
        spec = dict(
            sheets=[
                dict(index=2, base="hushåll", population="Households", headers=header)
            ],
            year="D",
            country="E",
            metrics={"I": "10 Mbit/s"},
        )
        row = dict(A="hushåll", B="riksnivå", C="total", D="2025", E="Sverige")
        with patch.object(annual_connectivity, "sheet") as sheet:

            def read(token):
                sheet.return_value = [(1, header), (2, dict(row, I=token))]
                return list(annual_connectivity.networks(b"", spec))

            self.assertEqual(read("0.875")[0][3], 87.5)
            self.assertEqual(read("0")[0][3], 0)
            self.assertEqual(read("n.a."), [])
            with self.assertRaises(ValueError):
                read("1.01")
            row["B"] = "kommun"
            with self.assertRaises(ValueError):
                read("1")

    def test_workbook_distribution_requires_published_link(self):
        url = "https://statistik.pts.se/report.xlsx"
        link = "https://view.officeapps.live.com/op/view.aspx?src=https%253A%252F%252Fstatistik.pts.se%252Freport.xlsx"
        self.assertTrue(annual_connectivity.workbook_link(url, [link]))
        self.assertFalse(annual_connectivity.workbook_link(url + "2", [link]))
        self.assertFalse(
            annual_connectivity.workbook_link(
                url, [link.replace("live.com", "example.org")]
            )
        )

    def test_digital_survey_keeps_person_counts_and_matches_margins_by_population(self):
        group = dict(
            field="digitalCompetence",
            dimensions=["Skill", "Population", "Sex", "Statistic"],
            items=[
                dict(
                    id="count",
                    values=["Basic", "16–24 years", "All", "People"],
                    unit="persons",
                ),
                dict(
                    id="margin",
                    values=["Basic", "16–24 years", "All", "People margin of error"],
                    unit="persons",
                ),
                dict(
                    id="share",
                    values=["Basic", "25–34 years", "All", "Share"],
                    unit="%",
                ),
            ],
        )
        topics = [dict(field="digitalInclusion", groups=[group])]
        series = {
            key: dict(sourceId="survey", points=[dict(year=2025, value=value)])
            for key, value in [("count", 12000), ("margin", 200), ("share", 0)]
        }

        younger, older = export.digital_estimates(topics, series)
        self.assertEqual(younger["people"], 12000)
        self.assertEqual(younger["margin_people"], 200)
        self.assertNotIn("share_pct", younger)
        self.assertEqual(older["share_pct"], 0)
        self.assertNotIn("margin_people", older)

    def test_digital_survey_rejects_counts_scaled_to_thousands(self):
        group = dict(
            field="onlinePurchases",
            dimensions=["Product", "Population", "Sex", "Statistic"],
            items=[
                dict(
                    id="count",
                    values=["Music", "16–24 years", "All", "People"],
                    unit="thousand people",
                )
            ],
        )
        topics = [dict(field="commerce", groups=[group])]
        with self.assertRaisesRegex(ValueError, "Unexpected People unit"):
            list(export.digital_estimates(topics, {}))

    def test_age_adjustment_is_distinct_from_workplace_adjustment(self):
        population = dict(
            field="crowdingByArea", dimensions=["Area", "Adjustment", "Sex"]
        )
        support = dict(
            field="adjustmentProvision",
            dimensions=["Adjustment", "Statistic"],
            items=[dict(id="share", values=["Hours", "Share"], unit="%")],
        )
        topics = [
            dict(field="housing", groups=[population]),
            dict(field="disabilityAndWork", groups=[support]),
        ]
        series = dict(share=dict(sourceId="survey", points=[dict(year=2025, value=16)]))

        rows = list(export.participation_estimates(topics, series))
        self.assertEqual(len(rows), 1)
        self.assertEqual(
            rows[0]["path"], "sweden.disabilityAndWork.adjustmentProvision"
        )
        self.assertEqual(rows[0]["share_pct"], 16)

    def test_survey_margins_stay_with_their_population_and_year(self):
        group = dict(
            field="unmetNeeds",
            dimensions=["Disability", "Statistic"],
            items=[
                dict(id="share", values=["With", "Share"], unit="%"),
                dict(
                    id="margin",
                    values=["With", "Share margin"],
                    unit="percentage points",
                ),
                dict(id="comparison", values=["Without", "Share"], unit="%"),
            ],
        )
        topics = [dict(field="healthEquity", groups=[group])]

        def readings(first, second):
            return dict(
                sourceId="survey",
                points=[dict(year=2024, value=first), dict(year=2025, value=second)],
            )

        series = dict(
            share=readings(0, 10),
            margin=readings(None, 2),
            comparison=readings(None, 4),
        )
        rows = list(export.participation_estimates(topics, series))
        self.assertEqual(
            [
                (
                    json.loads(row["categories"])["Disability"],
                    row["year"],
                    row["share_pct"],
                    row.get("margin_pp"),
                )
                for row in rows
            ],
            [
                ("With", 2024, 0, None),
                ("With", 2025, 10, 2),
                ("Without", 2025, 4, None),
            ],
        )
        self.assertEqual(list(export.health_survey(topics, series)), [])

    def test_online_survey_excludes_blanks_per_question(self):
        spec = dict(
            encoding="utf8",
            header=[str(i) for i in range(39)],
            year=2022,
            ages={"": None, "85-94 år": "85+", "95 år eller äldre": "85+"},
            questions={"0": ["Online", {"Ja": "Yes", "Nej": "No"}]},
        )
        rows = [spec["header"]] + [
            [v] + [""] * 37 + [age]
            for v, age in [
                ("Ja", "85-94 år"),
                ("Ja", "95 år eller äldre"),
                ("", ""),
                ("Nej", ""),
            ]
        ]
        result = annual_connectivity.participation(
            "\n".join(";".join(r) for r in rows).encode(), spec
        )
        counts = {tuple(c[1] for c in axes): v for axes, _, _, v, _ in result}
        self.assertEqual(counts["Online", "All", "Answered"], 3)
        self.assertEqual(counts["Online", "85+", "Answered"], 2)
        self.assertNotIn(("Online", "85+", "No"), counts)

    def test_migration_overlap_is_rejected(self):
        def row(source, age):
            axes = [
                dict(dimension=k, code=v, label=v)
                for k, v in dict(
                    Alder=age,
                    UtInFlyttnLand="TOT",
                    Fodelselandgrupp="SAMT2",
                    Kon="1",
                    ContentsCode="Immigrations",
                ).items()
            ]
            return dict(
                sourceId=source,
                axes=axes,
                points=[dict(year=2025, value=3)],
                unit="moves",
            )

        with self.assertRaisesRegex(ValueError, "migration continuation"):
            annual.link_migration([row("TAB6039", "SAMA"), row("TAB6656", "TotSA")], [])

    def test_hourly_prices_preserve_repeated_hour_and_skip_quarters(self):
        spec = dict(header=list("abcdef"), encoding="utf8", zones={"SE1": "North"})
        header = "a;b;c;d;e;f\n"
        first = ";2024-10-27 02:00:00;00:00;SE1;-3;EUR-MWh\n"
        second = ";2024-10-27 02:00:00;01:00;SE1;5;EUR-MWh\n"
        quarter = ";2024-10-27 02:15:00;01:15;SE1;15;EUR-MWh\n"
        rows = annual_programmes.power_prices(
            (header + first + second + quarter).encode(), spec
        )
        prices = {coords[1][1]: value for coords, _, _, value, _ in rows}
        self.assertEqual(prices["Average price"], 1)
        self.assertEqual(prices["Negative prices"], 50)
        self.assertEqual(prices["Coverage"], round(200 / 8784, 6))
        with self.assertRaisesRegex(ValueError, "duplicate"):
            list(
                annual_programmes.power_prices((header + first + first).encode(), spec)
            )

    def test_purchasing_requires_matched_responses_and_correct_year(self):
        spec = dict(
            header=list("abcdefgh"),
            files={"2023": {"encoding": "utf8"}},
            units={"Respondents": "agencies", "Electronic invoices": "invoices"},
        )
        with tempfile.TemporaryDirectory() as tmp:
            path = Path(tmp) / "survey-2023"
            header = "a;b;c;d;e;f;g;h\n"
            path.write_text(header + "2023;A;;;10;8;;0\n2023;B;;;20;16;;ej svarat\n")
            rows = annual_programmes.procurement(Path(tmp), "survey", spec)
            self.assertEqual([r[3] for r in rows], [1, 8])
            path.write_text(header + "2024;A;;;10;8;;0\n")
            with self.assertRaisesRegex(ValueError, "year"):
                list(annual_programmes.procurement(Path(tmp), "survey", spec))

    def test_funding_calls_are_unique(self):
        call = {"Diarienummer": "A", "Publik": 1, "Publiceringsdatum": "2024-07-01"}
        with self.assertRaisesRegex(ValueError, "funding call"):
            list(annual_programmes.calls(json.dumps([call, call]), {}))

    def test_links(self):
        for link in [
            "file:///tmp/not-data",
            "https://user:pass@example.org",
            "https://example.org/a?api_key=x",
            "https://example.org/#/view?token=opaque",
            "https://example.org/a?query=a&%73ig=x",
        ]:
            self.assertFalse(portal.public_link(link))
        self.assertTrue(
            portal.public_link(
                "https://example.org/wms?service=wms&request=getcapabilities"
            )
        )

    def test_reject_dtd(self):
        with tempfile.TemporaryDirectory() as tmp:
            f = Path(tmp) / "bad.rdf"
            f.write_bytes(b'<!DOCTYPE rdf [<!ENTITY x "x">]><rdf/>')
            with self.assertRaisesRegex(ValueError, "DTD"):
                portal.project(f)

    def test_nonfinal_year_and_suppression(self):
        import json

        axes = {
            "Kalenderår": ["2024", "2025"],
            "Kön": ["women", "men"],
            "Antal personer": ["Antal personer"],
        }
        dims = {
            k: {
                "category": {
                    "index": dict(zip(v, range(len(v)))),
                    "label": dict(zip(v, v)),
                }
            }
            for k, v in axes.items()
        }
        d = {
            "class": "dataset",
            "label": "Test",
            "source": "CSN",
            "id": list(axes),
            "size": [2, 2, 1],
            "dimension": dims,
            "value": [11, 22, None, 0],
            "status": {"2": ".."},
        }
        plan = dict(provider="CSN", publisher="CSN", dimensions=list(axes))
        rows = list(annual.jsonstat("CSN-test", plan, json.dumps(d), {}))
        self.assertEqual(
            [[p["value"] for p in r["points"]] for r in rows], [[11, None], [22, 0]]
        )
        self.assertEqual(rows[0]["points"][1]["flag"], "..")
        d["value"].pop()
        with self.assertRaisesRegex(ValueError, "truncated"):
            list(annual.jsonstat("CSN-test", plan, json.dumps(d), {}))

    def test_inventory_uses_year_labels_and_preserves_original_offsets(self):
        import json

        years = "År (Femårsmedelvärde)"
        dims = {
            years: {
                "category": {
                    "index": {"2": 1, "1": 0, "3": 2},
                    "label": {"1": "1949", "2": "1950", "3": "1951"},
                }
            },
            "Tabellinnehåll": {
                "category": {
                    "index": {"X": 0, "Y": 1},
                    "label": {"X": "Avverkad areal", "Y": "Avverkad volym"},
                }
            },
        }
        plan = dict(
            provider="SLU",
            publisher="SLU",
            dimensions=list(dims),
            unit="million m³sk",
            slice={"Tabellinnehåll": ["Y"]},
        )
        raw = dict(
            label="Test",
            source="SLU",
            id=list(dims),
            size=[3, 2],
            dimension=dims,
            value=[1, 2, 3, 4, 5, 6],
        )
        raw["class"] = "dataset"
        (row,) = annual.jsonstat("inventory", plan, json.dumps(raw), {})
        self.assertEqual(
            [(p["year"], p["value"]) for p in row["points"]], [(1950, 4), (1951, 6)]
        )
        self.assertEqual(row["unit"], "million m³sk")
        plan["slice"]["Tabellinnehåll"] = ["Z"]
        with self.assertRaisesRegex(ValueError, "unknown category"):
            list(annual.jsonstat("inventory", plan, json.dumps(raw), {}))

    def test_csv_partitions_and_suppression(self):
        layout = dict(
            encoding="utf-8",
            delimiter=",",
            year=0,
            header=["year", "area", "value"],
            method="sum",
            notes=[],
            partitions=[1],
            metrics=[dict(column=2, unit="SEK", labels={"Measure": "Amount"})],
        )

        def project(body):
            raw = ("year,area,value\n" + body).encode()
            return list(annual_csv.project("csv", dict(csv=layout), raw, {}))

        (result,) = project(
            "2023,a,0\n2024,a,1.1\n2024,b,2.2\n2025,a,*\n2025,b,3\n2026,a,4"
        )
        self.assertEqual(
            [(p["year"], p["value"]) for p in result["points"]],
            [(2023, 0), (2024, 3.3), (2025, None)],
        )
        with self.assertRaisesRegex(ValueError, "duplicate partition"):
            project("2024,a,1\n2024,a,2")
        with self.assertRaisesRegex(ValueError, "truncated"):
            project("2024,a")
        layout["month"] = 1
        with self.assertRaisesRegex(ValueError, "partial year"):
            project("2024,1,1\n2024,2,2")

    def test_csv_rejects_reordered_columns(self):
        with self.assertRaisesRegex(ValueError, "unexpected columns"):
            list(
                annual_csv.project(
                    "csv",
                    dict(
                        csv=dict(
                            encoding="utf-8", delimiter=",", header=["year", "value"]
                        )
                    ),
                    b"value,year\n1,2024",
                    {},
                )
            )

    def test_published_national_indicator_only(self):
        spec = dict(indicator="example", unit="percent")

        def read(row, next_url=None):
            data = dict(values=[row], count=1, next_url=next_url, previous_url=None)
            return list(annual_services.kolada(json.dumps(data), spec))

        row = dict(
            kpi="example",
            municipality="0000",
            period=2024,
            values=[
                dict(gender="K", status="Privacy", isdeleted=False, value=42),
                dict(gender="M", status="", isdeleted=True, value=4),
                dict(gender="T", status="", isdeleted=False, value=0),
            ],
        )
        self.assertEqual(
            [(v, f) for *_, v, f in read(row)],
            [(None, "Privacy"), (None, "Deleted"), (0, None)],
        )
        self.assertEqual(read(dict(row, kpi="other")), [])
        with self.assertRaisesRegex(ValueError, "Sweden"):
            read(dict(row, municipality="0180"))
        with self.assertRaisesRegex(ValueError, "Incomplete"):
            read(row, "another page")

    def test_contract_prices_retain_term_zone_month_and_usage(self):
        spec = dict(
            header={"E": "fixed1", "F": "fixed3"},
            contracts={"E": "One year", "F": "Three years"},
        )
        row = dict(A="3", B="2017", C="January", D="20000", E="85.4", F="83.2")
        with patch.object(
            annual_public, "sheet", return_value=[(1, spec["header"]), (2, row)]
        ):
            one, three = annual_services.electricity_market(b"", spec)
            self.assertEqual(
                [axis[1] for axis in one[0]], ["SE3", "January", "20000", "One year"]
            )
            self.assertEqual(one[1:4], ("öre/kWh", 2017, 85.4))
            self.assertEqual(three[0][-1][1], "Three years")
            self.assertEqual(three[3], 83.2)
            row["C"] = "13"
            with self.assertRaisesRegex(ValueError, "month"):
                list(annual_services.electricity_market(b"", spec))

    def test_leave_excludes_future_ages_but_keeps_reported_zero_days(self):
        def cell(year, age):
            return dict(
                dimensions=dict(ar=str(year), alder=age, row_nr="1"),
                observations=dict(dgr=dict(rojd=False, value=0)),
            )

        cells = [
            cell(2013, "016"),
            cell(2013, "017"),
            cell(2014, "017"),
            cell(2025, "001"),
            cell(2025, "002"),
        ]
        spec = dict(
            fixed={},
            followUpYear=2025,
            measures={"dgr": ("Net days", "days per child")},
            axes={"alder": {c["dimensions"]["alder"]: "Age" for c in cells}},
        )
        rows = annual_services.insurance(json.dumps(cells), spec)
        self.assertEqual(
            [(axes[0][1], year, value) for axes, _, year, value, _ in rows],
            [("016", 2013, 0), ("017", 2014, 0), ("001", 2025, 0)],
        )

    def test_allowance_aliases_are_excluded_and_years_must_match(self):
        with tempfile.TemporaryDirectory() as directory:
            cache = Path(directory)
            report = cache / "travel-2025"
            spec = dict(
                header=["year", "place", "code", "amount"],
                files={"2025": dict(encoding="utf-8")},
            )
            header = "year;place;code;amount\n"
            report.write_text(
                header + "2025;Burma;;Se Myanmar\n2025;Kongo\u00a0(Brazzaville);CG;500"
            )
            (rate,) = annual_public.travel_allowances(cache, "travel", spec)
            self.assertEqual(rate[0][0][1], "Kongo (Brazzaville)")
            self.assertEqual(rate[1:4], ("SEK per day", 2025, 500))
            report.write_text(header + "2024;Finland;FI;500")
            with self.assertRaisesRegex(ValueError, "year"):
                list(annual_public.travel_allowances(cache, "travel", spec))

    def test_reporting_days_preserve_leap_day_and_the_published_september_dates(self):
        dates = {
            "2024-02-29": "2024-02-29",
            "2024-03-01": "2024-03-01",
            "20224-09-02": "2024-09-02",
            "2025-03-01": "2025-03-01",
        }
        columns = annual.surveillance_days("FOHM-acov19DAG", list(dates), dates)
        self.assertEqual(columns["0229"], [(0, 2024)])
        self.assertEqual(columns["0301"], [(1, 2024), (3, 2025)])
        self.assertEqual(columns["0902"], [(2, 2024)])

        with self.assertRaisesRegex(ValueError, "invalid reporting date"):
            annual.surveillance_days("other", list(dates), dates)
        with self.assertRaisesRegex(ValueError, "invalid reporting date"):
            annual.surveillance_days(
                "FOHM-acov19DAG", ["20224-09-09"], {"20224-09-09": "2024-09-09"}
            )
        dates["2024-09-02"] = "2024-09-02"
        with self.assertRaisesRegex(ValueError, "duplicate reporting date"):
            annual.surveillance_days("FOHM-acov19DAG", list(dates), dates)

    def test_surveillance_weeks_follow_the_season_ending_in_the_selected_year(self):
        plan = dict(provider="FOHM", period="surveillanceSeason")
        weeks = [*range(27, 54), *range(1, 27)]
        index = {f"W{week:02}": offset for offset, week in enumerate(weeks)}
        categories = {
            "Vecka": dict(
                index=index, label={f"W{week:02}": f"Vecka {week}" for week in weeks}
            ),
            "Säsong": dict(label={"2024-2025": "2024-2025"}),
        }

        def seasons():
            return annual.time_columns(
                "reports", plan, "Säsong", ["2024-2025"], categories
            )

        self.assertEqual(seasons(), {None: [(0, 2025)]})
        index["W53"], index["W01"] = index["W01"], index["W53"]
        with self.assertRaisesRegex(ValueError, "season boundary"):
            seasons()
        with self.assertRaisesRegex(ValueError, "period length"):
            annual.period_end("surveillanceSeason", "2023-2025", "2023-2025")

    def test_sickness_starts_check_the_combined_diagnosis_before_using_a_subtotal(self):
        layout = dict(
            fixed={},
            axes={
                "diagnoskapitel_kod": {"F00-F99": "Mental and behavioural disorders"},
                "diagnosavsnitt_kod": {"F40-F48": "Stress and related disorders"},
                "diagnos_kod": {"ALL_F40-F48": "All in F40-F48"},
            },
            diagnosisPath=True,
            measures={"antal": ["Starts", "cases"]},
        )
        dimensions = dict(
            row_nr="1",
            ar="2025",
            diagnoskapitel_kod="F00-F99",
            diagnosavsnitt_kod="F40-F48",
            diagnos_kod="ALL_F40-F48",
            kap_avs_dia="F00-F99/F40-F48/ALL",
        )
        cell = dict(
            dimensions=dimensions, observations=dict(antal=dict(value=42, rojd=False))
        )
        (subtotal,) = annual_services.insurance(json.dumps([cell]), layout)
        self.assertEqual(subtotal[1:4], ("cases", 2025, 42))
        dimensions["kap_avs_dia"] = "F00-F99/F40-F48/F43"
        with self.assertRaisesRegex(ValueError, "diagnosis hierarchy"):
            list(annual_services.insurance(json.dumps([cell]), layout))

    def test_insurance_excludes_regional_cells_and_suppresses_values(self):
        layout = dict(
            fixed={"lan_kod": "ALL"},
            axes={"sex": {"ALL": "All"}},
            measures={"n": ["Recipients", "persons"]},
        )
        plan = dict(provider="FK", layout=layout)

        def row(year, region, hidden, value):
            return dict(
                dimensions=dict(row_nr="1", ar=str(year), lan_kod=region, sex="ALL"),
                observations=dict(n=dict(value=value, rojd=hidden)),
            )

        cells = [
            row(2024, "ALL", True, 77),
            row(2023, "01", False, 12),
            row(2023, "ALL", False, 0),
        ]
        (result,) = annual_services.project("example", plan, json.dumps(cells), {})
        self.assertEqual(
            result["points"],
            [
                dict(year=2023, value=0, flag=None),
                dict(year=2024, value=None, flag="Suppressed"),
            ],
        )
        with self.assertRaisesRegex(ValueError, "duplicate year"):
            list(
                annual_services.project(
                    "example", plan, json.dumps(cells + [cells[-1]]), {}
                )
            )

    def test_grid_year_country_and_fraction(self):
        layout = dict(
            urls={"2024": "sample"},
            measures={"share": ["Customer share", "1+", "percent"]},
        )

        def read(row):
            return list(
                annual_services.grid(json.dumps(["Year;Country;share\n" + row]), layout)
            )

        self.assertEqual(read("2024;Sweden;,452")[0][-2], 45.2)
        for row in ["2023;Sweden;,452", "2024;Other;,452", "2024;Sweden;45,2"]:
            with self.assertRaises(ValueError):
                read(row)

    def test_lodging_totals_ignore_local_rows_and_unreported_capacity(self):
        spec = dict(
            header=["place", "year", "type", "beds", "visits"],
            encoding="utf-8",
            national=0,
            year=1,
            kind=2,
            kinds={"Camping": "Camping", "Hotell": "Hotels"},
            metrics=[
                ["Occupied beds", "bed nights", 3],
                ["Domestic arrivals", "arrivals", 4],
            ],
        )
        raw = b"place;year;type;beds;visits\nLocal;2025;Hotell;25;12\nRiket;2025;Camping;0;0\n"
        rows = list(annual_public.accommodation(raw, spec))
        self.assertEqual(len(rows), 1)
        self.assertEqual(rows[0][1:4], ("arrivals", 2025, 0))
        with self.assertRaisesRegex(ValueError, "columns"):
            list(annual_public.accommodation(raw.replace(b"beds", b"rooms"), spec))

    def test_monthly_stays_preserve_seasons_and_reject_misdated_counts(self):
        spec = dict(
            header=["place", "year", "type", "month", "period", "nights"],
            encoding="utf-8",
            national=0,
            year=1,
            kind=2,
            month=3,
            period=4,
            kinds={"Hotell": "Hotels"},
            metrics=[["Nights", "nights", 5]],
        )
        raw = (
            b"place;year;type;month;period;nights\n"
            b"Riket;2025;Hotell;01;2025-01;0\n"
            b"Local;2025;Hotell;01;2025-01;12\n"
            b"Riket;2025;Hotell;07;2025-07;38\n"
        )
        cells = list(annual_public.accommodation(raw, spec))
        self.assertEqual(
            [(axes[1], value) for axes, _, _, value, _ in cells],
            [(("Month", "01", "01"), 0), (("Month", "07", "07"), 38)],
        )
        for bad in (b"07;2024-07", b"13;2025-13", b"01;2025-07"):
            with self.assertRaisesRegex(ValueError, "accommodation month"):
                list(annual_public.accommodation(raw.replace(b"07;2025-07", bad), spec))

    def test_licence_must_cover_the_selected_housing_workbook(self):
        attribution = "https://creativecommons.org/licenses/by/4.0/"
        restricted = "https://creativecommons.org/licenses/by-nc/4.0/"
        report = "https://example.org/housing.xlsx"
        record = dict(
            publisher="Boverket",
            licences=[attribution, restricted],
            distributions=[
                dict(downloads=[report], accessUrls=[], licences=[attribution]),
                dict(
                    downloads=[report + "?next"], accessUrls=[], licences=[restricted]
                ),
            ],
        )
        plan = dict(
            provider="Boverket",
            publisher="Boverket",
            layout=dict(housingTransfers=True),
        )
        source = dict(portalUri="housing", url=report)
        annual.verify_layout("transfers", plan, source, {"housing": record})
        source["url"] += "?next"
        with self.assertRaisesRegex(ValueError, "distribution requires CC BY"):
            annual.verify_layout("transfers", plan, source, {"housing": record})

    def test_capacity_averages_count_both_deliveries_in_the_repeated_hour(self):
        header = "id;local;utc;zone;product;direction;price;currency;volume;unit"
        spec = dict(
            encoding="utf-8", header=header.split(";"), capacityMarket="automatic"
        )
        rows = [
            header,
            "1;2025-10-26T02:00;2025-10-26T00:00;SE2;automatic;down;10;EUR-MW;70;MW",
            "2;2025-10-26T02:00;2025-10-26T01:00;SE2;automatic;down;20;EUR-MW;30;MW",
        ]
        raw = "\n".join(rows).encode()
        facts = list(balancing.capacity(raw, spec))
        self.assertEqual(
            [(r[1], r[3]) for r in facts], [("hours", 2), ("EUR/MW", 15), ("MW", 50)]
        )
        for old, new in [
            (b"01:00", b"00:00"),
            (b";30;MW", b";-30;MW"),
            (b";20;EUR", b";NaN;EUR"),
            (b";MW", b";MWh"),
            (b"automatic", b"manual"),
        ]:
            with self.subTest(change=new), self.assertRaises(ValueError):
                list(balancing.capacity(raw.replace(old, new), spec))

    def test_each_withholding_column_must_cover_all_incomes_once(self):
        header = "year;column;lower;upper;rate"
        part = dict(
            encoding="utf-8",
            header=header.split(";"),
            columns=["1", "2"],
            earlierYears=["2019"],
        )
        spec = dict(schedules=True, files={"2020": part})
        report = (
            f"{header}\n2019;1;0;;5\n2020;1;0;99;10\n2020;2;0;;30\n2020;1;100;;20\n"
        )
        with tempfile.TemporaryDirectory() as tmp:
            cache = Path(tmp)
            path = cache / "rates-2020"
            path.write_text(report)
            facts = list(annual_public.tax_reports(cache, "rates", spec))
            self.assertEqual(
                [(r[2], r[3]) for r in facts], [(2020, 10), (2020, 30), (2020, 20)]
            )
            for old, new in [
                ("100;;20", "101;;20"),
                ("100;;20", "99;;20"),
                ("100;;20", "100;200;20"),
                ("2019", "2021"),
                (";;30", ";;101"),
                ("2020;2;0;;30\n", ""),
            ]:
                path.write_text(report.replace(old, new))
                with (
                    self.subTest(change=new),
                    self.assertRaisesRegex(ValueError, "withholding"),
                ):
                    list(annual_public.tax_reports(cache, "rates", spec))

    def test_domestic_allowance_ignores_destination_dependent_foreign_rates(self):
        spec = dict(
            encoding="utf-8",
            header=["duration", "domestic", "foreign"],
            years=[2016, 2017],
            amounts={"day": "Full day"},
        )
        raw = b"duration;domestic;foreign\nday;220 kr;normal rate\n"
        rows = list(annual_public.tax_table(raw, spec))
        self.assertEqual([(r[2], r[3]) for r in rows], [(2016, 220), (2017, 220)])
        with self.assertRaisesRegex(ValueError, "category"):
            list(annual_public.tax_table(raw + b"day;100 kr;other\n", spec))

    def test_withholding_gaps_do_not_extend_the_preceding_band(self):
        spec = dict(
            encoding="utf-8",
            header=["year", "lower", "upper", "rate"],
            gaps=[["2018", 616001, 616600]],
            lumpSum=True,
        )
        raw = b"year;lower;upper;rate\n2018;0;616000;30\n2018;616601;;40\n"
        rows = list(annual_public.tax_table(raw, spec))
        self.assertEqual([row[0][0][1] for row in rows], ["0–616000", "616601+"])
        for endpoint in (b"616602", b"616000", b"616001"):
            with self.assertRaisesRegex(ValueError, "withholding band"):
                list(annual_public.tax_table(raw.replace(b"616601", endpoint), spec))

    def test_third_forecast_uses_its_heading_even_when_earlier_rounds_exist(self):
        header = "Län;År;Beskattningsbar inkomst Prognos 1;Beskattningsbar inkomst Prognos 3;Beskattningsbar inkomst Slutligt utfall"
        file = dict(header=header.split(";"), encoding="utf-8")
        spec = dict(
            taxBase=True,
            files={"2023": file},
            areas={"Riket": "Sweden"},
            excluded="Partial",
        )
        report = f"{header}\nRiket;2023;802;1 001 kr;1010\nPartial;2023;1;2;3\n"
        with tempfile.TemporaryDirectory() as tmp:
            cache = Path(tmp)
            path = cache / "base-2023"
            path.write_text(report)
            rows = list(annual_public.tax_reports(cache, "base", spec))
            self.assertEqual([row[3] for row in rows], [1001, 1010])
            path.write_text(report.replace("Partial", "Riket"))
            with self.assertRaisesRegex(ValueError, "tax base area"):
                list(annual_public.tax_reports(cache, "base", spec))

    def test_december_balances_require_consistent_signed_subtotals(self):
        rows = {
            1: {"A": "Saldo efter avstämning. Milj.kr."},
            4: {"A": "År: 2024", "B": "Månad: 12"},
        }
        for start, label, factor in [
            (6, "Fysiska personer:", 3),
            (10, "varav för Löntagare", 1),
            (14, "varav för Näringsidkare", 2),
            (19, "Offentliga myndigheter:", 4),
            (24, "Juridiska personer:", 5),
            (29, "Samtliga:", 12),
        ]:
            rows[start] = {"A": label}
            rows[start + 1] = {"A": "Överskott", "B": str(factor)}
            rows[start + 2] = {"A": "Underskott", "B": str(-0.1 * factor)}
            rows[start + 3] = {"A": "Netto", "B": str(0.9 * factor)}

        def balances():
            return list(annual_public.account_balances(rows, "2024"))

        cells = balances()
        self.assertEqual(len(cells), 18)
        self.assertIn(
            annual_public.cell(
                dict(Category="All", Statistic="Net"), 2024, "SEK", 10_800_000
            ),
            cells,
        )
        rows[4]["B"] = "Månad: 11"
        with self.assertRaisesRegex(ValueError, "December"):
            balances()
        rows[4]["B"] = "Månad: 12"
        rows[32]["B"] = "10.9"
        with self.assertRaisesRegex(ValueError, "net balance"):
            balances()
        rows[30]["B"] = "12.1"
        with self.assertRaisesRegex(ValueError, "total balances"):
            balances()

    def test_tax_assessments_verify_each_report_and_respect_its_year(self):
        files = {
            "2023": dict(
                url="https://example.org/file", portalUri="urn:report", encoding="utf-8"
            )
        }
        header = "year;area;local;item;population;corporations;sex;people;amount"
        spec = dict(
            files=files,
            header=header.split(";"),
            items={"Lön": "Wages"},
            sex={"Alla": "All"},
        )
        row = "2023;Hela riket;;Lön;Fysiska personer (samtliga);;Alla;10;1,23E+5"
        with tempfile.TemporaryDirectory() as tmp:
            cache = Path(tmp)
            part = cache / "report-2023"
            part.write_text(
                header + "\n" + row + "\n" + row.replace("Hela riket", "Regional")
            )
            raw = annual_public.build_index(files, cache, "report")
            plan = dict(provider="Skatteverket", layout=spec)
            rows = list(annual_services.project("report", plan, raw, {}, cache))
            self.assertEqual([r["points"][0]["value"] for r in rows], [10, 123000])
            part.write_text(header + "\n" + row.replace("2023", "2022"))
            with self.assertRaisesRegex(ValueError, "Unverified"):
                list(annual_services.project("report", plan, raw, {}, cache))
            with self.assertRaisesRegex(ValueError, "year mismatch"):
                list(annual_public.assessments(cache, "report", spec))

    def test_cached_workbook_cells_require_reviewed_headers(self):
        from io import BytesIO
        from zipfile import ZipFile

        content = BytesIO()
        with ZipFile(content, "w") as archive:
            archive.writestr("xl/sharedStrings.xml", "<sst><si><t>River</t></si></sst>")
            archive.writestr(
                "xl/worksheets/sheet1.xml",
                """<worksheet>
                <row r="1"><c r="A1" t="s"><v>0</v></c></row>
                <row r="2"><c r="A2" t="s"><v>0</v></c><c r="B2"><v>2024</v></c>
                <c r="C2"><v>0.42</v></c><c r="D2"/></row></worksheet>""",
            )
        block = dict(
            index=1,
            anchors={"A1": "River"},
            start=2,
            year="B",
            columns=[["C", "Index", "index"], ["D", "Sites", "count"]],
        )

        def read():
            return list(
                annual_public.workbook(content.getvalue(), dict(sheets=[block]))
            )

        self.assertEqual([cell[1:4] for cell in read()], [("index", 2024, 0.42)])
        block["anchors"]["A1"] = "Lake"
        with self.assertRaisesRegex(ValueError, "layout changed"):
            read()


if __name__ == "__main__":
    unittest.main()
