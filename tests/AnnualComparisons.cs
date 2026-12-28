using Microsoft.AspNetCore.TestHost;
using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task WithheldAndSharedPrizesHaveDifferentRecipientAndAmountRules()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("InternationalAwards"));
        Assert.Null(response["errors"]);
        var data = response["data"]!;
        Assert.Contains(data["discover"]!["edges"]!.AsArray(), hit =>
            (string)hit!["node"]!["concept"]!["key"]! == "prizeHistory");
        var sweden = data["sweden"]!;
        var physics = sweden["internationalAwards"]!["sciencePrizes"]!["physics"]!;
        Assert.Equal(3, (int)physics["value"]!);
        Assert.Equal("Nobel Prize Outreach", (string)physics["source"]!["publisher"]!);

        var rows = sweden["compare"]!["rows"]!;
        var withheld = rows[0]!["readings"]!;
        Assert.Equal(0, (int)withheld[0]!["value"]!);
        Assert.Equal(0, (int)withheld[1]!["value"]!);
        Assert.Equal("NO_OBSERVATION", (string)withheld[2]!["status"]!);

        var shared = rows[1]!["readings"]!;
        Assert.Equal(1, (int)shared[0]!["value"]!);
        Assert.Equal(2, (int)shared[1]!["value"]!);
        Assert.True((int)shared[2]!["value"]! > 0);
    }

    [Fact]
    public async Task CommissionedResearchKeepsSurveyYearsAndStaffUnits()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("ResearchActivity"));
        Assert.Null(response["errors"]);
        var data = response["data"]!;
        Assert.Contains(data["discover"]!["edges"]!.AsArray(), hit =>
            (string)hit!["node"]!["concept"]!["key"]! == "commissionedResearch");
        var sweden = data["sweden"]!;
        var staff = sweden["researchAndDevelopment"]!["industryResearchers"]!;
        Assert.Equal(92625, (int)staff["people"]!["value"]!);
        Assert.Equal(81974, (int)staff["equivalents"]!["value"]!);
        Assert.Equal("full-time equivalents", (string)staff["equivalents"]!["unit"]!);
        var comparison = sweden["compare"]!;
        Assert.Equal([2023, 2025], comparison["commonYears"]!.AsArray().Select(y => (int)y!).ToArray());
        var spending = comparison["rows"]![2]!["readings"]!.AsArray();
        Assert.Equal([240799, 102020, 55416], spending.Select(cell => (int)cell!["value"]!).ToArray());
    }

    [Fact]
    public async Task ConsumerPriceLinksRemainSeparateFromHourlyPay()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("HouseholdPrices"));
        Assert.Null(response["errors"]);
        var sweden = response["data"]!["sweden"]!;
        var prices = sweden["economy"]!["priceMovements"]!;
        Assert.Equal(103.0904, (double)prices["headline"]!["value"]!);
        Assert.Equal(102.1957, (double)prices["fixed"]!["value"]!);
        var comparison = sweden["compare"]!;
        Assert.Equal("SEK/hour", (string)comparison["columns"]![2]!["series"]!["unit"]!);
        Assert.Equal(205.3, (double)comparison["rows"]![4]!["readings"]![2]!["value"]!);
    }

    [Fact]
    public async Task CareSurveyAndPopulationRatesPreserveTheirDenominators()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("HealthAndAgeing"));
        Assert.Null(response["errors"]);
        var data = response["data"]!;
        Assert.Contains(data["discover"]!["edges"]!.AsArray(), hit =>
            (string)hit!["node"]!["concept"]!["key"]! == "residentialNeeds");
        var sweden = data["sweden"]!;
        var survey = sweden["elderCare"]!["antibioticSurvey"]!;
        Assert.Equal(966, (int)survey["residents"]!["value"]!);
        var comparison = sweden["compare"]!;
        var series = comparison["columns"]!.AsArray().Select(c => c!["series"]!).ToArray();
        Assert.Equal(3, series.Select(s => (string)s["source"]!["publisher"]!).Distinct().Count());
        Assert.Equal(["years", "%", "prescriptions per 1,000 residents"], series.Select(s => (string)s["unit"]!).ToArray());
        var cells = comparison["rows"]![2]!["readings"]!.AsArray();
        Assert.Equal([21.44, 3.4, 244.38831], cells.Select(c => (double)c!["value"]!).ToArray());
    }
}
