using Microsoft.AspNetCore.TestHost;
using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task SwedishRegisterSearchAndEnglishAgencyNameFindBothStaffingUnits()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("AgencyStaff"));
        Assert.Null(response["errors"]);
        var measure = response["data"]!["discover"]!["edges"]!.AsArray().Single()!["node"]!;
        Assert.Equal("sweden.publicAdministration.agencyStaff", (string)measure["path"]!);
        Assert.Equal("agencyWorkforce", (string)measure["concept"]!["key"]!);

        var results = measure["series"]!["edges"]!.AsArray()
            .Select(edge => edge!["node"]!["latest"]!)
            .ToDictionary(reading => (string)reading["unit"]!);
        Assert.Equal(39200, (int)results["persons"]["value"]!);
        Assert.Equal(37374, (int)results["full-time equivalents"]["value"]!);
        Assert.All(results.Values, reading => Assert.Equal(2025, (int)reading["year"]!));
        Assert.Equal("Civic Tech Sweden", (string)results["persons"]["source"]!["publisher"]!);
    }

    [Fact]
    public async Task AirportDeparturesAndStationTotalsKeepIndependentCoverage()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("AirAndWeather"));
        Assert.Null(response["errors"]);
        var sweden = response["data"]!["sweden"]!;
        var traffic = sweden["transport"]!["passengerTraffic"]!;
        Assert.Equal(4188449, (int)traffic["domestic"]!["value"]!);
        Assert.Equal(13362695, (int)traffic["international"]!["value"]!);
        Assert.Equal(17551144, (int)traffic["departures"]!["value"]!);
        Assert.Equal("Transportstyrelsen", (string)traffic["departures"]!["source"]!["publisher"]!);

        var rainfall = sweden["weather"]!["rainfall"]!;
        Assert.Equal(279.2, (double)rainfall["abisko"]!["value"]!);
        Assert.Equal("mm", (string)rainfall["abisko"]!["unit"]!);
        Assert.Equal("CC BY 4.0", (string)rainfall["abisko"]!["source"]!["licence"]!);
        Assert.Null(rainfall["stockholm"]!["value"]);
        Assert.Equal("NO_OBSERVATION", (string)rainfall["stockholm"]!["status"]!);
    }

    [Fact]
    public async Task PrecipitationComparisonAcceptsAStationWithoutAShortcut()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, """
            { sweden {
              compare(fromYear: 1993, toYear: 1993, series: [
                { weather: { precipitation: { station: "Kiruna flygplats" } } }
              ]) {
                rows { readings { value } }
              }
            } }
            """);
        Assert.Null(response["errors"]);
        var rows = response["data"]!["sweden"]!["compare"]!["rows"]!;
        Assert.Equal(606.9, (double)rows[0]!["readings"]![0]!["value"]!);
    }

    [Fact]
    public async Task ResearchSpendingComparesPerformingSectorsInTheSameUnits()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("ResearchSpending"));
        Assert.Null(response["errors"]);
        var comparison = response["data"]!["sweden"]!["compare"]!;
        Assert.Equal(5, comparison["commonYears"]!.AsArray().Count);
        Assert.All(comparison["columns"]!.AsArray(), column =>
            Assert.Equal("SEK million", (string)column!["series"]!["unit"]!));

        var latest = comparison["rows"]!.AsArray().Last()!;
        Assert.Equal(2025, (int)latest["year"]!);
        Assert.Equal(177916, (int)latest["readings"]![0]!["value"]!);
        Assert.Equal(51154, (int)latest["readings"]![1]!["value"]!);
    }
}
