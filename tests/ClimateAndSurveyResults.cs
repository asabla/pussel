using System.Text.Json.Nodes;
using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    private static JsonNode SelectedFact(JsonNode sweden, string selection)
    {
        var edge = Assert.Single(sweden[selection]!["edges"]!.AsArray());
        return edge!["node"]!["fact"]!;
    }

    [Fact]
    public async Task ParticleBoardProductionAlternativesAndTransportKeepTheirDenominator()
    {
        var sweden = await QueryWithDiscovery("ConstructionFactors", "constructionFootprint");
        var board = sweden["environment"]!["boardProduction"]!;
        Assert.Equal(0.39, (double)board["typical"]!["value"]!);
        Assert.Equal(0.488, (double)board["conservative"]!["value"]!);
        Assert.Equal("CC BY 4.0", (string)board["typical"]!["source"]!["licence"]!);

        var transport = SelectedFact(sweden, "transport");
        Assert.Equal(0.0629, (double)transport["value"]!);
        Assert.Equal("kg CO₂e/kg", (string)transport["unit"]!);
    }

    [Fact]
    public async Task SurveysReportSampleCoverageBySpecies()
    {
        var sweden = await QueryWithDiscovery("WildlifeRecords", "wildlifeSurveyCoverage");
        var seals = sweden["marineWildlife"]!["sealSamples"]!;
        Assert.Equal(142, (int)seals["grey"]!["value"]!);
        Assert.Equal(36, (int)seals["harbour"]!["value"]!);
        Assert.Equal(17, (int)seals["ringed"]!["value"]!);
        var mussels = SelectedFact(sweden, "shellfish");
        Assert.Equal(150, (int)mussels["value"]!);
        Assert.Equal("records", (string)mussels["unit"]!);
    }

    [Fact]
    public async Task GraduateEmploymentUsesOneFollowUpYearForBothPeriods()
    {
        var sweden = await QueryWithDiscovery("VocationalEmployment", "vocationalOutcomes");
        var survey = sweden["adultEducation"]!["graduateEmployment"]!;
        Assert.Equal(23362, (int)survey["graduates"]!["value"]!);
        Assert.Equal(75, (int)survey["before"]!["value"]!);
        Assert.Equal(81, (int)survey["after"]!["value"]!);
        var margin = SelectedFact(sweden, "margin");
        Assert.Equal(1, (int)margin["value"]!);
        Assert.Equal("percentage points", (string)margin["unit"]!);
    }

    [Fact]
    public async Task FormDownloadsUseTheSameAgeBandInBothWaves()
    {
        var sweden = await QueryWithDiscovery("OnlineForms", "onlinePublicServices");
        var survey = sweden["digitalInclusion"]!;
        Assert.Equal(96, (int)survey["publicServiceUse"]!["users"]!["value"]!);
        Assert.Equal(46, (int)SelectedFact(sweden, "downloads")["value"]!);
        Assert.Equal(50, (int)survey["previous"]!["share"]!["value"]!);
        Assert.Equal(46, (int)survey["current"]!["share"]!["value"]!);
        Assert.Equal(2, (int)survey["current"]!["margin"]!["value"]!);
    }

    [Fact]
    public async Task FoodBudgetSharesDistinguishIncomeDeciles()
    {
        var sweden = await QueryWithDiscovery("HouseholdFood", "consumerSpending");
        Assert.Equal(15.2, (double)SelectedFact(sweden, "lowest")["value"]!);
        Assert.Equal(12.8, (double)SelectedFact(sweden, "highest")["value"]!);
    }

    [Fact]
    public async Task SettlementCountsMatchTheSinglePublishedPopulationTotalFor2025()
    {
        var sweden = await QueryWithDiscovery("SettlementPopulation", "settlements");
        var population = sweden["landUse"]!["settlementPopulation"]!;
        Assert.Equal(9328428, (int)population["urban"]!["value"]!);
        Assert.Equal(1277101, (int)population["rural"]!["value"]!);
        Assert.Equal(10605529, (int)SelectedFact(sweden, "total")["value"]!);
    }

    [Fact]
    public async Task NationalAnimalCountsAreDistinctFromHoldingsAndPerFarmEstimates()
    {
        var sweden = await QueryWithDiscovery("LivestockCounts", "farming");
        var farms = sweden["agriculture"]!;
        Assert.Equal("farming", (string)farms["livestockNumbers"]!["concept"]!["key"]!);
        Assert.Equal("farmStructure", (string)farms["herdSizeHoldings"]!["concept"]!["key"]!);
        Assert.Equal("farmAccounts", (string)farms["livestockPerFarm"]!["concept"]!["key"]!);
        var cattle = farms["livestockTotals"]!["cattle"]!;
        Assert.Equal(1559725, (int)cattle["value"]!);
        Assert.Equal("animals", (string)cattle["unit"]!);
    }
}
