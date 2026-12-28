using Microsoft.AspNetCore.TestHost;
using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task DigitalSkillsRetainSurveyGapsAndMarginsOfError()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("DigitalParticipation"));
        Assert.Null(response["errors"]);
        var data = response["data"]!;
        Assert.Contains(data["discover"]!["edges"]!.AsArray(), hit =>
            (string)hit!["node"]!["concept"]!["key"]! == "digitalLiteracy");

        var sweden = data["sweden"]!;
        var inclusion = sweden["digitalInclusion"]!;
        var skills = inclusion["digitalSkills"]!;
        Assert.Equal(70, (int)skills["basicOrHigher"]!["value"]!);
        Assert.Equal("%", (string)skills["basicOrHigher"]!["unit"]!);
        Assert.Equal(2, (int)skills["margin"]!["value"]!);
        Assert.Equal("percentage points", (string)skills["margin"]!["unit"]!);
        Assert.Equal("NO_OBSERVATION", (string)inclusion["gap"]!["basicOrHigher"]!["status"]!);

        var years = sweden["compare"]!["commonYears"]!.AsArray();
        Assert.Equal([2023, 2025], years.Select(year => (int)year!).ToArray());
        var gigabit = sweden["connectivity"]!["gigabitAccess"]!;
        Assert.Equal(87.91, (double)gigabit["sparse"]!["value"]!);
        Assert.Equal("CC BY 4.0", (string)gigabit["dense"]!["source"]!["licence"]!);
    }

    [Fact]
    public async Task PhysicalGoodsAnswersKeepOppositeMeanings()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("PhysicalGoods"));
        Assert.Null(response["errors"]);
        var comparison = response["data"]!["sweden"]!["compare"]!;

        // The English publication repeats one label. The Swedish answers distinguish purchases from non-purchases.
        var readings = Assert.Single(comparison["rows"]!.AsArray())!["readings"]!;
        Assert.Equal(77, (int)readings[0]!["value"]!);
        Assert.Equal(5, (int)readings[1]!["value"]!);
    }

    [Fact]
    public async Task NeighbourhoodTypesAlignAcrossDifferentPopulations()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("NeighbourhoodConditions"));
        Assert.Null(response["errors"]);
        var sweden = response["data"]!["sweden"]!;
        var poverty = sweden["householdEconomy"]!["neighbourhoodIncome"]!;
        Assert.Equal(34.2, (double)poverty["majorChallenges"]!["value"]!);
        Assert.Equal(3.4, (double)poverty["veryGoodConditions"]!["value"]!);

        var longevity = sweden["lifeExpectancy"]!["areaLongevity"]!;
        Assert.Equal("years", (string)longevity["majorChallenges"]!["unit"]!);
        Assert.Equal(19.2, (double)longevity["majorChallenges"]!["value"]!);
        Assert.Equal(22.8, (double)longevity["veryGoodConditions"]!["value"]!);
    }

    [Fact]
    public async Task SwedishDeviceSearchFindsPrescriptionsUnderAssistiveTechnology()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("MobilityAndAccess"));
        Assert.Null(response["errors"]);
        var data = response["data"]!;
        Assert.Contains(data["discover"]!["edges"]!.AsArray(), hit =>
            (string)hit!["node"]!["path"]! == "sweden.assistiveTechnology.prescribedDevices");

        var sweden = data["sweden"]!;
        var rollators = sweden["assistiveTechnology"]!["mobilityAids"]!["rollators"]!;
        Assert.Equal(233236, (int)rollators["value"]!);
        Assert.Equal("devices", (string)rollators["unit"]!);

        var access = sweden["transport"]!["roadAccess"]!;
        Assert.Equal(60892, (int)access["chargers"]!["value"]!);
        Assert.Equal(9373, (int)access["ultraFast"]!["value"]!);
    }
}
