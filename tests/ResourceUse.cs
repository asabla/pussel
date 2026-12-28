using Microsoft.AspNetCore.TestHost;
using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task SwedishHealthSearchLinksIncomeGroupsAndPreservesSurveyUnits()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("HealthByIncome"));
        Assert.Null(response["errors"]);
        var data = response["data"]!;
        Assert.Contains(data["discover"]!["edges"]!.AsArray(), match =>
            (string)match!["node"]!["path"]! == "sweden.healthEquity.goodHealthByGroup"
            && (string)match["node"]!["concept"]!["key"]! == "healthGradient");

        var equity = data["sweden"]!["healthEquity"]!;
        var access = equity["medicalAccess"]!;
        Assert.Equal(5.9, (double)access["share"]!["value"]!);
        Assert.Equal(5.5, (double)access["lower"]!["value"]!);
        Assert.Equal(6.4, (double)access["upper"]!["value"]!);
        Assert.Equal(9690, (int)access["responses"]!["value"]!);
        var prevalence = equity["diabetes"]!["prevalence"]!;
        Assert.Equal(7589, (int)prevalence["value"]!);
        Assert.Equal("per 100,000 people", (string)prevalence["unit"]!);
    }

    [Fact]
    public async Task IncomeFifthsShareSurveyYearsAndLeaveMissingWavesEmpty()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("CompareHealthByIncome"));
        Assert.Null(response["errors"]);
        var comparison = response["data"]!["sweden"]!["compare"]!;
        Assert.Equal(new[] { 2020, 2021, 2022, 2024 }, comparison["commonYears"]!.AsArray().Select(year => (int)year!));
        var years = comparison["rows"]!.AsArray();
        Assert.Null(years[3]!["readings"]![0]!["value"]);
        Assert.Equal(56.6, (double)years[4]!["readings"]![0]!["value"]!);
        Assert.Equal(78, (int)years[4]!["readings"]![1]!["value"]!);
    }

    [Fact]
    public async Task RecyclingLocationsDescribeOneSnapshotAlongsideAnnualPackagingFlows()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("RecyclingStations"));
        Assert.Null(response["errors"]);
        var environment = response["data"]!["sweden"]!["environment"]!;
        var stations = environment["recyclingStations"]!;
        Assert.Equal(4753, (int)stations["latest"]!["value"]!);
        Assert.Equal("NO_OBSERVATION", (string)stations["at"]!["status"]!);
        var map = stations["locations"]!;
        Assert.Equal("2026-12-28", (string)map["snapshot"]!);
        Assert.Equal(288, (int)map["totalCount"]!);
        Assert.Equal("0126:94255", (string)map["edges"]![0]!["node"]!["id"]!);
        var packaging = environment["packaging"]!;
        Assert.Equal(1080028, (int)packaging["collected"]!["value"]!);
        Assert.Equal(987024, (int)packaging["recycled"]!["value"]!);
        Assert.Equal(75, (int)packaging["rate"]!["value"]!);
    }

    [Fact]
    public async Task CropYearsKeepSalesAndAppliedNutrientsInTheirPublishedUnits()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("CropNutrition"));
        Assert.Null(response["errors"]);
        var agriculture = response["data"]!["sweden"]!["agriculture"]!;
        var sales = agriculture["fertiliser"]!["nitrogen"]!;
        Assert.Equal(219.1, (double)sales["value"]!);
        Assert.Equal("thousand tonnes", (string)sales["unit"]!);
        var available = agriculture["nitrogen"]!["available"]!;
        Assert.Equal(211950, (int)available["value"]!);
        Assert.Equal("tonnes", (string)available["unit"]!);
        Assert.Equal("NO_OBSERVATION", (string)agriculture["gap"]!["available"]!["status"]!);
    }

    [Fact]
    public async Task EmissionsEnergyAndInvestmentRetainDistinctReportingBases()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("AirAndIndustry"));
        Assert.Null(response["errors"]);
        var sweden = response["data"]!["sweden"]!;
        var domestic = sweden["environment"]!["nitrogenOxides"]!["domestic"]!;
        Assert.Equal(47630.2, (double)domestic["value"]!);
        Assert.Equal("tonnes", (string)domestic["unit"]!);
        var energy = sweden["energy"]!["energyWithTransport"]!["total"]!;
        Assert.Equal(148589, (int)energy["value"]!);
        Assert.Equal("GWh", (string)energy["unit"]!);
        Assert.Equal(-0.6, (double)sweden["economy"]!["investment"]!["volumeChange"]!["value"]!);
    }

    [Fact]
    public async Task ListingSnapshotsSeparateRideRequestsFromOffersAndCreditProductData()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("ListingSnapshots"));
        Assert.Null(response["errors"]);
        var sweden = response["data"]!["sweden"]!;
        Assert.Equal(21, (int)sweden["transport"]!["rideSharing"]!["classifications"]!["totalCount"]!);
        var rides = sweden["compare"]!["rows"]![0]!["readings"]!;
        Assert.Equal(78, (int)rides[0]!["value"]!);
        Assert.Equal(43, (int)rides[1]!["value"]!);
        var pouches = sweden["consumerProducts"]!["pouches"]!;
        Assert.Equal(900, (int)pouches["listings"]!["value"]!);
        Assert.Equal(9, (int)pouches["median"]!["value"]!);
        Assert.Equal("CC BY 4.0", (string)pouches["median"]!["source"]!["licence"]!);
    }
}
