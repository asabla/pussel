using System.Text.Json.Nodes;
using Microsoft.AspNetCore.TestHost;
using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task DiscoveryWorksWithoutSourceOrTableIdentifiers()
    {
        await using var app = Graph.Build([], store, b => b.UseTestServer());
        await app.StartAsync();
        var client = app.GetTestClient();

        var data = await Send(client, Example("Discover"));
        Assert.Null(data["errors"]);

        var topics = data["data"]!["sweden"]!["topics"]!.AsArray();
        Assert.Equal(89, topics.Count);
        Assert.Equal(3363, topics.Sum(t => (int)t!["measureCount"]!));
        Assert.Equal(1731607, topics.Sum(t => (int)t!["seriesCount"]!));

        var wind = data["data"]!["discover"]!["edges"]![0]!["node"]!["series"]!["edges"]![0]!["node"]!;
        Assert.Equal("sweden.energy.windPower", (string)wind["path"]!);
        Assert.Equal(38971, (int)wind["latest"]!["value"]!);
        Assert.Equal("GWh", (string)wind["unit"]!);
        Assert.DoesNotContain("TAB1010", data.ToString());

        var search = await Send(client, """
            { swedish:discover(search:"vindkraft"){edges{node{name seriesCount}}}
              jobs:discover(search:"employment",first:1){edges{node{name}}}
              empty:discover(search:"noSuchMeasure"){totalCount edges{cursor}}
              all:discover(first:100){totalCount pageInfo{endCursor hasNextPage} edges{node{path seriesCount}}}
              portal(search:"TAB1010",theme:"Energy"){edges{node{subjects hasData measures{path seriesCount}}}}
              metadata:portal(hasData:false,first:1){edges{node{hasData measures{name}}}} }
            """);
        Assert.Null(search["errors"]);

        var result = search["data"]!;
        Assert.Equal(3, (int)result["swedish"]!["edges"]![0]!["node"]!["seriesCount"]!);
        Assert.Equal("Employment rate", (string)result["jobs"]!["edges"]![0]!["node"]!["name"]!);
        Assert.Equal(0, (int)result["empty"]!["totalCount"]!);

        var page = result["all"]!;
        var measures = page["edges"]!.AsArray().ToList();
        while ((bool)page["pageInfo"]!["hasNextPage"]!)
        {
            var next = await Send(client, """
                query($after:String){discover(first:100,after:$after){pageInfo{endCursor hasNextPage} edges{node{path seriesCount}}}}
                """, new
            {
                after = (string)page["pageInfo"]!["endCursor"]!
            });
            Assert.Null(next["errors"]);
            page = next["data"]!["discover"]!;
            measures.AddRange(page["edges"]!.AsArray());
        }

        var all = measures.ToArray();
        Assert.Equal((int)result["all"]!["totalCount"]!, all.Length);
        Assert.Equal(3363, all.Select(e => (string)e!["node"]!["path"]!).Distinct().Count());
        Assert.Equal(1731607, all.Sum(e => (int)e!["node"]!["seriesCount"]!));

        var linked = result["portal"]!["edges"]![0]!["node"]!;
        Assert.True((bool)linked["hasData"]!);
        Assert.Equal("sweden.energy.electricitySupply", (string)linked["measures"]![0]!["path"]!);
        Assert.Empty(result["metadata"]!["edges"]![0]!["node"]!["measures"]!.AsArray());
        Assert.Equal(0, fake.Calls);
    }

    [Fact]
    public async Task AnnualFieldsPreserveUnitsAndSurveyGaps()
    {
        await using var app = Graph.Build([], store, b => b.UseTestServer());
        await app.StartAsync();
        var client = app.GetTestClient();

        foreach (var name in new[] { "Electricity", "ExplorePortal", "CompareById" })
        {
            Assert.Null((await Send(client, Example(name)))["errors"]);
        }

        var national = await Send(client, Example("Sweden"));
        Assert.Null(national["errors"]);

        var year = national["data"]!["sweden"]!["annual"]![2]!;
        Assert.Equal(2025, (int)year["year"]!);
        Assert.Equal(5039431, (int)year["transport"]!["passengerCarsInUse"]!["value"]!);
        Assert.Equal(17008.2, (double)year["transport"]!["domesticEmissions"]!["value"]!);
        Assert.Equal(21.82, (double)year["transport"]!["renewableShare"]!["value"]!);
        Assert.Equal("kt CO₂e", (string)year["transport"]!["domesticEmissions"]!["unit"]!);

        var health = await Send(client, Example("HealthByAge"));
        Assert.Null(health["errors"]);

        var selection = health["data"]!["sweden"]!["health"]!["generalHealth"]!["series"]!;
        Assert.Equal(1, (int)selection["totalCount"]!);

        var points = selection["edges"]![0]!["node"]!["observations"]!;
        Assert.Equal("NO_OBSERVATION", (string)points[1]!["status"]!);
        Assert.Null(points[1]!["value"]);
        Assert.Equal(66.9, (double)points[2]!["value"]!);

        var check = await Send(client, """
            {sweden{finance{policyRate{at(year:2025){value samples}}}
                    weather{stockholmTemperature{latest{year} at(year:2024){status value}}}
                    studentFinance{studentAidRecipients{latest{value}}}
                    energy{windPower{at(year:1986){status value flag}}}}}
            """);
        Assert.Null(check["errors"]);

        var areas = check["data"]!["sweden"]!;
        Assert.Equal(2.081325, (double)areas["finance"]!["policyRate"]!["at"]!["value"]!);
        Assert.Equal(2023, (int)areas["weather"]!["stockholmTemperature"]!["latest"]!["year"]!);
        Assert.Null(areas["weather"]!["stockholmTemperature"]!["at"]!["value"]);
        Assert.Equal(516742, (int)areas["studentFinance"]!["studentAidRecipients"]!["latest"]!["value"]!);
        Assert.Equal("..", (string)areas["energy"]!["windPower"]!["at"]!["flag"]!);
    }

    [Fact]
    public async Task FiltersAreBoundToTheGroupAndPage()
    {
        await using var app = Graph.Build([], store, b => b.UseTestServer());
        await app.StartAsync();
        var client = app.GetTestClient();

        const string query = """
            query($filters:[BreakdownFilter!], $after:String){
              sweden{energy{electricitySupply{
                series(filters:$filters,after:$after,first:1){
                  totalCount breakdowns{dimension options} edges{node{name}} pageInfo{endCursor}
                }
              }}}
            }
            """;
        object[] Plant(string value) => [new { dimension = "Plant type", value }];
        JsonNode Selection(JsonNode r) => r["data"]!["sweden"]!["energy"]!["electricitySupply"]!["series"]!;
        var first = Selection(await Send(client, query, new
        {
            filters = Plant("Wind")
        }));
        Assert.Equal(3, (int)first["totalCount"]!);

        var after = (string)first["pageInfo"]!["endCursor"]!;
        var second = Selection(await Send(client, query, new
        {
            after,
            filters = Plant("Wind")
        }));
        Assert.NotEqual(first["edges"]!.ToString(), second["edges"]!.ToString());
        Assert.Contains("INVALID_CURSOR", (await Send(client, query, new
        {
            after,
            filters = Plant("Solar")
        })).ToString());
        Assert.Contains("INVALID_FILTER", (await Send(client, query, new
        {
            filters = Plant("unknown")
        })).ToString());
        var isolated = await Send(client, """
            {sweden{annual(fromYear:2026,toYear:2024){year} energy{windPower{latest{value}}}}}
            """);
        Assert.Contains("INVALID_YEAR_RANGE", isolated.ToString());
        Assert.NotNull(isolated["data"]!["sweden"]!["energy"]);
    }
}
