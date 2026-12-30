using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task MonthlyFlowKeepsIndependentStationCoverage()
    {
        var sweden = await QueryWithDiscovery("MonthlyStreamflow", "streamflow");
        var water = sweden["water"]!;
        var gauges = water["monthlyRiverFlow"]!["classifications"]!["edges"]!.AsArray();
        Assert.Equal("Niemisel", (string)Assert.Single(gauges)!["node"]!["value"]!);

        var may = water["springDischarge"]!["niemisel"]!;
        Assert.Equal(117, (double)may["value"]!);
        Assert.Equal("CC BY 4.0", (string)may["source"]!["licence"]!);
        var june = SelectedFact(sweden, "june");
        Assert.Equal(44.1, (double)june["value"]!);
        Assert.Equal("m³/s", (string)june["unit"]!);

        var august = Assert.Single(sweden["august"]!["edges"]!.AsArray())!["node"]!;
        Assert.Equal(43.3, (double)august["fact"]!["value"]!);
        Assert.Equal("NO_OBSERVATION", (string)august["nextYear"]!["status"]!);
        Assert.Null(august["nextYear"]!["value"]);
    }

    [Fact]
    public async Task WaterMonitoringCountsSitesWithinEachProgramme()
    {
        var sweden = await QueryWithDiscovery("MonitoringProgrammes", "environmentalMonitoring");
        var sites = sweden["environment"]!["waterMonitoringNetwork"]!;
        Assert.Equal(8438, (int)sites["groundwater"]!["value"]!);
        Assert.Equal(10492, (int)sites["marine"]!["value"]!);
        Assert.Equal(30256, (int)sites["fish"]!["value"]!);
        Assert.Equal(39887, (int)sites["inland"]!["value"]!);
        Assert.Equal("sites", (string)sites["inland"]!["unit"]!);
    }

    [Fact]
    public async Task RecruitmentSharesAndMarginsUseTheSameReportingQuarter()
    {
        var sweden = await QueryWithDiscovery("HiringTargets", "recruitmentOutcomes");
        var results = sweden["work"]!["recruitmentResults"]!;
        Assert.Equal(76, (int)results["met"]!["value"]!);
        Assert.Equal(24, (int)results["missed"]!["value"]!);
        var margin = SelectedFact(sweden, "margin");
        Assert.Equal(1, (int)margin["value"]!);
        Assert.Equal("percentage points", (string)margin["unit"]!);
    }

    [Fact]
    public async Task ImmediateOpeningsAreASubsetOfTheTotal()
    {
        var sweden = await QueryWithDiscovery("ImmediateOpenings", "staffDemand");
        var openings = sweden["work"]!["openingsByAvailability"]!;
        Assert.Equal(114700, (int)openings["total"]!["value"]!);
        Assert.Equal(78200, (int)openings["immediate"]!["value"]!);
        Assert.Equal(6800, (int)SelectedFact(sweden, "margin")["value"]!);
    }

    [Fact]
    public async Task GrossAndNetHousingRevenueRemainSeparatelySelectable()
    {
        var sweden = await QueryWithDiscovery("ApartmentFinances", "apartmentAccounts");
        var costs = sweden["housing"]!["apartmentOperatingCosts"]!;
        Assert.Equal(331, (int)costs["cooperatives"]!["value"]!);
        Assert.Equal(360, (int)costs["privateOwners"]!["value"]!);
        Assert.Equal(704, (int)SelectedFact(sweden, "gross")["value"]!);
        Assert.Equal(701, (int)SelectedFact(sweden, "net")["value"]!);
        Assert.Equal("SEK per m²", (string)SelectedFact(sweden, "net")["unit"]!);
    }

    [Fact]
    public async Task ResearchSpendingDistinguishesThePurposeOfCommissionedWork()
    {
        var sweden = await QueryWithDiscovery("PublicResearchObjectives", "commissionedResearch");
        var spending = sweden["researchAndDevelopment"]!["publicResearchOrders"]!;
        Assert.Equal(1752, (int)spending["health"]!["value"]!);
        Assert.Equal(1268, (int)spending["environment"]!["value"]!);
        Assert.Equal(2194, (int)spending["energy"]!["value"]!);
    }

    [Fact]
    public async Task YoungMembersAreCountedAtTheEndOfTheParliamentaryTerm()
    {
        var sweden = await QueryWithDiscovery("YoungMemberTerms", "termCompletion");
        var young = sweden["elections"]!["youngMemberTerms"]!;
        Assert.Equal(24, (int)young["completed"]!["value"]!);
        Assert.Equal(1, (int)young["resigned"]!["value"]!);
    }

    [Fact]
    public async Task LibrarySurveyUncertaintyIsMeasuredInPercentagePoints()
    {
        var sweden = await QueryWithDiscovery("LibrarySurveyUncertainty", "residentExperience");
        var uncertainty = sweden["publicOpinion"]!["libraryUncertainty"]!;
        Assert.Equal(0.9, (double)uncertainty["print"]!["value"]!);
        Assert.Equal(2, (double)uncertainty["digital"]!["value"]!);
        Assert.Equal("percentage points", (string)uncertainty["digital"]!["unit"]!);
    }
}
