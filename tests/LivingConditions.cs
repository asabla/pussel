using Microsoft.AspNetCore.TestHost;
using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task SwedishLibrarySearchPairsVisitsWithReportingOrganisations()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("LibraryVisits"));
        Assert.Null(response["errors"]);
        var measure = response["data"]!["discover"]!["edges"]!.AsArray().Single()!["node"]!;
        Assert.Equal("sweden.culture.libraryActivity", (string)measure["path"]!);
        Assert.Equal("libraries", (string)measure["concept"]!["key"]!);

        var results = measure["series"]!["edges"]!.AsArray()
            .Select(edge => edge!["node"]!["latest"]!)
            .ToDictionary(reading => (string)reading["unit"]!);
        Assert.Equal(46027973, (int)results["visits"]["value"]!);
        Assert.Equal(247, (int)results["organisations"]["value"]!);
        Assert.Equal("Kungliga biblioteket", (string)results["visits"]["source"]!["publisher"]!);
        Assert.Equal("CC0 1.0", (string)results["visits"]["source"]!["licence"]!);
        Assert.All(results.Values, reading => Assert.Equal(2025, (int)reading["year"]!));
    }

    [Fact]
    public async Task EmploymentComparisonKeepsMarginsBesideTheirEstimates()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("EmploymentByDisability"));
        Assert.Null(response["errors"]);
        var comparison = response["data"]!["sweden"]!["compare"]!;
        Assert.Equal(3, comparison["commonYears"]!.AsArray().Count);
        var columns = comparison["columns"]!.AsArray();
        Assert.Equal(new[] { "%", "percentage points", "%", "percentage points" },
            columns.Select(column => (string)column!["series"]!["unit"]!));

        var latest = comparison["rows"]!.AsArray().Last()!;
        Assert.Equal(2025, (int)latest["year"]!);
        Assert.Equal(new[] { 52.1, 2.4, 80.5, 0.6 },
            latest["readings"]!.AsArray().Select(reading => (double)reading!["value"]!));
    }

    [Fact]
    public async Task CompletedCasesUseDifferentUnitsFromHearingHoursAndTimeToDecision()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("CourtActivity"));
        Assert.Null(response["errors"]);
        var sweden = response["data"]!["sweden"]!;
        var hearings = sweden["justice"]!["hearingWork"]!;
        Assert.Equal("Domstolsverket", (string)hearings["cases"]!["source"]!["publisher"]!);
        Assert.Equal("cases", (string)hearings["cases"]!["unit"]!);
        Assert.Equal(66284, (int)hearings["cases"]!["value"]!);
        Assert.Equal("hours", (string)hearings["hours"]!["unit"]!);
        Assert.Equal(129670, (int)hearings["hours"]!["value"]!);

        var performance = sweden["courtPerformance"]!;
        var youth = performance["youthCases"]!;
        Assert.Equal(12979, (int)youth["cases"]!["value"]!);
        Assert.Equal("months", (string)youth["medianMonths"]!["unit"]!);
        Assert.Equal(1.1, (double)youth["medianMonths"]!["value"]!);
        Assert.Equal(7719, (int)performance["pendingCases"]!["overYear"]!["value"]!);
    }

    [Fact]
    public async Task EducationCostsAndDentalBenefitsRetainTheirOwnUnitsAndPopulations()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("EducationAndCare"));
        Assert.Null(response["errors"]);
        var sweden = response["data"]!["sweden"]!;
        var spending = sweden["educationFinance"]!["expenditure"]!;
        Assert.Equal(464884, (int)spending["total"]!["value"]!);
        Assert.Equal("SEK million", (string)spending["total"]!["unit"]!);
        Assert.Equal(146900, (int)spending["compulsory"]!["value"]!);
        Assert.Equal("SEK", (string)spending["compulsory"]!["unit"]!);

        var recipients = sweden["health"]!["dentalProtection"]!["recipients"]!;
        Assert.Equal(1389388, (int)recipients["value"]!);
        Assert.Equal("Försäkringskassan", (string)recipients["source"]!["publisher"]!);
        var needs = sweden["healthEquity"]!["unmetNeeds"]!;
        Assert.Equal(10.1, (double)needs["dental"]!["value"]!);
        Assert.Equal(3.4, (double)needs["dentalComparison"]!["value"]!);
    }
}
