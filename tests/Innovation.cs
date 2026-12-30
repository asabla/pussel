using Microsoft.AspNetCore.TestHost;
using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task DiscoveryConnectsInnovationRatesWhileKeepingTheirPopulationsSeparate()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("InnovationPopulations"));
        Assert.Null(response["errors"]);
        var data = response["data"]!;
        var concept = data["discover"]!["edges"]!.AsArray()
            .Select(edge => edge!["node"]!["concept"]!)
            .Single(item => (string)item["key"]! == "publicInnovation");

        var sweden = data["sweden"]!;
        var workplaces = Assert.Single(sweden["workplaces"]!["edges"]!.AsArray());
        var enterprises = Assert.Single(sweden["enterprises"]!["edges"]!.AsArray());
        var business = enterprises!["node"]!;
        Assert.Contains(concept["related"]!.AsArray(), related =>
            (string)related!["key"]! == (string)business["concept"]!["key"]!);
        Assert.Equal(51, (int)workplaces!["node"]!["fact"]!["value"]!);
        Assert.Equal(50, (int)business["fact"]!["value"]!);
    }
}
