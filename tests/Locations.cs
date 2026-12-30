using Microsoft.AspNetCore.TestHost;
using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task DiscoveryReturnsMappedSitesInsideTheRequestedBounds()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("MonitoringSites"));
        Assert.Null(response["errors"]);
        var hits = response["data"]!["discover"]!["edges"]!.AsArray().Select(edge => edge!["node"]!);
        var wildlife = Assert.Single(hits, hit => (string)hit["path"]! == "sweden.environment.wildlifeSurveySites");
        Assert.Empty(wildlife["series"]!["edges"]!.AsArray());
        var measure = Assert.Single(hits, hit => (string)hit["path"]! == "sweden.environment.monitoringSites");
        Assert.Equal("environmentalMonitoring", (string)measure["concept"]!["key"]!);
        var series = measure["series"]!["edges"]!.AsArray().Single()!["node"]!;
        Assert.Equal("Naturvårdsverket", (string)series["source"]!["publisher"]!);
        Assert.Equal(774, (int)series["latest"]!["value"]!);
        var page = series["locations"]!;
        Assert.Equal("2026-12-28", (string)page["snapshot"]!);
        Assert.Equal(40, (int)page["totalCount"]!);
        Assert.True((bool)page["pageInfo"]!["hasNextPage"]!);
        var first = page["edges"]![0]!["node"]!;
        Assert.Equal("Stockholm Sveavägen 88 Gata", (string)first["name"]!);
        Assert.Equal(18.058494, (double)first["longitude"]!);
        Assert.Equal(59.341076, (double)first["latitude"]!);
    }

    [Fact]
    public async Task DiscoveryRejectsAnUnknownProgrammeAcrossMonitoringMeasures()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var query = Example("MonitoringSites").Replace("Air quality", "Unknown programme", StringComparison.Ordinal);
        var response = await Send(client, query);
        Assert.Contains("INVALID_FILTER", response["errors"]!.ToString());
    }

    [Fact]
    public async Task LocationCursorsAreScopedToTheFilteredSnapshot()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        const string query = """
            query Page($after: String, $name: String) {
              sweden { environment { airMonitoringSites {
                locations(first: 1, after: $after, search: $name) {
                  totalCount edges { node { id } } pageInfo { endCursor }
                }
              } } }
            }
            """;
        const string name = "hornsgatan";
        var first = await Send(client, query, new
        {
            name
        });
        var page = first["data"]!["sweden"]!["environment"]!["airMonitoringSites"]!["locations"]!;
        Assert.Equal(3, (int)page["totalCount"]!);
        var after = (string)page["pageInfo"]!["endCursor"]!;
        var second = await Send(client, query, new
        {
            after,
            name
        });
        Assert.Null(second["errors"]);
        var next = second["data"]!["sweden"]!["environment"]!["airMonitoringSites"]!["locations"]!;
        Assert.NotEqual(page["edges"]!.ToString(), next["edges"]!.ToString());
        var changed = await Send(client, query, new
        {
            after,
            name = "Stockholm"
        });
        Assert.Contains("INVALID_CURSOR", changed.ToString());

        var invalid = await Send(client, """
            {sweden{environment{airMonitoringSites{
              locations(within:{west:20 east:15 south:58 north:60}){totalCount}
            }}}}
            """);
        Assert.Contains("INVALID_BOUNDS", invalid.ToString());
    }

    [Fact]
    public async Task ARegisterSnapshotDoesNotImplyHistoricalMeasurements()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, """
            {sweden{
              environment{
                farmlandSites{
                  at(year:2025){status}
                  locations(within:{west:12.796283 east:12.796283 south:56.214481 north:56.214481}){totalCount}
                }
                networks(year:2026){pollutants{value} radiation{value}}
              }
              housing{registeredHouseholds{locations{totalCount} at(year:2026){status}}}
            }}
            """);
        Assert.Null(response["errors"]);
        var sweden = response["data"]!["sweden"]!;
        var environment = sweden["environment"]!;
        Assert.Equal(1, (int)environment["farmlandSites"]!["locations"]!["totalCount"]!);
        Assert.Equal("NO_OBSERVATION", (string)environment["farmlandSites"]!["at"]!["status"]!);
        Assert.Equal(15843, (int)environment["networks"]!["pollutants"]!["value"]!);
        Assert.Equal(80, (int)environment["networks"]!["radiation"]!["value"]!);
        var households = sweden["housing"]!["registeredHouseholds"]!;
        Assert.Null(households["locations"]);
        Assert.Equal("NO_OBSERVATION", (string)households["at"]!["status"]!);
    }
}
