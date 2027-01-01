using System.Text.Json.Nodes;
using Microsoft.AspNetCore.TestHost;
using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task DiscoverySeparatesMetadataFromQueryableAnnualSources()
    {
        await using var app = Graph.Build([], store, b => b.UseTestServer());
        await app.StartAsync();
        var client = app.GetTestClient();

        var schema = await Send(client, """{__type(name:"Query"){fields(includeDeprecated:true){name}}}""");
        Assert.Null(schema["errors"]);
        Assert.Contains("indicators", schema.ToString());

        var result = await Send(client, """
            {coverage{records datasets datasetSeries services serviceEndpoints serviceAccessUrls
                      distributions serviceDistributions missingDistributions linkedRecords series observations sources{id provider}}
             portal(search:"TAB1010",format:"JSON",hasData:true){totalCount edges{node{kind uri sourceIds}}}
             unknown:portalResource(uri:"https://example.invalid/"){title}
             wind:indicators(portalUri:"https://statistikdatabasen.scb.se/dataset/TAB1010",
                  selections:["Prodslag=Vind","ContentsCode=EN0105A4"], year:2025){
                 totalCount edges{node{id unit source{publisher}}}}
            }
            """);
        Assert.Null(result["errors"]);

        var data = result["data"]!;
        var c = data["coverage"]!;
        Assert.Equal(27085, (int)c["records"]!);
        Assert.Equal(26479, (int)c["datasets"]!);
        Assert.Equal(13, (int)c["datasetSeries"]!);
        Assert.Equal(593, (int)c["services"]!);
        Assert.Equal(566, (int)c["serviceEndpoints"]!);
        Assert.Equal(8334, (int)c["serviceAccessUrls"]!);
        Assert.Equal(0, (int)c["missingDistributions"]!);
        Assert.Equal(10979, (int)c["linkedRecords"]!);
        Assert.Equal(4228288, (int)c["series"]!);
        Assert.Equal(32371587, (int)c["observations"]!);
        Assert.Equal(11212, c["sources"]!.AsArray().Count);
        Assert.Equal(98, c["sources"]!.AsArray().Select(s => (string)s!["provider"]!).Distinct().Count());
        Assert.Null(data["unknown"]);
        Assert.Equal("TAB1010", (string)data["portal"]!["edges"]![0]!["node"]!["sourceIds"]![0]!);
        Assert.Equal(1, (int)data["wind"]!["totalCount"]!);
        Assert.Equal("TAB1010:Vind:EN0105A4", (string)data["wind"]!["edges"]![0]!["node"]!["id"]!);

        var page = await Send(client, Example("Portal"));
        Assert.Null(page["errors"]);

        var cursor = (string)page["data"]!["portal"]!["pageInfo"]!["endCursor"]!;
        var next = await Send(client, Example("Portal"), new
        {
            after = cursor
        });
        Assert.Null(next["errors"]);
        Assert.NotEqual(page["data"]!["portal"]!["edges"]![0]!.ToString(), next["data"]!["portal"]!["edges"]![0]!.ToString());

        var invalid = await Send(client, "query($after:String){portal(after:$after,kind:SERVICE){totalCount}}", new
        {
            after = cursor
        });
        Assert.Contains("INVALID_CURSOR", invalid.ToString());
        Assert.Equal(0, fake.Calls);
    }

    [Fact]
    public async Task NationalPanelsKeepUnitsFlagsAndMissingYears()
    {
        await using var app = Graph.Build([], store, b => b.UseTestServer());
        await app.StartAsync();
        var client = app.GetTestClient();

        foreach (var name in new[] { "Sweden", "Indicators", "Finance", "Health" })
        {
            Assert.Null((await Send(client, Example(name)))["errors"]);
        }

        var result = await Send(client, """
            {compare(ids:["TAB1010:Vind:EN0105A4","SMHI98210","SEKUSDPMI","sdg_07_40:REN:PC",
                          "FOHM-hlv1allmaald:01:01:30:00","CSN-SUSMSVE11:0:0:0:2:0"],
                     fromYear:2023,toYear:2025){
              columns{id unit} rows{year values flags samples}}
             old:compare(ids:["TAB1010:sol:EN0105A4"],fromYear:1986,toYear:1986){rows{values flags}}}
            """);
        Assert.Null(result["errors"]);

        var panel = result["data"]!["compare"]!;
        Assert.Equal("GWh", (string)panel["columns"]![0]!["unit"]!);

        var rows = panel["rows"]!;
        Assert.Equal(12, (int)rows[0]!["samples"]![1]!);
        Assert.Null(rows[1]!["values"]![1]);
        Assert.Equal(69.1, (double)rows[1]!["values"]![4]!);
        Assert.Null(rows[2]!["values"]![4]);
        Assert.Equal(516742, (int)rows[2]!["values"]![5]!);
        Assert.Equal(38971, (int)rows[2]!["values"]![0]!);
        Assert.Equal(9.819097, (double)rows[2]!["values"]![2]!);
        Assert.Equal(67.369, (double)rows[2]!["values"]![3]!);

        var old = result["data"]!["old"]!["rows"]![0]!;
        Assert.Null(old["values"]![0]);
        Assert.Equal("..", (string)old["flags"]![0]!);

        foreach (var query in new[] {
            """{compare(ids:["missing"],fromYear:2020,toYear:2025){rows{year}}}""",
            """{compare(ids:["SEKUSDPMI","SEKUSDPMI"],fromYear:2020,toYear:2025){rows{year}}}""",
            """{compare(ids:["SEKUSDPMI"],fromYear:2025,toYear:2024){rows{year}}}""",
            """{portal(first:101){totalCount}}""",
            """{indicators(selections:["invalid"]){totalCount}}"""})
        {
            Assert.NotNull((await Send(client, query))["errors"]);
        }
    }
}
