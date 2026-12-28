using Microsoft.AspNetCore.TestHost;
using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task SwedishSearchFindsGreenSpaceAccessWithUncertaintyAndSampleSize()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("EnvironmentalHealth"));
        Assert.Null(response["errors"]);
        var data = response["data"]!;
        var matches = data["discover"]!["edges"]!.AsArray();
        Assert.Contains(matches, match => (string)match!["node"]!["path"]! == "sweden.environmentalHealth.greenSpaceAccess"
            && (string)match["node"]!["concept"]!["key"]! == "outdoorLife");

        var outdoors = data["sweden"]!["environmentalHealth"]!["outdoors"]!;
        Assert.Equal(96.1, (double)outdoors["access"]!["value"]!);
        Assert.Equal(95.9, (double)outdoors["lower"]!["value"]!);
        Assert.Equal(96.4, (double)outdoors["upper"]!["value"]!);
        Assert.Equal(85879, (int)outdoors["responses"]!["value"]!);
        Assert.Equal("responses", (string)outdoors["responses"]!["unit"]!);
    }

    [Fact]
    public async Task SurveyComparisonsLeaveInterveningYearsEmpty()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("CompareSurveyWaves"));
        Assert.Null(response["errors"]);
        var comparison = response["data"]!["sweden"]!["compare"]!;
        var commonYears = comparison["commonYears"]!.AsArray().Select(year => (int)year!);
        Assert.Equal(new[] { 2015, 2023 }, commonYears);

        var yearAfterSurvey = comparison["rows"]![1]!;
        Assert.Equal(2016, (int)yearAfterSurvey["year"]!);
        Assert.All(yearAfterSurvey["readings"]!.AsArray(), reading =>
        {
            Assert.Null(reading!["value"]);
            Assert.Equal("NO_OBSERVATION", (string)reading["status"]!);
        });
    }

    [Fact]
    public async Task NitrateMedianUsesOnlySitesReportingThatYear()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("Groundwater"));
        Assert.Null(response["errors"]);
        var water = response["data"]!["sweden"]!["water"]!["groundwater"]!;
        Assert.Equal(0.1483045, (double)water["nitrate"]!["value"]!, 7);
        Assert.Equal("mg/L", (string)water["nitrate"]!["unit"]!);
        Assert.Equal(106, (int)water["nitrateSites"]!["value"]!);
        Assert.Equal("sites", (string)water["nitrateSites"]!["unit"]!);
    }
}
