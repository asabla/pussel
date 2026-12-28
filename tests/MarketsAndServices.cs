using Microsoft.AspNetCore.TestHost;
using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task AnnualCountsCreditThePublisherAndKeepMissingYearsEmpty()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("ParticipationAndSafety"));
        Assert.Null(response["errors"]);
        var sweden = response["data"]!["sweden"]!;

        var survey = sweden["primaryCare"]!["survey"]!;
        Assert.Equal(1198, (int)survey["clinics"]!["value"]!);
        Assert.Equal(241941, (int)survey["invitations"]!["value"]!);
        Assert.Equal(108646, (int)survey["responses"]!["value"]!);
        Assert.Equal("Vårdbetyg", (string)survey["responses"]!["source"]!["publisher"]!);

        var seats = sweden["productSafety"]!["childSeats"]!;
        Assert.Equal(37, (int)seats["tested"]!["value"]!);
        Assert.Equal(3, (int)seats["poor"]!["value"]!);
        Assert.Equal("CC BY 4.0", (string)seats["tested"]!["source"]!["licence"]!);

        var cases = sweden["publicAdministration"]!;
        Assert.Equal(18119, (int)cases["environmentalCases"]!["decided"]!["value"]!);
        Assert.Equal("NO_OBSERVATION", (string)cases["later"]!["pending"]!["status"]!);
        Assert.Null(cases["later"]!["pending"]!["value"]);
    }

    [Fact]
    public async Task SwedishSearchAndCountryComparisonUseTheSameInvestmentPositions()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var search = await Send(client, Example("DiscoverInvestment"));
        Assert.Null(search["errors"]);
        var measure = search["data"]!["discover"]!["edges"]!.AsArray().Single()!["node"]!;
        Assert.Equal("sweden.directInvestment.investmentByCountry", (string)measure["path"]!);
        Assert.Equal("directOwnership", (string)measure["concept"]!["key"]!);

        var series = measure["series"]!["edges"]!.AsArray().Select(edge => edge!["node"]!).ToArray();
        Assert.Equal(2, series.Length);
        Assert.All(series, item => Assert.Equal("SEK billion", (string)item["latest"]!["unit"]!));

        var selectors = string.Join(", ", series.Select(item => (string)item["selector"]!));
        var comparison = await Send(client, $$"""
            {
              sweden {
                compare(fromYear: 2025, toYear: 2025, series: [{{selectors}}]) {
                  rows { readings { value } }
                }
              }
            }
            """);
        Assert.Null(comparison["errors"]);
        var readings = comparison["data"]!["sweden"]!["compare"]!["rows"]![0]!["readings"]!.AsArray();
        Assert.Equal(new[] { 211, 378 }, readings.Select(item => (int)item!["value"]!).Order());

        var history = await Send(client, Example("CompareInvestment"));
        Assert.Null(history["errors"]);
        Assert.Equal(5, history["data"]!["sweden"]!["compare"]!["commonYears"]!.AsArray().Count);
    }

    [Fact]
    public async Task StudyAndWorkPreservesDifferentUnitsAndReportingYears()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("StudyAndWork"));
        Assert.Null(response["errors"]);
        var sweden = response["data"]!["sweden"]!;
        Assert.Equal(1549, (int)sweden["higherEducation"]!["doctorates"]!["women"]!["value"]!);
        Assert.Equal(12891, (int)sweden["adultEducation"]!["qualifications"]!["women"]!["value"]!);
        Assert.Equal("SEK", (string)sweden["work"]!["payDistribution"]!["women"]!["unit"]!);
        Assert.Equal("hours", (string)sweden["work"]!["weeklyHours"]!["women"]!["unit"]!);
        Assert.Equal(11.1, (double)sweden["leadership"]!["listedBoards"]!["chairs"]!["value"]!);
    }
}
