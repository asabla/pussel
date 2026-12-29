using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task StudentAidAndOpeningDebtUseTheSameCountyLabels()
    {
        var sweden = await QueryWithDiscovery("StudyAidByCounty", "studySupport");
        var finance = sweden["studentFinance"]!;
        var counties = finance["annualDomesticAidLevelByCounty"]!["classifications"]!["edges"]!.AsArray();
        Assert.Equal(21, counties.Count);
        Assert.Equal(78468, (int)finance["countyStudyAid"]!["skane"]!["value"]!);
        Assert.Equal(239130, (int)sweden["studentDebt"]!["countyBorrowers"]!["skane"]!["value"]!);
        var readings = sweden["compare"]!["rows"]![1]!["readings"]!;
        Assert.Equal(6112.7, (double)readings[0]!["value"]!);
        Assert.Equal("SEK million", (string)readings[0]!["unit"]!);
        Assert.Equal(78468, (int)readings[1]!["value"]!);
    }

    [Fact]
    public async Task CountySchoolSurveyUsesTheEndingYearAndSelectedPopulation()
    {
        var sweden = await QueryWithDiscovery("PupilWellbeing", "learningEnvironment");
        var stress = sweden["schoolLife"]!["schoolStressByArea"]!;
        Assert.Equal(50, (int)stress["stockholm"]!["value"]!);
        Assert.Equal(31, (int)stress["vasterbotten"]!["value"]!);
        var answers = sweden["compare"]!["rows"]![0]!["readings"]!;
        Assert.Equal(44, (int)answers[0]!["value"]!);
        Assert.Equal(7, (int)answers[1]!["value"]!);
    }

    [Fact]
    public async Task CountyGreenSpaceEstimateKeepsBothConfidenceLimits()
    {
        var sweden = await QueryWithDiscovery("ChildGreenSpace", "outdoorLife");
        var green = sweden["environmentalHealth"]!["childGreenSpace"]!;
        Assert.Equal(96.4, (double)green["skane"]!["value"]!);
        var limits = sweden["compare"]!["rows"]![0]!["readings"]!;
        Assert.Equal(95.7, (double)limits[0]!["value"]!);
        Assert.Equal(97.2, (double)limits[1]!["value"]!);
    }

    [Fact]
    public async Task PurchasesLessRedemptionsMatchNetSavingForTheQuarter()
    {
        var sweden = await QueryWithDiscovery("FundSaving", "investmentFunds");
        var funds = sweden["finance"]!["yearEndFundSaving"]!;
        var purchases = (int)funds["purchases"]!["value"]!;
        var redemptions = (int)funds["redemptions"]!["value"]!;
        Assert.Equal(90385, purchases - redemptions);
        var readings = sweden["compare"]!["rows"]![1]!["readings"]!;
        Assert.Equal(purchases - redemptions, (int)readings[0]!["value"]!);
        Assert.Equal(8839906, (int)readings[1]!["value"]!);
        Assert.Equal(19426, (int)sweden["finance"]!["fourthQuarterPremiums"]!["nonLife"]!["value"]!);
    }

    [Fact]
    public async Task InvestmentPositionsAreDistinctFromQuarterlyFlows()
    {
        var sweden = await QueryWithDiscovery("ExternalPosition", "internationalPositions");
        var finance = sweden["finance"]!;
        Assert.Equal(3975.8, (double)finance["yearEndPosition"]!["net"]!["value"]!);
        var balance = finance["fourthQuarterCurrentAccount"]!["balance"]!;
        Assert.Equal(72.7, (double)balance["value"]!);
        Assert.Equal("billion SEK", (string)balance["unit"]!);
    }

    [Fact]
    public async Task StaffingExpectationsStaySeparateFromObservedQuarterlyProductivity()
    {
        var sweden = await QueryWithDiscovery("StaffingPlans", "staffingExpectations");
        var plans = sweden["work"]!["springStaffing"]!;
        Assert.Equal(46, (int)plans["stable"]!["value"]!);
        Assert.Equal(3, (int)plans["increase"]!["value"]!);
        var economy = sweden["economy"]!;
        Assert.Equal(1.6, (double)economy["fourthQuarterProductivity"]!["services"]!["value"]!);
        Assert.Equal(-2.7, (double)economy["decemberProducerPrices"]!["producer"]!["value"]!);
    }

    [Fact]
    public async Task HeatInputsPreserveFuelGapsAndEmissionUnits()
    {
        var sweden = await QueryWithDiscovery("HeatAndEmissions", "industrialActivity");
        var inputs = sweden["energy"]!["fourthQuarterHeat"]!;
        Assert.Equal(1036, (int)inputs["wasteHeat"]!["value"]!);
        var emissions = sweden["climate"]!["householdAirEmissions"]!;
        Assert.Equal("kilotonnes CO2e", (string)emissions["greenhouse"]!["unit"]!);
        Assert.Equal("tonnes", (string)emissions["fineParticles"]!["unit"]!);
        var rows = sweden["compare"]!["rows"]!;
        Assert.Equal(2212, (int)rows[0]!["readings"]![0]!["value"]!);
        var missing = rows[1]!["readings"]![0]!;
        Assert.Null(missing["value"]);
        Assert.Equal("NO_OBSERVATION", (string)missing["status"]!);
    }

    [Fact]
    public async Task VotingIntentionsSeparateEstimatesFromPercentagePointMargins()
    {
        var sweden = await QueryWithDiscovery("TurnoutPlans", "partyPreferences");
        var plans = sweden["publicOpinion"]!["mayTurnoutPlans"]!;
        Assert.Equal(83.8, (double)plans["yes"]!["value"]!);
        var margin = sweden["compare"]!["rows"]![1]!["readings"]![0]!;
        Assert.Equal(1.2, (double)margin["value"]!);
        Assert.Equal("percentage points", (string)margin["unit"]!);
    }

    [Fact]
    public async Task SupplierReportsIncludeAdjustmentsDatedOutsideTheReportYear()
    {
        var sweden = await QueryWithDiscovery("SupplierReports", "purchasing");
        var report = sweden["publicAdministration"]!["landskronaInvoices"]!;
        Assert.Equal(111317, (int)report["lines"]!["value"]!);
        Assert.Equal(2528, (int)report["outside"]!["value"]!);
        Assert.Equal(1993607592.29, (double)report["amount"]!["value"]!, 2);
        Assert.Equal("CC BY 4.0", (string)report["amount"]!["source"]!["licence"]!);
        var previous = sweden["compare"]!["rows"]![0]!["readings"]![0]!;
        Assert.Equal(1773265688.79, (double)previous["value"]!, 2);
    }

    [Fact]
    public async Task ExerciseAndBathingSitesShareTheRecreationMap()
    {
        var sweden = await QueryWithDiscovery("OutdoorFacilities", "recreation");
        var sites = sweden["culture"]!["recreationLocations"]!["series"]!["edges"]![0]!["node"]!;
        Assert.Equal(4, (int)sites["locations"]!["totalCount"]!);
        Assert.Equal(12, (int)sweden["compare"]!["rows"]![0]!["readings"]![0]!["value"]!);
    }
}
