using Microsoft.AspNetCore.TestHost;
using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task SwedishPartySearchFindsTheEstimateAndItsReportCount()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("PartyPreferences"));
        Assert.Null(response["errors"]);
        var measure = response["data"]!["discover"]!["edges"]!.AsArray().Single()!["node"]!;
        Assert.Equal("sweden.publicOpinion.partySupport", (string)measure["path"]!);
        Assert.Equal("partyPreferences", (string)measure["concept"]!["key"]!);

        var results = measure["series"]!["edges"]!.AsArray()
            .Select(edge => edge!["node"]!["latest"]!)
            .ToDictionary(reading => (string)reading["unit"]!);
        Assert.Equal(71, (int)results["count"]["value"]!);
        Assert.Equal(5.6586, (double)results["%"]["value"]!);
        Assert.Equal("CC0 1.0", (string)results["%"]["source"]!["licence"]!);
        Assert.All(results.Values, reading => Assert.Equal(2025, (int)reading["year"]!));
    }

    [Fact]
    public async Task AnnualFactsKeepPricesCoverageAndFirstAwardsDistinct()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("PropertyAndCare"));
        Assert.Null(response["errors"]);
        var sweden = response["data"]!["sweden"]!;
        var sales = sweden["propertyMarket"]!["homeSales"]!;
        Assert.Equal(2295, (int)sales["medianApartmentPrice"]!["value"]!);
        Assert.Equal(2888, (int)sales["meanApartmentPrice"]!["value"]!);
        Assert.Equal("SEK thousand", (string)sales["meanApartmentPrice"]!["unit"]!);

        var assistance = sweden["personalAssistance"]!;
        var recipients = assistance["coverage"]!["recipients"]!;
        Assert.Equal(13547, (int)recipients["value"]!);
        Assert.Equal("Försäkringskassan", (string)recipients["source"]!["publisher"]!);
        Assert.Equal(781, (int)assistance["firstAwards"]!["awards"]!["value"]!);

        var care = sweden["careAbroad"]!["reimbursements"]!;
        Assert.Equal(3433, (int)care["medicalRecipients"]!["value"]!);
        Assert.Equal("NO_OBSERVATION", (string)care["dentalRecipients"]!["status"]!);
        Assert.Null(care["dentalRecipients"]!["value"]);
    }

    [Fact]
    public async Task PartnerFlowsUseTheSameCountryYearsAndCurrency()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("ServicePartners"));
        Assert.Null(response["errors"]);
        var comparison = response["data"]!["sweden"]!["compare"]!;
        Assert.Equal(5, comparison["commonYears"]!.AsArray().Count);
        Assert.All(comparison["columns"]!.AsArray(), column =>
            Assert.Equal("SEK million", (string)column!["series"]!["unit"]!));

        var latest = comparison["rows"]!.AsArray().Last()!;
        Assert.Equal(2025, (int)latest["year"]!);
        Assert.Equal(95937, (int)latest["readings"]![0]!["value"]!);
        Assert.Equal(104701, (int)latest["readings"]![1]!["value"]!);
    }
}
