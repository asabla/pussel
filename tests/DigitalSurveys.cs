using Microsoft.AspNetCore.TestHost;
using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task CollectionSizesCountIndexedRecordsOnlyAtCapture()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("HeritageCollections"));
        Assert.Null(response["errors"]);
        var data = response["data"]!;
        Assert.Contains(data["discover"]!["edges"]!.AsArray(), hit =>
            (string)hit!["node"]!["concept"]!["key"]! == "heritageCollections");
        var sweden = data["sweden"]!;
        var collections = sweden["culture"]!["collectionSizes"]!;
        Assert.Equal(423, (int)collections["aeroseum"]!["value"]!);
        Assert.Equal(25469, (int)collections["flygvapenmuseum"]!["value"]!);
        Assert.Equal("records", (string)collections["arsenalen"]!["unit"]!);
        var rows = sweden["compare"]!["rows"]!;
        Assert.Equal("NO_OBSERVATION", (string)rows[0]!["readings"]![0]!["status"]!);
        Assert.Equal(423, (int)rows[1]!["readings"]![0]!["value"]!);
    }

    [Fact]
    public async Task CareStandardsHaveDistinctTotalsAndOverlappingAreas()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("CareSpecifications"));
        Assert.Null(response["errors"]);
        var data = response["data"]!;
        Assert.Contains(data["discover"]!["edges"]!.AsArray(), hit =>
            (string)hit!["node"]!["concept"]!["key"]! == "careStandards");
        var coverage = data["sweden"]!["health"]!["specificationCoverage"]!;
        Assert.Equal(83, (int)coverage["total"]!["value"]!);
        Assert.Equal(72, (int)coverage["medicines"]!["value"]!);
        Assert.Equal(2, (int)coverage["nursing"]!["value"]!);
        Assert.Equal("CC0 1.0", (string)coverage["total"]!["source"]!["licence"]!);
    }

    [Fact]
    public async Task BothForecastHorizonsUseTheSamePopulationBaseYear()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("PopulationOutlook"));
        Assert.Null(response["errors"]);
        var data = response["data"]!;
        Assert.Contains(data["discover"]!["edges"]!.AsArray(), hit =>
            (string)hit!["node"]!["path"]! == "sweden.demography.populationOutlook");
        var population = data["sweden"]!["demography"]!;
        Assert.Contains("99,072", (string)population["populationBands"]!["description"]!);
        var projections = population["populationForecast"]!;
        Assert.Equal(10633801, (int)projections["in2030"]!["value"]!);
        Assert.Equal(10776368, (int)projections["in2035"]!["value"]!);
        Assert.Equal(2988, (int)population["ageProfile"]!["centenarians"]!["value"]!);
    }

    [Fact]
    public async Task GenerativeToolEstimatesKeepPeopleSharesAndMarginsSeparate()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("GenerativeTools"));
        Assert.Null(response["errors"]);
        var data = response["data"]!;
        Assert.Contains(data["discover"]!["edges"]!.AsArray(), hit =>
            (string)hit!["node"]!["concept"]!["key"]! == "generativeTools");
        var sweden = data["sweden"]!;
        var adoption = sweden["digitalInclusion"]!["generativeAdoption"]!;
        Assert.Equal(3161100, (int)adoption["people"]!["value"]!);
        Assert.Equal(42, (int)adoption["share"]!["value"]!);
        Assert.Equal("percentage points", (string)adoption["margin"]!["unit"]!);
        var rows = sweden["compare"]!["rows"]!;
        Assert.Equal(28, (int)rows[0]!["readings"]![0]!["value"]!);
        Assert.Equal(42, (int)rows[1]!["readings"]![0]!["value"]!);
        Assert.Equal(2, (int)rows[1]!["readings"]![1]!["value"]!);
    }
}
