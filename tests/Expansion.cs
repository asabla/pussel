using Microsoft.AspNetCore.TestHost;
using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task AnnualDomainsRetainUnitsAndPublicationPeriods()
    {
        await using var app = Graph.Build([], store, b => b.UseTestServer());
        await app.StartAsync();
        var client = app.GetTestClient();

        var response = await Send(client, Example("Expansion"));
        Assert.Null(response["errors"]);

        var country = response["data"]!["sweden"]!;
        Assert.Equal(25792, (int)country["housing"]!["construction"]!["apartments"]!["value"]!);
        Assert.Equal(1419, (int)country["housing"]!["market"]!["medianRent"]!["value"]!);
        Assert.Equal(38300, (int)country["labourMarket"]!["salary"]!["median"]!["value"]!);

        var courts = country["justice"]!["courts"]!;
        Assert.Equal(250312, (int)courts["filed"]!["value"]!);
        Assert.Equal(89670, (int)courts["pending"]!["value"]!);
        Assert.Equal("Domstolsverket", (string)courts["filed"]!["source"]!["publisher"]!);
        Assert.Equal(14632, (int)country["justice"]!["bankruptcies"]!["filed"]!["value"]!);

        var grid = country["energy"]!["grid"]!;
        Assert.Equal(1128, (int)grid["batteryPower"]!["value"]!);
        Assert.Equal("MW", (string)grid["batteryPower"]!["unit"]!);
        Assert.Equal(1172, (int)grid["storageCapacity"]!["value"]!);
        Assert.Equal("MWh", (string)grid["storageCapacity"]!["unit"]!);

        var growth = country["forestry"]!["balance"]!["growth"]!;
        Assert.Equal(127.6, (double)growth["value"]!);
        Assert.Equal("SLU Riksskogstaxeringen", (string)growth["source"]!["publisher"]!);

        var adoption = country["digital"]!["adoption"]!;
        Assert.Equal(35, (int)adoption["ai"]!["value"]!);
        Assert.Equal("percentage points", (string)adoption["aiMarginOfError"]!["unit"]!);

        var extra = await Send(client, """
            {sweden{
                justice{courts(year:2025,level:MIGRATION){filed{value}}}
                work{salary(year:2022,sex:FEMALE){median{value}}}
                labourMarket{salary(year:2023,sex:FEMALE){median{value}}}
                forestry{balance(year:2025){growth{status value}}}
            }}
            """);
        Assert.Null(extra["errors"]);

        var other = extra["data"]!["sweden"]!;
        Assert.Equal(66107, (int)other["justice"]!["courts"]!["filed"]!["value"]!);
        Assert.Equal(33000, (int)other["work"]!["salary"]!["median"]!["value"]!);
        Assert.Equal(34300, (int)other["labourMarket"]!["salary"]!["median"]!["value"]!);

        var gap = other["forestry"]!["balance"]!["growth"]!;
        Assert.Equal("NO_OBSERVATION", (string)gap["status"]!);
        Assert.Null(gap["value"]);
        Assert.Equal(0, fake.Calls);
    }

    [Fact]
    public async Task NewDomainsSupportComparisonAndDiscoveryWithoutProviderCodes()
    {
        await using var app = Graph.Build([], store, b => b.UseTestServer());
        await app.StartAsync();
        var client = app.GetTestClient();

        var response = await Send(client, Example("CompareFilings"));
        Assert.Null(response["errors"]);

        var comparison = response["data"]!["sweden"]!["compare"]!;
        Assert.Equal(6, comparison["commonYears"]!.AsArray().Count);

        var values = comparison["rows"]![5]!["readings"]!.AsArray().Select(v => (int)v!["value"]!);
        Assert.Equal(new[] { 250312, 249168, 14632, 1419 }, values);

        var result = await Send(client, """
            {sweden{
              findSeries(selection:{justice:{caseload:{stage:"Filed"}}}){totalCount}
              annual(fromYear:2025,toYear:2025){
                justice{districtCourtFilings{value}} digital{aiUse{value}}
              }
            }
            discover(search:"virkesförråd"){edges{node{path}}}}
            """);
        Assert.Null(result["errors"]);
        Assert.Equal(8, (int)result["data"]!["sweden"]!["findSeries"]!["totalCount"]!);
        Assert.Contains("sweden.forestry.standingTimber", result["data"]!["discover"]!.ToString());

        var row = result["data"]!["sweden"]!["annual"]![0]!;
        Assert.Equal(250312, (int)row["justice"]!["districtCourtFilings"]!["value"]!);
        Assert.Equal(35, (int)row["digital"]!["aiUse"]!["value"]!);

        var invalid = await Send(client, """
            {sweden{findSeries(selection:{justice:{caseload:{stage:"invented"}}}){totalCount}}}
            """);
        Assert.Contains("INVALID_FILTER", invalid.ToString());
    }
}
