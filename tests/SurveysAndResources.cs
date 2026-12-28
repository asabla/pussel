using System.Text.Json.Nodes;
using Microsoft.AspNetCore.TestHost;
using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    private async Task<JsonNode> QueryWithDiscovery(string example, string concept)
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example(example));
        Assert.Null(response["errors"]);
        var data = response["data"]!;
        Assert.Contains(data["discover"]!["edges"]!.AsArray(), hit =>
            (string)hit!["node"]!["concept"]!["key"]! == concept);

        return data["sweden"]!;
    }

    [Fact]
    public async Task PorpoiseDetectionsExcludeExplicitAbsences()
    {
        var sweden = await QueryWithDiscovery("MarineDetections", "marineObservations");
        var survey = sweden["marineWildlife"]!["porpoiseSurvey"]!;
        Assert.Equal(4419, (int)survey["records"]!["value"]!);
        Assert.Equal("CC BY 4.0", (string)survey["records"]!["source"]!["licence"]!);
        Assert.Equal(1847, (int)survey["detections"]!["value"]!);

        var rows = sweden["compare"]!["rows"]!;
        Assert.Equal(4925, (int)rows[0]!["readings"]![0]!["value"]!);
        Assert.Equal(1847, (int)rows[1]!["readings"]![0]!["value"]!);
        Assert.Equal("NO_OBSERVATION", (string)rows[2]!["readings"]![0]!["status"]!);
    }

    [Fact]
    public async Task ProductFlowsKeepSalesAndReturnsSeparate()
    {
        var sweden = await QueryWithDiscovery("ElectricalWaste", "circularEconomy");
        var environment = sweden["environment"]!;
        var batteries = environment["batteryFlows"]!;
        Assert.Equal("tonnes", (string)batteries["sold"]!["unit"]!);
        Assert.Equal(4393.8, (double)batteries["sold"]!["value"]!);
        Assert.Equal(2921.4, (double)batteries["collected"]!["value"]!);

        var screens = environment["equipmentFlows"]!;
        Assert.Equal(19086, (int)screens["sold"]!["value"]!);
        Assert.Equal(10667.7, (double)screens["collected"]!["value"]!);
    }

    [Fact]
    public async Task ElectionCalendarsDoNotCarryOverElectorates()
    {
        var sweden = await QueryWithDiscovery("ParliamentarySeats", "representation");
        var elections = sweden["elections"]!;
        var seats = elections["parliamentSeats"]!;
        Assert.Equal(67, (int)seats["preference"]!["value"]!);
        Assert.Equal(282, (int)seats["comparison"]!["value"]!);
        Assert.Equal(349, (int)seats["total"]!["value"]!);

        var national = elections["national"]!;
        Assert.Equal(439560, (int)national["parliament"]!["value"]!);
        Assert.Equal("NO_OBSERVATION", (string)national["european"]!["status"]!);
        Assert.Equal(572265, (int)elections["eu"]!["european"]!["value"]!);
    }

    [Fact]
    public async Task DiabetesChecksUseTheSelectedCareSetting()
    {
        var sweden = await QueryWithDiscovery("DiabetesFollowUp", "chronicCare");
        var checks = sweden["health"]!["diabetesChecks"]!;
        Assert.Equal(72, (int)checks["foot"]!["value"]!);
        Assert.Equal(82, (int)checks["retina"]!["value"]!);

        var rows = sweden["compare"]!["rows"]!;
        Assert.Equal(76, (int)rows[0]!["readings"]![0]!["value"]!);
        Assert.Equal(82, (int)rows[1]!["readings"]![1]!["value"]!);
    }

    [Fact]
    public async Task StudySupportUsesPublishedTotalsAcrossOverlappingGroups()
    {
        var sweden = await QueryWithDiscovery("TransitionFunding", "careerStudies");
        var funding = sweden["studentFinance"]!["careerFunding"]!;
        Assert.Equal(20920, (int)funding["total"]!["value"]!);
        Assert.Equal(20917, (int)funding["grants"]!["value"]!);
        Assert.Equal(10516, (int)funding["loans"]!["value"]!);

        var outcomes = sweden["education"]!["afterSchool"]!;
        Assert.Equal(83.827864, (double)outcomes["diploma"]!["value"]!);
        var symptoms = sweden["schoolLife"]!["schoolSymptoms"]!;
        Assert.Equal(18, (int)symptoms["girls"]!["value"]!);
        Assert.Equal(4, (int)symptoms["boys"]!["value"]!);
    }
}
