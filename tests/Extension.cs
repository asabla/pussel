using Microsoft.AspNetCore.TestHost;
using Pussel.Domains;
using Pussel.Providers;
using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task AnnualRowsUsePublishedFiguresAndKeepProvidersSeparate()
    {
        imports.Seed(files);
        Assert.All(Imports.All, j => Assert.Equal("ready", store.Status(j.Id, Scb.MaxAge).State));

        await using var app = Graph.Build([], store, b => b.UseTestServer());
        await app.StartAsync();
        var client = app.GetTestClient();

        var data = await Send(client, Example("AnnualStatistics"));
        Assert.True(data["errors"] == null, data.ToString());

        var years = data["data"]!["municipalityByCode"]!["annualStatistics"]!.AsArray();
        Assert.Equal([2023, 2024, 2025], years.Select(y => (int)y!["year"]!));
        Assert.Equal(188314, (int)years[1]!["children"]!["count"]!);
        Assert.Equal("PUBLISHED", (string)years[2]!["children"]!["method"]!);

        var movement = years[2]!["populationChange"]!;
        Assert.Equal(11348, (int)movement["births"]!);
        Assert.Equal(5995, (int)movement["deaths"]!);
        Assert.Equal(-1753, (int)movement["netMigration"]!);
        Assert.Equal(3665, (int)movement["growth"]!);
        Assert.Equal(30.6, (double)years[2]!["taxRates"]!["total"]!);
        Assert.Equal("Källa: Kolada", (string)years[2]!["taxRates"]!["attribution"]!);

        var county = await Send(client, Example("CountyStatistics"));
        Assert.True(county["errors"] == null, county.ToString());

        var row = county["data"]!["countyByCode"]!;
        Assert.Equal(2486251, (int)row["population"]!["count"]!);
        Assert.Equal(3008, (int)row["populationChange"]!["netMigration"]!);
        Assert.Equal(0, fake.Calls);
    }

    [Fact]
    public async Task CatalogueSearchPagesAndRefetchesOnlyApprovedResources()
    {
        await using var app = Graph.Build([], store, b => b.UseTestServer());
        await app.StartAsync();
        var client = app.GetTestClient();

        var all = await Send(client, Example("Datasets"));
        Assert.True(all["errors"] == null, all.ToString());
        Assert.Equal(9, all["data"]!["datasets"]!["edges"]!.AsArray().Count);
        const string query = """
            query($term:String,$cursor:String) {
                datasets(search:$term,first:2,after:$cursor) {
                    edges{node{id attribution}} pageInfo{endCursor hasNextPage}
                }
            }
            """;
        var first = await Send(client, query, new
        {
            term = "kolada"
        });
        var info = first["data"]!["datasets"]!["pageInfo"]!;
        Assert.True((bool)info["hasNextPage"]!);

        var cursor = (string)info["endCursor"]!;
        var last = await Send(client, query, new
        {
            term = "Kolada",
            cursor
        });
        var edge = Assert.Single(last["data"]!["datasets"]!["edges"]!.AsArray());
        var id = (string)edge!["node"]!["id"]!;
        var dataset = await Send(client, "query($id:ID!){node(id:$id){... on Dataset{uri firstYear lastYear}}}", new
        {
            id
        });
        Assert.Equal(2026, (int)dataset["data"]!["node"]!["lastYear"]!);
        Assert.Contains("api.kolada.se", dataset.ToString());
        Assert.Contains("INVALID_CURSOR", (await Send(client, query, new
        {
            term = "migration",
            cursor
        })).ToString());
        Assert.Equal(0, fake.Calls);
    }

    [Fact]
    public void HistoricalCoverageRespectsLifetimeAndBoundaryChanges()
    {
        imports.Seed(files);
        var geo = new Geography();
        var session = new ReadSession(store);
        Municipality Lookup(string code) => geo.Lookup(code, new(2024, 1, 1))!;
        var heby = geo.Lookup("1917", new(2001, 1, 1))!;
        Assert.Equal(13616, session.Population(heby, new(1999, 12, 31), "TOTAL").Count);
        Assert.Equal(130, session.Change(heby, 2000)!.Births);
        Assert.Null(session.Change(Lookup("0330"), 2002));
        Assert.Equal("OUTSIDE_MUNICIPALITY_LIFETIME", session.Population(Lookup("0330"), new(2002, 12, 31), "TOTAL").Status);
        Assert.Equal("NO_OBSERVATION", session.Population(Lookup("0380"), new(2002, 12, 31), "TOTAL").Status);
        Assert.Equal("NO_OBSERVATION", session.Population(geo.ByCountyCode("03")!, new(2006, 12, 31), "TOTAL").Status);
        Assert.Equal(12821, session.Population(Lookup("0330"), new(2003, 12, 31), "TOTAL").Count);

        var rates = session.Tax(Lookup("2101"), 2006)!;
        Assert.Null(rates.Total);
        Assert.Null(rates.Regional);
        Assert.NotNull(rates.Municipal);
        Assert.Equal(30.55, session.Tax(Lookup("0180"), 2026)!.Total);

        foreach (var year in Enumerable.Range(1999, 26))
        {
            var date = new DateOnly(year, 12, 31);
            foreach (var code in new[] { "0180", "1480", "1280", "2584" })
            {
                var place = Lookup(code);
                int? Read(string group) => session.Population(place, date, group).Count;
                Assert.Equal(Read("TOTAL"), Read("AGE_0_17") + Read("AGE_18_64") + Read("AGE_65_PLUS"));
            }
        }

        Assert.Equal(0, fake.Calls);
    }

    [Fact]
    public async Task FailedSourcesOnlyAffectTheirOwnFields()
    {
        Scb.Recent.Seed(imports, files);
        Scb.RecentChanges.Seed(imports, files);
        await using var app = Graph.Build([], store, b => b.UseTestServer());
        await app.StartAsync();
        var client = app.GetTestClient();

        const string query = """
            {municipalityByCode(code:"0180",validOn:"2025-12-31"){
                annualStatistics(fromYear:2025,toYear:2025){
                    population{count} populationChange{births} taxRates{total}
                }
            }}
            """;
        var pending = await Send(client, query);
        Assert.Contains("DATA_PENDING", pending.ToString());
        Assert.Equal("taxRates", (string)pending["errors"]![0]!["path"]![3]!);
        Assert.Contains("999239", pending.ToString());
        Assert.Contains("11348", pending.ToString());

        var tax = Kolada.Sources[^1];
        tax.Seed(imports, files);
        Assert.False(await imports.Refresh(tax, true, default));

        var retained = await Send(client, query);
        Assert.Null(retained["errors"]);
        Assert.Contains("30.6", retained.ToString());

        var invalid = await Send(client, """
            {municipalityByCode(code:"0180",validOn:"2025-12-31"){
              annualStatistics(fromYear:2025,toYear:2000){year}
            }}
            """);
        Assert.Contains("INVALID_YEAR_RANGE", invalid.ToString());
    }

    [Fact]
    public void RejectsMismatchedSourceCellsAndMeasurementUnits()
    {
        var job = Scb.Changes;
        var table = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(Path.Combine(files, job.File)))!;
        var original = table["value"]![0]!.GetValue<int>();
        table["value"]![0] = original + 1;
        byte[] Bytes() => System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(table);
        Assert.Throws<InvalidDataException>(() => job.Parse(Bytes(), clock.Current));
        table["value"]![0] = original;
        table["dimension"]!["ContentsCode"]!["category"]!["unit"]!["000002Z9"]!["base"] = "percent";
        Assert.Throws<InvalidDataException>(() => job.Parse(Bytes(), clock.Current));
    }
}
