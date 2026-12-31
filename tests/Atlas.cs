using Microsoft.AspNetCore.TestHost;
using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task DiscoveryAndComparisonUseCanonicalMeasuresAcrossPublications()
    {
        await using var app = Graph.Build([], store, b => b.UseTestServer());
        await app.StartAsync();
        var client = app.GetTestClient();

        var atlas = await Send(client, Example("Atlas"));
        Assert.Null(atlas["errors"]);

        var country = atlas["data"]!["sweden"]!;
        Assert.Equal(246676, (int)country["socialAssistance"]!["assistancePeople"]!["latest"]!["value"]!);
        Assert.Equal(266382, (int)country["civilSociety"]!["organisationCount"]!["latest"]!["value"]!);
        Assert.Equal(266.3, (double)country["health"]!["strokeIncidence"]!["latest"]!["value"]!);
        Assert.Equal(80920, (int)country["water"]!["coastalNitrogen"]!["latest"]!["value"]!);

        var comparison = await Send(client, Example("CompareAtlas"));
        Assert.Null(comparison["errors"]);
        Assert.Equal(new[] { 2023, 2024, 2025 },
            comparison["data"]!["sweden"]!["compare"]!["commonYears"]!.AsArray().Select(y => (int)y!));
        var response = await Send(client, """
            { sweden{
                tourism{
                  hotelNights{observations(fromYear:2021,toYear:2025){year value source{portalUri}}}
                  accommodation(year:2025){hotelNights{value source{portalUri}}}
                }
                taxation{taxableIncome{observations(fromYear:2017,toYear:2025){year value source{portalUri}}}}
                environment{buildings(year:2025){energy{status value}}}
              }
            }
            """);
        Assert.Null(response["errors"]);

        var result = response["data"]!;
        var tourism = result["sweden"]!["tourism"]!;
        var nights = tourism["hotelNights"]!["observations"]!.AsArray();
        Assert.Equal(5, nights.Count);
        Assert.Equal(29108968, (int)nights[0]!["value"]!);
        Assert.Equal(43138234, (int)nights[4]!["value"]!);
        Assert.NotEqual((string)nights[0]!["source"]!["portalUri"]!, (string)nights[1]!["source"]!["portalUri"]!);
        Assert.Equal((string)nights[4]!["source"]!["portalUri"]!,
            (string)tourism["accommodation"]!["hotelNights"]!["source"]!["portalUri"]!);
        var income = result["sweden"]!["taxation"]!["taxableIncome"]!["observations"]!.AsArray();
        Assert.Equal(9, income.Select(r => (string)r!["source"]!["portalUri"]!).Distinct().Count());
        Assert.Equal(2971808963000L, (long)income[8]!["value"]!);
        Assert.Equal("NO_OBSERVATION", (string)result["sweden"]!["environment"]!["buildings"]!["energy"]!["status"]!);
        Assert.Equal(0, fake.Calls);
    }

    [Fact]
    public async Task AmbulanceSearchRanksResponseTimesFirstAndIncludesCrewOccupations()
    {
        await using var app = Graph.Build([], store, b => b.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        // New pay and occupation measures can move crew matches past the default page.
        var matches = new List<(string Path, string Concept)>();
        string? after = null;
        do
        {
            var response = await Send(client, """
                query($after:String) {
                  discover(search:"ambulans", after:$after) {
                    totalCount
                    edges { node { path concept { key } } }
                    pageInfo { endCursor hasNextPage }
                  }
                }
                """, new
            {
                after
            });
            Assert.Null(response["errors"]);
            var page = response["data"]!["discover"]!;
            var edges = page["edges"]!.AsArray();
            Assert.NotEmpty(edges);
            foreach (var edge in edges)
            {
                var node = edge!["node"]!;
                matches.Add(((string)node["path"]!, (string)node["concept"]!["key"]!));
            }

            var info = page["pageInfo"]!;
            after = (bool)info["hasNextPage"]! ? (string)info["endCursor"]! : null;
            Assert.True(matches.Count <= (int)page["totalCount"]!);
        } while (after != null);

        Assert.Equal(("sweden.publicSafety.emergencyResponse", "emergencyServices"), matches[0]);
        Assert.Contains(("sweden.work.employeesBySector", "occupationalMix"), matches);
    }
}
