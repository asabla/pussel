using Microsoft.AspNetCore.TestHost;
using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task AnnualFactsPreserveDifferentUnitsAndCreditThePublisher()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var result = await Send(client, Example("LandAndSea"));
        Assert.Null(result["errors"]);

        var sweden = result["data"]!["sweden"]!;

        var berries = sweden["forestEcology"]!["berries"]!;
        Assert.Equal(555, (int)berries["bilberries"]!["value"]!);
        Assert.Equal(356, (int)berries["lingonberries"]!["value"]!);
        Assert.Equal("thousand tonnes", (string)berries["bilberries"]!["unit"]!);

        var examinations = sweden["marineWildlife"]!["examinations"]!;
        Assert.Equal(55, (int)examinations["seals"]!["value"]!);
        Assert.Equal(20, (int)examinations["cetaceans"]!["value"]!);
        Assert.Equal("CC BY 4.0", (string)examinations["seals"]!["source"]!["licence"]!);

        var industry = sweden["energy"]!["industry"]!;
        Assert.Equal(148.589, (double)industry["energy"]!["value"]!);
        Assert.Equal("TWh", (string)industry["energy"]!["unit"]!);
        Assert.Equal(43559, (int)industry["electricity"]!["value"]!);
        Assert.Equal("GWh", (string)industry["electricity"]!["unit"]!);
    }

    [Fact]
    public async Task SwedishDiscoveryReturnsReusableWildlifeSelectors()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var result = await Send(client, Example("DiscoverWildlife"));
        Assert.Null(result["errors"]);

        var measures = result["data"]!["discover"]!["edges"]!.AsArray().Select(edge => edge!["node"]!);
        Assert.Contains(measures, node => (string)node["path"]! == "sweden.marineWildlife.marineMammalRecords");
        var measure = measures.Single(node => (string)node["path"]! == "sweden.marineWildlife.mammalExaminations");
        Assert.Equal("marineMonitoring", (string)measure["concept"]!["key"]!);

        var matches = measure["series"]!["edges"]!.AsArray();
        var porpoise = matches.Single(edge => (string)edge!["node"]!["selector"]! == "{named: PORPOISE_RECORDS}");
        var latest = porpoise!["node"]!["latest"]!;
        Assert.Equal(19, (int)latest["value"]!);
        Assert.Equal("records", (string)latest["unit"]!);
        Assert.Equal("Statens veterinärmedicinska anstalt", (string)latest["source"]!["publisher"]!);
    }

    [Fact]
    public async Task FootprintsCompareTheSameSpendingDivisionAcrossOrigins()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var result = await Send(client, Example("CompareFootprints"));
        Assert.Null(result["errors"]);

        var comparison = result["data"]!["sweden"]!["compare"]!;
        Assert.Equal(6, comparison["commonYears"]!.AsArray().Count);

        var last = comparison["rows"]!.AsArray().Last()!;
        Assert.Equal(2024, (int)last["year"]!);
        Assert.Equal(2237976, (int)last["readings"]![0]!["value"]!);
        Assert.Equal(239156, (int)last["readings"]![1]!["value"]!);
    }

    [Fact]
    public async Task WaterSurveyGapsAndEnvironmentalEmploymentKeepTheirMeaning()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var result = await Send(client, """
            {
              sweden {
                water {
                  survey: resources(year: 2020) { used { value unit } }
                  gap: resources(year: 2021) { used { status value } }
                }
                environmentalEconomy {
                  sector(year: 2024) { employed { value unit } valueAdded { value unit } }
                }
              }
            }
            """);
        Assert.Null(result["errors"]);

        var sweden = result["data"]!["sweden"]!;

        var water = sweden["water"]!;
        Assert.Equal(3074697, (int)water["survey"]!["used"]!["value"]!);
        Assert.Equal("thousand m³", (string)water["survey"]!["used"]!["unit"]!);
        Assert.Equal("NO_OBSERVATION", (string)water["gap"]!["used"]!["status"]!);
        Assert.Null(water["gap"]!["used"]!["value"]);

        var sector = sweden["environmentalEconomy"]!["sector"]!;
        Assert.Equal(131087, (int)sector["employed"]!["value"]!);
        Assert.Equal("persons", (string)sector["employed"]!["unit"]!);
        Assert.Equal("SEK million", (string)sector["valueAdded"]!["unit"]!);
    }
}
