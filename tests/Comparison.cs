using System.Text.Json.Nodes;
using Microsoft.AspNetCore.TestHost;
using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task DiscoverTypedChoicesAndCompareAcrossPublishers()
    {
        await using var app = Graph.Build([], store, b => b.UseTestServer());
        await app.StartAsync();
        var client = app.GetTestClient();

        var data = await Send(client, Example("Compare"));
        Assert.Null(data["errors"]);

        var result = data["data"]!["sweden"]!;
        Assert.Equal("{named: WIND_POWER}", (string)result["findSeries"]!["edges"]![0]!["node"]!["selector"]!);

        var comparison = result["compare"]!;
        Assert.Equal(2024, (int)comparison["latestCommonYear"]!);
        Assert.Equal(5, comparison["rows"]!.AsArray().Count);

        var columns = comparison["columns"]!.AsArray();
        Assert.Equal(2, columns.Select(c => (string)c!["series"]!["source"]!["publisher"]!).Distinct().Count());
        Assert.Equal(12893, (double)columns[0]!["change"]!["difference"]!);
        Assert.Equal(3112, (double)columns[1]!["change"]!["difference"]!);
        Assert.Equal(13.648, (double)columns[2]!["change"]!["difference"]!);
        Assert.Equal("percentage points", (string)columns[2]!["change"]!["unit"]!);

        var jobs = await Send(client, Example("YouthUnemployment"));
        Assert.Null(jobs["errors"]);
        Assert.Equal(3, (int)jobs["data"]!["sweden"]!["findSeries"]!["totalCount"]!);

        var last = jobs["data"]!["sweden"]!["compare"]!["rows"]![4]!["readings"]!;
        Assert.Equal(23.9, (double)last[0]!["value"]!);
        Assert.Equal(24.7, (double)last[1]!["value"]!);
        Assert.Equal(0, fake.Calls);
    }

    [Fact]
    public async Task TypedSearchWorksWithVariablesAndScopedCursors()
    {
        await using var app = Graph.Build([], store, b => b.UseTestServer());
        await app.StartAsync();
        var client = app.GetTestClient();

        const string query = """
            query($s:SeriesSelection,$y:Int,$after:String){
              sweden{findSeries(selection:$s,year:$y,first:1,after:$after){
                totalCount edges{node{selector}} pageInfo{endCursor}
              }}
            }
            """;
        var s = new
        {
            energy = new
            {
                electricitySupply = new
                {
                    plantType = "WIND"
                }
            }
        };
        JsonNode Page(JsonNode d) => d["data"]!["sweden"]!["findSeries"]!;
        var first = Page(await Send(client, query, new
        {
            s,
            y = 2024
        }));
        Assert.Equal(3, (int)first["totalCount"]!);

        var after = (string)first["pageInfo"]!["endCursor"]!;
        var next = Page(await Send(client, query, new
        {
            s,
            y = 2024,
            after
        }));
        var selector = (string)next["edges"]![0]!["node"]!["selector"]!;
        Assert.Contains("plantType: WIND", selector);
        Assert.Contains("INVALID_CURSOR", (await Send(client, query, new
        {
            s,
            y = 2023,
            after
        })).ToString());
        var hits = await Send(client, """
            {sweden{findSeries(search:"mental health men",first:100){
              edges{node{categories{dimension value}}}
            }}}
            """);
        var edges = Page(hits)["edges"]!.AsArray();
        Assert.NotEmpty(edges);
        Assert.All(edges, e => Assert.Equal("Men", (string)e!["node"]!["categories"]!.AsArray().Single(
            c => (string)c!["dimension"]! == "Sex")!["value"]!));
        var exact = Page(await Send(client, "{sweden{findSeries(selection:" + selector + "){totalCount}}}"));
        Assert.Equal(1, (int)exact["totalCount"]!);
    }

    [Fact]
    public async Task ComparisonReportsBreaksAndGapsWithoutSubstitution()
    {
        await using var app = Graph.Build([], store, b => b.UseTestServer());
        await app.StartAsync();
        var client = app.GetTestClient();

        var data = await Send(client, """
            query($series:[SeriesSelection!]!){
              sweden{
                compare(series:$series,fromYear:2013,toYear:2024){
                  latestCommonYear columns{missingYears flaggedYears change{status difference percentChange}}
                }
                weather{stockholmTemperature{change(fromYear:2020,toYear:2023){unit difference percentChange}}}
                energy{windPower{change(fromYear:2020,toYear:2024){start{value} difference percentChange}}}
              }
            }
            """, new
        {
            series = new[] { new { named = "LIFE_EXPECTANCY" }, new { named = "STOCKHOLM_TEMPERATURE" } }
        });
        Assert.Null(data["errors"]);

        var result = data["data"]!["sweden"]!;
        var comparison = result["compare"]!;
        Assert.Equal(2023, (int)comparison["latestCommonYear"]!);

        var columns = comparison["columns"]!.AsArray();
        Assert.Equal(2014, (int)columns[0]!["flaggedYears"]![0]!);
        Assert.Equal("BREAK_IN_SERIES", (string)columns[0]!["change"]!["status"]!);
        Assert.Equal(2024, (int)columns[1]!["missingYears"]![0]!);
        Assert.Equal("MISSING_ENDPOINT", (string)columns[1]!["change"]!["status"]!);
        Assert.All(columns, c => { Assert.Null(c!["change"]!["difference"]); Assert.Null(c["change"]!["percentChange"]); });

        var temp = result["weather"]!["stockholmTemperature"]!["change"]!;
        Assert.NotNull(temp["difference"]);
        Assert.Null(temp["percentChange"]);

        var wind = result["energy"]!["windPower"]!["change"]!;
        Assert.Equal(12893d / (double)wind["start"]!["value"]! * 100, (double)wind["percentChange"]!, 8);
    }

    [Fact]
    public async Task SelectionErrorsNeverSilentlyChooseOrDropSeries()
    {
        await using var app = Graph.Build([], store, b => b.UseTestServer());
        await app.StartAsync();
        var client = app.GetTestClient();

        var tooMany = string.Join(",", Enumerable.Repeat("{named:WIND_POWER}", 21));
        (string Input, string Code)[] invalidSelections =
        [
            ("[]", "INVALID_SELECTION"),
            ("[{}]", "INVALID_SELECTION"),
            ("[{named:WIND_POWER,work:{unemployment:{}}}]", "INVALID_SELECTION"),
            ("[{energy:{electricitySupply:{plantType:WIND}}}]", "AMBIGUOUS_SELECTION"),
            ("[{named:WIND_POWER},{energy:{electricitySupply:{plantType:WIND,measure:NET}}}]", "DUPLICATE_SERIES"),
            ("[" + tooMany + "]", "INVALID_SELECTION")
        ];
        foreach (var (input, code) in invalidSelections)
        {
            var result = await Send(client, "{sweden{compare(series:" + input + ",fromYear:2024,toYear:2025){commonYears} topics{name}}}");
            Assert.Contains(code, result.ToString());
            Assert.Null(result["data"]!["sweden"]!["compare"]);
            Assert.NotNull(result["data"]!["sweden"]!["topics"]);
        }
    }
}
