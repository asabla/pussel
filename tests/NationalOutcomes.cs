using Microsoft.AspNetCore.TestHost;
using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task AnnualOutcomesKeepReferencePeriodsUnitsAndMissingYearsDistinct()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("NationalOutcomes"));
        Assert.Null(response["errors"]);
        var sweden = response["data"]!["sweden"]!;

        var loans = sweden["studentDebt"]!;
        var balances = loans["balances"]!;
        Assert.Equal(1791239, (int)balances["borrowers"]!["value"]!);
        Assert.Equal(290436.8, (double)balances["debt"]!["value"]!);
        Assert.Equal("SEK million", (string)balances["debt"]!["unit"]!);
        Assert.Equal(17951.9, (double)loans["assessments"]!["amount"]!["value"]!);

        var courts = sweden["courtPerformance"]!;
        Assert.Equal("months", (string)courts["districtTimes"]!["criminal"]!["unit"]!);
        var duration = courts["fastTrack"]!["fromOffence"]!;
        Assert.Equal(8.7, (double)duration["value"]!);
        Assert.Equal("weeks", (string)duration["unit"]!);

        Assert.Equal(85.55, (double)sweden["lifeExpectancy"]!["atBirth"]!["women"]!["value"]!);
        Assert.Equal(362.4, (double)sweden["healthEquity"]!["earlyDeaths"]!["lowest"]!["value"]!);
        var cases = sweden["maternalHealth"]!["childbirth"]!["cases"]!;
        Assert.Equal("NO_OBSERVATION", (string)cases["status"]!);
        Assert.Null(cases["value"]);
    }

    [Fact]
    public async Task SwedishVaccinationSearchReturnsAReusableIncomeSelector()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("DiscoverVaccination"));
        Assert.Null(response["errors"]);

        var measure = response["data"]!["discover"]!["edges"]!.AsArray().Single()!["node"]!;
        Assert.Equal("sweden.immunisation.vaccineUptake", (string)measure["path"]!);
        Assert.Equal("childhoodVaccination", (string)measure["concept"]!["key"]!);

        var series = measure["series"]!["edges"]!.AsArray().Select(edge => edge!["node"]!);
        var total = series.Single(item => item["categories"]!.AsArray()
            .Any(category => (string)category!["dimension"]! == "Sex" && (string)category["value"]! == "All"));
        var selector = (string)total["selector"]!;
        var query = $$"""
            {
              sweden {
                compare(fromYear: 2025, toYear: 2025, series: [{{selector}}]) {
                  rows { readings { value } }
                }
              }
            }
            """;
        var selected = await Send(client, query);
        Assert.Null(selected["errors"]);
        var reading = selected["data"]!["sweden"]!["compare"]!["rows"]![0]!["readings"]![0]!;
        Assert.Equal(92.1, (double)reading["value"]!);
    }

    [Fact]
    public async Task VaccinationComparisonHoldsTheProgrammeAndPopulationDefinitionFixed()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var result = await Send(client, Example("CompareVaccination"));
        Assert.Null(result["errors"]);
        var table = result["data"]!["sweden"]!["compare"]!;
        Assert.Equal(5, table["commonYears"]!.AsArray().Count);
        var last = table["rows"]!.AsArray().Last()!;
        Assert.Equal(2025, (int)last["year"]!);
        Assert.Equal(92.1, (double)last["readings"]![0]!["value"]!);
        Assert.Equal(96.6, (double)last["readings"]![1]!["value"]!);
    }
}
