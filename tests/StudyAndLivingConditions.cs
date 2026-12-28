using Microsoft.AspNetCore.TestHost;
using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task SeriesSearchPrefersTheNamedSeriesWithTheExactTitle()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, """
            { sweden {
                net: findSeries(search: "WIND power", first: 1) { edges { node { selector unit } } }
                output: findSeries(search: "Wind turbine output", first: 1) { edges { node { selector unit } } }
            } }
            """);
        Assert.Null(response["errors"]);

        var sweden = response["data"]!["sweden"]!;
        var net = sweden["net"]!["edges"]![0]!["node"]!;
        Assert.Equal("{named: WIND_POWER}", (string)net["selector"]!);
        Assert.Equal("GWh", (string)net["unit"]!);

        var output = sweden["output"]!["edges"]![0]!["node"]!;
        Assert.Equal("{named: WIND_OUTPUT}", (string)output["selector"]!);
        Assert.Equal("MWh", (string)output["unit"]!);
    }

    [Fact]
    public async Task StudyComparisonPreservesProvidersAndUnits()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("StudentPathways"));
        Assert.Null(response["errors"]);
        var data = response["data"]!;
        Assert.Contains(data["discover"]!["edges"]!.AsArray(), hit =>
            (string)hit!["node"]!["path"]! == "sweden.adultEducation.programmeApplicants"
            && (string)hit["node"]!["concept"]!["key"]! == "vocationalTraining");

        var comparison = data["sweden"]!["compare"]!;
        var columns = comparison["columns"]!.AsArray();
        Assert.Equal(3, columns.Select(c => (string)c!["series"]!["source"]!["publisher"]!).Distinct().Count());
        Assert.Equal("%", (string)columns[2]!["series"]!["unit"]!);

        var year = comparison["rows"]![2]!;
        Assert.Equal(2025, (int)year["year"]!);
        var readings = year["readings"]!;
        Assert.Equal(104552, (int)readings[0]!["value"]!);
        Assert.Equal(639477, (int)readings[1]!["value"]!);
        Assert.Equal(5, (int)readings[2]!["value"]!);
    }

    [Fact]
    public async Task BiographiesUseTheEditionYearAndKeepUnknownGender()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("DictionaryCoverage"));
        Assert.Null(response["errors"]);
        var data = response["data"]!;
        Assert.Contains(data["discover"]!["edges"]!.AsArray(), hit =>
            (string)hit!["node"]!["concept"]!["key"]! == "biographicalCoverage");

        var culture = data["sweden"]!["culture"]!;
        var edition = culture["biographies"]!;
        Assert.Equal("Riksarkivet", (string)edition["people"]!["source"]!["publisher"]!);
        Assert.Equal(7652, (int)edition["people"]!["value"]!);
        Assert.Equal(52, (int)edition["unspecified"]!["value"]!);
        Assert.Equal(1754, (int)edition["families"]!["value"]!);
        Assert.Equal("NO_OBSERVATION", (string)culture["later"]!["people"]!["status"]!);
    }

    [Fact]
    public async Task PovertyMeasuresKeepDifferentThresholdsAndDurations()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("IncomeThresholds"));
        Assert.Null(response["errors"]);
        var sweden = response["data"]!["sweden"]!;
        var poverty = sweden["householdEconomy"]!["povertyIndicators"]!;
        Assert.Equal(11.3, (double)poverty["relative"]!["value"]!);
        Assert.Equal(7.1, (double)poverty["persistentRelative"]!["value"]!);
        Assert.Equal(3.2, (double)poverty["basicNeeds"]!["value"]!);
        Assert.Equal(1.3, (double)poverty["persistentBasicNeeds"]!["value"]!);
        Assert.Equal(5, sweden["compare"]!["rows"]!.AsArray().Count);
    }

    [Fact]
    public async Task HistoricalHarvestAndPowerOutputRetainPublishedUnitsAndGaps()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("PowerAndCrops"));
        Assert.Null(response["errors"]);
        var sweden = response["data"]!["sweden"]!;
        var energy = sweden["energy"]!;
        Assert.Equal(4146592, (int)energy["generationMix"]!["solar"]!["value"]!);
        Assert.Equal("NO_OBSERVATION", (string)energy["beforeSolar"]!["solar"]!["status"]!);

        var wheat = sweden["agriculture"]!["historicalWinterWheat"]!;
        Assert.Equal(6460, (int)wheat["yield"]!["value"]!);
        Assert.Equal("kg/ha", (string)wheat["yield"]!["unit"]!);
        Assert.Equal("Jordbruksverket", (string)wheat["yield"]!["source"]!["publisher"]!);
    }

    [Fact]
    public async Task SurveyGapsRemainMissingBetweenPublishedWaves()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("SurveyPeriods"));
        Assert.Null(response["errors"]);
        var sweden = response["data"]!["sweden"]!;
        var school = sweden["schoolLife"]!;
        Assert.Equal(51, (int)school["breakfast"]!["girls"]!["value"]!);
        Assert.Equal("NO_OBSERVATION", (string)school["betweenWaves"]!["girls"]!["status"]!);
        Assert.Equal(503, (int)sweden["health"]!["infectionNotifications"]!["tickBorneEncephalitis"]!["value"]!);
    }
}
