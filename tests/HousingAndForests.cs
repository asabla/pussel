using Microsoft.AspNetCore.TestHost;
using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task DesignValuesKeepTheirEditionAndPublishedCoordinates()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("WinterDesign"));
        Assert.Null(response["errors"]);
        var data = response["data"]!;
        Assert.Contains(data["discover"]!["edges"]!.AsArray(), hit =>
            (string)hit!["node"]!["concept"]!["key"]! == "winterDesign");

        var housing = data["sweden"]!["housing"]!;
        var reference = housing["winterReference"]!;
        Assert.Equal(-29.4, (double)reference["kirunaOneDay"]!["value"]!);
        Assert.Equal(-25.1, (double)reference["kirunaSevenDays"]!["value"]!);
        Assert.Equal("Boverket", (string)reference["kirunaOneDay"]!["source"]!["publisher"]!);

        var results = housing["winterDesignTemperatures"]!["series"]!["edges"]!.AsArray();
        var abisko = Assert.Single(results)!["node"]!;
        Assert.Equal(2022, (int)abisko["latest"]!["year"]!);
        Assert.Equal(-15.1, (double)abisko["latest"]!["value"]!);
        var place = Assert.Single(abisko["locations"]!["edges"]!.AsArray())!["node"]!;
        Assert.Equal("Abisko", (string)place["name"]!);
        Assert.Equal(68.3557, (double)place["latitude"]!);
        Assert.Equal(18.8206, (double)place["longitude"]!);
    }

    [Fact]
    public async Task HousingComparisonMatchesSurveyWavesAndPreservesConfidenceLimits()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("HousingAndHeat"));
        Assert.Null(response["errors"]);
        var sweden = response["data"]!["sweden"]!;
        var rents = sweden["housing"]!["rentSurvey"]!;
        Assert.Equal(1474, (int)rents["annual"]!["value"]!);
        Assert.Equal("SEK/m²", (string)rents["annual"]!["unit"]!);
        Assert.Equal("percentage points", (string)rents["changeMargin"]!["unit"]!);
        Assert.Equal(1.242, (double)sweden["propertyMarket"]!["reassessment"]!["industrialRatio"]!["value"]!);

        var heat = sweden["environmentalHealth"]!["indoorHeat"]!;
        Assert.Equal(9.2, (double)heat["houses"]!["value"]!);
        Assert.Equal(20.2, (double)heat["flats"]!["value"]!);
        Assert.Equal(19.4, (double)heat["flatLower"]!["value"]!);
        Assert.Equal(20.9, (double)heat["flatUpper"]!["value"]!);
        Assert.Equal("NO_OBSERVATION", (string)sweden["environmentalHealth"]!["gap"]!["flats"]!["status"]!);

        var comparison = sweden["compare"]!;
        Assert.Equal(2023, (int)Assert.Single(comparison["commonYears"]!.AsArray())!);
        var firstYear = comparison["rows"]![0]!;
        Assert.Equal(2015, (int)firstYear["year"]!);
        Assert.Equal("NO_OBSERVATION", (string)firstYear["readings"]![0]!["status"]!);
        Assert.Equal(14.7, (double)firstYear["readings"]![2]!["value"]!);
        var columns = comparison["columns"]!.AsArray();
        Assert.Equal(2, columns.Select(c => (string)c!["series"]!["source"]!["publisher"]!).Distinct().Count());
    }

    [Fact]
    public async Task ForestEstimatesDistinguishProtectedLandAndVegetationLayers()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("ForestConditions"));
        Assert.Null(response["errors"]);
        var sweden = response["data"]!["sweden"]!;
        var ecology = sweden["forestEcology"]!;
        Assert.Equal(28.3, (double)ecology["woodHabitat"]!["inside"]!["value"]!);
        Assert.Equal(9.9, (double)ecology["woodHabitat"]!["outside"]!["value"]!);
        Assert.Equal(63.2, (double)ecology["vegetationLayers"]!["bottom"]!["value"]!);
        var forestry = sweden["forestry"]!;
        Assert.Equal("trees/ha", (string)forestry["treeDensity"]!["outside"]!["unit"]!);
        Assert.Equal("m³sk/ha/year", (string)forestry["siteProductivity"]!["inside"]!["unit"]!);
    }

    [Fact]
    public async Task ClimateDiscoveryLeadsToTheEducationBreakdown()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("ClimateAndAccess"));
        Assert.Null(response["errors"]);
        var data = response["data"]!;
        Assert.Contains(data["discover"]!["edges"]!.AsArray(), hit =>
            (string)hit!["node"]!["path"]! == "sweden.climate.climateResponsesByGroup"
            && (string)hit["node"]!["concept"]!["key"]! == "climateAttitudes");

        var sweden = data["sweden"]!;
        Assert.Equal(29.2, (double)sweden["climate"]!["concernByEducation"]!["higher"]!["value"]!);
        var health = sweden["environmentalHealth"]!;
        Assert.Equal(95.2, (double)health["greenAccess"]!["withDisability"]!["value"]!);
        Assert.Equal(17.7, (double)health["weeklySymptoms"]!["headache"]!["value"]!);
    }
}
