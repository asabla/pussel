using Microsoft.AspNetCore.TestHost;
using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task SchoolStressSearchReturnsAnEstimateWithItsBoundsAndResponseCount()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("SchoolLife"));
        Assert.Null(response["errors"]);
        var data = response["data"]!;
        var matches = data["discover"]!["edges"]!.AsArray();
        Assert.Contains(matches, match => (string)match!["node"]!["path"]! == "sweden.schoolLife.schoolPressure"
            && (string)match["node"]!["concept"]!["key"]! == "learningEnvironment");

        var schoolwork = data["sweden"]!["schoolLife"]!["schoolwork"]!;
        Assert.Equal(46, (int)schoolwork["stress"]!["value"]!);
        Assert.Equal(44.9, (double)schoolwork["lower"]!["value"]!);
        Assert.Equal(47.9, (double)schoolwork["upper"]!["value"]!);
        Assert.Equal(4260, (int)schoolwork["responses"]!["value"]!);
        Assert.Equal("responses", (string)schoolwork["responses"]!["unit"]!);
        var notes = schoolwork["stress"]!["source"]!["notes"]!.AsArray();
        Assert.Contains(notes, note => note!.ToString().Contains("2021-2022", StringComparison.Ordinal));
    }

    [Fact]
    public async Task SchoolPressureComparisonKeepsSelfRatedFinancesAndMissingWavesSeparate()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("CompareSchoolPressure"));
        Assert.Null(response["errors"]);
        var comparison = response["data"]!["sweden"]!["compare"]!;
        Assert.Equal(new[] { 2018, 2022 }, comparison["commonYears"]!.AsArray().Select(year => (int)year!));
        var rows = comparison["rows"]!.AsArray();
        Assert.Null(rows[3]!["readings"]![0]!["value"]);
        Assert.Equal(42, (int)rows[4]!["readings"]![0]!["value"]!);
        Assert.Equal(56, (int)rows[4]!["readings"]![1]!["value"]!);
    }

    [Fact]
    public async Task LeapYearTemperatureMaximumHasDailyEvidence()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("TemperatureExtremes"));
        Assert.Null(response["errors"]);
        var weather = response["data"]!["sweden"]!["weather"]!;
        var extremes = weather["extremes"]!;
        var observation = extremes["maximum"]!["evidence"]![0]!["observation"]!;
        Assert.Equal(366, (int)observation["samples"]!);
        Assert.Equal("Y", (string)observation["flag"]!);
        Assert.Equal(30.6, (double)extremes["maximum"]!["value"]!);
        Assert.Equal(37, (int)extremes["frostDays"]!["value"]!);
        Assert.Equal(1, (int)extremes["iceDays"]!["value"]!);
        Assert.Equal(14, weather["temperatureThresholds"]!["classifications"]!["edges"]!.AsArray().Count);
    }

    [Fact]
    public async Task ChildrenWithTheirOwnRoomCanBeComparedAcrossMedianIncomeBands()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, """
            {
              sweden {
                compare(fromYear: 2023, toYear: 2023, series: [
                  { childhood: { materialResources: {
                    indicator: "Have own room", population: "0–60% of median income", sex: "All", statistic: "Share"
                  } } }
                  { childhood: { materialResources: {
                    indicator: "Have own room", population: "60% or more of median income", sex: "All", statistic: "Share"
                  } } }
                ]) { rows { readings { value } } }
              }
            }
            """);

        Assert.Null(response["errors"]);
        var readings = response["data"]!["sweden"]!["compare"]!["rows"]![0]!["readings"]!;
        Assert.Equal(67, (int)readings[0]!["value"]!);
        Assert.Equal(94, (int)readings[1]!["value"]!);
    }

    [Fact]
    public async Task SharedLeaveCohortHasItsOwnDenominatorAlongsideAnnualIncomeMeasures()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("FamilyResources"));
        Assert.Null(response["errors"]);
        var sweden = response["data"]!["sweden"]!;
        var leave = sweden["familySupport"]!["sharedDays"]!;
        Assert.Equal(8885, (int)leave["children"]!["value"]!);
        Assert.Equal(43782, (int)leave["population"]!["value"]!);
        Assert.Equal(20.3, (double)leave["share"]!["value"]!);
        var income = sweden["childhood"]!["lowIncome"]!;
        Assert.Equal(17.7, (double)income["current"]!["value"]!);
        Assert.Equal(10.5, (double)income["persistent"]!["value"]!);
    }

    [Fact]
    public async Task InnovationEstimateAndMarginAppearOnlyAtTheEndOfTheSurveyPeriod()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("InnovationBenefits"));
        Assert.Null(response["errors"]);
        var business = response["data"]!["sweden"]!["business"]!;
        Assert.Null(business["earlier"]!["share"]!["value"]);
        Assert.Equal("NO_OBSERVATION", (string)business["earlier"]!["share"]!["status"]!);
        var innovation = business["innovation"]!;
        Assert.Equal(8532, (int)innovation["enterprises"]!["value"]!);
        Assert.Equal(61, (int)innovation["share"]!["value"]!);
        Assert.Equal(3, (int)innovation["margin"]!["value"]!);
        Assert.Equal("percentage points", (string)innovation["margin"]!["unit"]!);
    }
}
