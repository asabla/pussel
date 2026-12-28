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
            { discover(search:"ambulans"){edges{node{path concept{key}}}}
              sweden{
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
        // Ambulance crews also match the Swedish prefix. Response time remains the first result.
        var matches = result["discover"]!["edges"]!.AsArray();
        Assert.Contains(matches, edge => (string)edge!["node"]!["path"]! == "sweden.work.employeesBySector"
            && (string)edge["node"]!["concept"]!["key"]! == "occupationalMix");
        var match = matches[0]!["node"]!;
        Assert.Equal("sweden.publicSafety.emergencyResponse", (string)match["path"]!);
        Assert.Equal("emergencyServices", (string)match["concept"]!["key"]!);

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
}
