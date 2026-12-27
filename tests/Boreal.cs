using Microsoft.AspNetCore.TestHost;
using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task DiscoveryScopesCoverageAndPreservesPopulationAndYear()
    {
        await using var app = Graph.Build([], store, b => b.UseTestServer());
        await app.StartAsync();
        var client = app.GetTestClient();

        var starter = await Send(client, Example("Boreal"));
        Assert.Null(starter["errors"]);

        var result = starter["data"]!["sweden"]!;
        var fixedNetwork = result["connectivity"]!["broadband"]!;
        Assert.Equal(96.12, (double)fixedNetwork["sparse"]!["value"]!);
        Assert.Equal(99.95, (double)fixedNetwork["dense"]!["value"]!);

        var gradient = result["healthEquity"]!["incomeGradient"]!;
        Assert.Equal(57.1, (double)gradient["lowest"]!["value"]!);
        Assert.Equal(77.8, (double)gradient["highest"]!["value"]!);
        Assert.Equal(2051, (int)gradient["lowestResponses"]!["value"]!);
        Assert.Equal("responses", (string)gradient["lowestResponses"]!["unit"]!);

        var comparison = await Send(client, Example("CompareBoreal"));
        Assert.Null(comparison["errors"]);
        Assert.Equal(new[] { 2018, 2020, 2021, 2022, 2024 },
            comparison["data"]!["sweden"]!["compare"]!["commonYears"]!.AsArray().Select(y => (int)y!).ToArray());
        var survey = await Send(client, Example("Participation"));
        Assert.Null(survey["errors"]);

        var participation = survey["data"]!["sweden"]!["digitalInclusion"]!["participation"]!;
        Assert.Equal(12410, (int)participation["helpAnswers"]!["value"]!);
        Assert.Equal(12487, (int)participation["inclusionAnswers"]!["value"]!);

        var lookup = await Send(client, """
            { rural:discover(search:"bredband glesbygd"){edges{node{path seriesCount concept{key}}}}
              income:discover(search:"inkomst hälsa"){edges{node{path}}}
              wellbeing:discover(search:"mental health unemployed"){edges{node{path}}}
              sweden {
                migration { netMoves { observations(fromYear:2024,toYear:2025){value source{portalUri}} } }
                healthEquity { incomeGradient(year:2023){lowest{status value}} }
              } }
            """);
        Assert.Null(lookup["errors"]);

        var data = lookup["data"]!;
        var speed = data["rural"]!["edges"]!.AsArray().Select(e => e!["node"]!)
            .Single(n => (string)n["path"]! == "sweden.connectivity.broadbandSpeeds");
        Assert.Equal("broadbandAccess", (string)speed["concept"]!["key"]!);
        Assert.Equal(14, (int)speed["seriesCount"]!);
        Assert.Contains("sweden.healthEquity.perceivedHealth", data["income"]!.ToString());
        Assert.Contains("sweden.healthEquity.psychologicalHealth", data["wellbeing"]!.ToString());

        var points = data["sweden"]!["migration"]!["netMoves"]!["observations"]!.AsArray();
        Assert.Equal(29748, (int)points[0]!["value"]!);
        Assert.Equal(11951, (int)points[1]!["value"]!);
        Assert.EndsWith("/TAB6039", (string)points[0]!["source"]!["portalUri"]!);
        Assert.EndsWith("/TAB6656", (string)points[1]!["source"]!["portalUri"]!);

        var gap = data["sweden"]!["healthEquity"]!["incomeGradient"]!["lowest"]!;
        Assert.Equal("NO_OBSERVATION", (string)gap["status"]!);
        Assert.Null(gap["value"]);
    }
}
