using Microsoft.AspNetCore.TestHost;
using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task SchoolDiscoverySeparatesAllUnitsFromOverlappingForms()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("SchoolProvision"));
        Assert.Null(response["errors"]);
        var data = response["data"]!;
        Assert.Contains(data["discover"]!["edges"]!.AsArray(), hit =>
            (string)hit!["node"]!["concept"]!["key"]! == "schoolProvision");

        var sweden = data["sweden"]!;
        var education = sweden["education"]!;
        var active = education["schoolRegister"]!["active"]!;
        Assert.Equal("Skolverket", (string)active["source"]!["publisher"]!);
        Assert.Equal(7459, (int)active["value"]!);
        Assert.Equal("NO_OBSERVATION", (string)education["previous"]!["active"]!["status"]!);

        var counts = sweden["compare"]!["rows"]![0]!["readings"]!.AsArray();
        Assert.Equal([7459, 4645, 4022], counts.Select(row => (int)row!["value"]!).ToArray());
    }

    [Fact]
    public async Task RegionalProductionAndNationalExpenditureRetainDifferentUnits()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("RegionalServices"));
        Assert.Null(response["errors"]);
        var sweden = response["data"]!["sweden"]!;
        var result = sweden["regionalFinance"]!["operatingResults"]!["result"]!;
        Assert.Equal(-914.834274, (double)result["value"]!);
        Assert.Equal(718938, (int)sweden["health"]!["healthFinancing"]!["total"]!["value"]!);

        var comparison = sweden["compare"]!;
        var columns = comparison["columns"]!.AsArray();
        Assert.Equal(["SEK per resident", "SEK million", "days"],
            columns.Select(column => (string)column!["series"]!["unit"]!).ToArray());
        var years = comparison["commonYears"]!.AsArray();
        Assert.Equal([2021, 2022, 2023, 2024], years.Select(year => (int)year!).ToArray());
    }

    [Fact]
    public async Task RespiratorySeasonsPreserveMissingRatesAndIncomeGroups()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("SeasonalHealth"));
        Assert.Null(response["errors"]);
        var sweden = response["data"]!["sweden"]!;
        var season = sweden["health"]!["respiratorySeasons"]!;
        Assert.Equal(12.8, (double)season["influenza"]!["value"]!);

        var rows = sweden["compare"]!["rows"]!;
        Assert.Equal("NO_OBSERVATION", (string)rows[1]!["readings"]![0]!["status"]!);
        var rates = rows[4]!["readings"]!;
        Assert.Equal(19.1, (double)rates[0]!["value"]!);
        Assert.Equal(8.4, (double)rates[1]!["value"]!);
    }

    [Fact]
    public async Task SurveySharesKeepTheirMarginsAndPopulationScale()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("LivingConditionsHistory"));
        Assert.Null(response["errors"]);
        var comparison = response["data"]!["sweden"]!["compare"]!;
        var columns = comparison["columns"]!.AsArray();
        Assert.Equal(["%", "percentage points", "thousand people"],
            columns.Select(column => (string)column!["series"]!["unit"]!).ToArray());

        var latest = comparison["rows"]!.AsArray().Last()!;
        Assert.Equal(2025, (int)latest["year"]!);
        var readings = latest["readings"]!.AsArray();
        Assert.Equal([8.4, 0.6, 729], readings.Select(row => (double)row!["value"]!).ToArray());
    }
}
