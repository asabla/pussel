using Microsoft.AspNetCore.TestHost;
using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task TaxableIncomeAndPayrollKeepTheirOwnPublishersAndScales()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("TaxAndPayroll"));
        Assert.Null(response["errors"]);
        var comparison = response["data"]!["sweden"]!["compare"]!;
        Assert.Equal(2025, (int)comparison["latestCommonYear"]!);
        var columns = comparison["columns"]!;
        Assert.Equal("Skatteverket", (string)columns[0]!["series"]!["source"]!["publisher"]!);
        Assert.Equal("SCB", (string)columns[2]!["series"]!["source"]!["publisher"]!);
        var last = comparison["rows"]![6]!;
        Assert.Equal(2025, (int)last["year"]!);
        var readings = last["readings"]!;
        Assert.Equal("SEK", (string)readings[0]!["unit"]!);
        Assert.Equal(11067563900, (double)readings[1]!["value"]! - (double)readings[0]!["value"]!);
        Assert.Equal("billion SEK", (string)readings[2]!["unit"]!);
        Assert.Equal(2396.2, (double)readings[2]!["value"]!);
    }

    [Fact]
    public async Task GreenAccessUsesTheSameDistanceAcrossBothLocalitySizeGroups()
    {
        var sweden = await QueryWithDiscovery("NearbyGreenAreas", "urbanGreenSpace");
        var access = sweden["landUse"]!["localityGreenAccess"]!;
        Assert.Equal(99, (double)access["uppsala"]!["value"]!);
        Assert.Equal(100, (double)access["lund"]!["value"]!);
        var ekero = SelectedFact(sweden, "smallerLocality");
        Assert.Equal("%", (string)ekero["unit"]!);
        Assert.Equal(100, (double)ekero["value"]!);
    }

    [Fact]
    public async Task SurveyYearAndLocalityBoundaryCanDiffer()
    {
        var sweden = await QueryWithDiscovery("PopulationBoundaries", "settlements");
        var density = sweden["landUse"]!["compareLocalityDensity"]!["uppsala"]!;
        Assert.Equal(3856, (double)density["value"]!);
        Assert.Equal("persons per km²", (string)density["unit"]!);
        var residents = SelectedFact(sweden, "earlierBoundary");
        Assert.Equal("persons", (string)residents["unit"]!);
        Assert.Equal(166074, (double)residents["value"]!);
    }

    [Fact]
    public async Task PublishedPopulationTotalSurvivesDisclosureAdjustmentsToAgeGroups()
    {
        var sweden = await QueryWithDiscovery("LocalAgeGroups", "ageStructure");
        var ages = sweden["demography"]!["urbanAgeGroups"]!;
        Assert.Equal(33922, (double)ages["young"]!["value"]!);
        Assert.Equal(116354, (double)ages["workingAge"]!["value"]!);
        Assert.Equal(31608, (double)ages["older"]!["value"]!);
        Assert.Equal(181881, (double)SelectedFact(sweden, "total")["value"]!);
    }

    [Fact]
    public async Task WarningDecisionsKeepMediansSeparateFromCaseCounts()
    {
        var sweden = await QueryWithDiscovery("NotificationDelays", "sanctionProcessing");
        var medians = sweden["incomeSupport"]!["noticeProcessing"]!;
        Assert.Equal(18, (double)medians["funds"]!["value"]!);
        Assert.Equal(24, (double)medians["review"]!["value"]!);
        var cases = SelectedFact(sweden, "volume");
        Assert.Equal("notifications", (string)cases["unit"]!);
        Assert.Equal(125642, (double)cases["value"]!);
    }

    [Fact]
    public async Task HousingTransferExceptionsRemainSeparateFromThePublishedTotal()
    {
        var sweden = await QueryWithDiscovery("HousingCompanyTransfers", "publicHousingTransfers");
        var transfers = sweden["housing"]!["housingTransfers"]!;
        Assert.Equal("CC BY 4.0", (string)transfers["total"]!["source"]!["licence"]!);
        Assert.Equal(704214, (double)transfers["total"]!["value"]!);
        Assert.Equal(2982, (double)transfers["disallowed"]!["value"]!);
        Assert.Equal(473848, (double)transfers["exempt"]!["value"]!);
        Assert.Equal(616389, (double)SelectedFact(sweden, "previous")["value"]!);
    }

    [Fact]
    public async Task TheThirdForecastAndAssessmentKeepTheirFullKronaAmounts()
    {
        var sweden = await QueryWithDiscovery("TaxBaseOutcome", "incomeAssessment");
        var comparison = sweden["taxation"]!["taxBaseComparison"]!;
        Assert.Equal(2758675735600, (double)comparison["forecast"]!["value"]!);
        Assert.Equal(2772046619500, (double)comparison["assessed"]!["value"]!);
        Assert.Equal(342922773300, (double)SelectedFact(sweden, "county")["value"]!);
    }

    [Fact]
    public async Task CountyEnergyUseDistinguishesTheConsumerFromTheEnergyCarrier()
    {
        var sweden = await QueryWithDiscovery("EnergyCarriers", "territorialEnergy");
        var consumption = sweden["energy"]!["countyEndUse"]!;
        Assert.Equal(12076825, (double)consumption["electricity"]!["value"]!);
        Assert.Equal(5351327, (double)consumption["heat"]!["value"]!);
        var houses = SelectedFact(sweden, "houses");
        Assert.Equal("MWh", (string)houses["unit"]!);
        Assert.Equal(3045353, (double)houses["value"]!);
    }

    [Fact]
    public async Task RemainingYearsAtAgeSixtyFiveRespectEducationAndSex()
    {
        var sweden = await QueryWithDiscovery("RemainingLife", "longevity");
        var remaining = sweden["lifeExpectancy"]!["laterLife"]!;
        Assert.Equal(22.01, (double)remaining["women"]!["value"]!);
        Assert.Equal(19.74, (double)remaining["men"]!["value"]!);
        Assert.Equal(23.89, (double)SelectedFact(sweden, "postSecondary")["value"]!);
    }

    [Fact]
    public async Task UniversityFollowUpSeparatesCombinedActivityFromWorkOrStudyAlone()
    {
        var sweden = await QueryWithDiscovery("UniversityTransitions", "degreeOutcomes");
        var activity = sweden["higherEducation"]!["graduateFirstYear"]!;
        Assert.Equal(40960, (double)activity["working"]!["value"]!);
        Assert.Equal(2530, (double)activity["studying"]!["value"]!);
        Assert.Equal(7955, (double)SelectedFact(sweden, "both")["value"]!);
    }
}
