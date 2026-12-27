using Microsoft.AspNetCore.TestHost;
using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task SocietyFactsSelectReviewedTotalsAcrossPublications()
    {
        await using var app = Graph.Build([], store, b => b.UseTestServer());
        await app.StartAsync();
        var client = app.GetTestClient();

        var response = await Send(client, Example("Society"));
        Assert.Null(response["errors"]);

        var country = response["data"]!["sweden"]!;
        var pop = country["demography"]!["population"]!;
        Assert.Equal(10605529, (int)pop["residents"]!["value"]!);
        Assert.Equal(97491, (int)pop["births"]!["value"]!);
        Assert.Equal(92212, (int)pop["deaths"]!["value"]!);

        var benefits = country["incomeSupport"]!["insurance"]!;
        Assert.Equal(311463, (int)benefits["recipients"]!["value"]!);
        Assert.Equal(318350257, (int)benefits["repaymentClaims"]!["value"]!);

        var collection = country["debtEnforcement"]!["collection"]!;
        Assert.Equal(449703, (int)collection["people"]!["value"]!);
        Assert.Equal(154076003292L, (long)collection["outstanding"]!["value"]!);
        Assert.Equal(33456, (int)collection["reliefApplications"]!["value"]!);
        Assert.Equal(39949, (int)country["transport"]!["driving"]!["revoked"]!["value"]!);
        Assert.Equal(49600, (int)country["commerce"]!["goods"]!["balance"]!["value"]!);
        Assert.Equal(-101540, (int)country["commerce"]!["services"]!["balance"]!["value"]!);
        Assert.Equal(84.2, (double)country["elections"]!["participation"]!["riksdag"]!["value"]!);
        Assert.Equal(0, fake.Calls);
    }

    [Fact]
    public async Task NewDomainsSupportSearchAndComparisonsWithoutFillingGaps()
    {
        await using var app = Graph.Build([], store, b => b.UseTestServer());
        await app.StartAsync();
        var client = app.GetTestClient();

        var result = await Send(client, Example("IncomeAndDebt"));
        Assert.Null(result["errors"]);

        var compare = result["data"]!["sweden"]!["compare"]!;
        Assert.Equal("NO_OBSERVATION", (string)compare["rows"]![5]!["readings"]![3]!["status"]!);
        Assert.Equal(4, (int)compare["rows"]![4]!["readings"]![3]!["value"]!);
        Assert.Equal(2, compare["columns"]!.AsArray().Select(c => (string)c!["series"]!["source"]!["publisher"]!).Distinct().Count());

        var response = await Send(client, """
            { discover(search:"skuldsanering"){edges{node{path concept{key}}}}
              sweden {
                elections { participation(year:2025) { riksdag { status value } } }
                labourMarket { insurance(year:2025) { recipients { value } } }
                findSeries(selection:{elections:{seats:{assembly:"Riksdag",party:"The Moderate Party"}}}){
                  totalCount edges{node{latest{year value}}}
                }
                injuries:findSeries(selection:{transport:{collisionOutcomes:{outcome:"Injuries"}}},year:2025){totalCount}
              }
            }
            """);
        Assert.Null(response["errors"]);

        var data = response["data"]!;
        Assert.Contains(data["discover"]!["edges"]!.AsArray(), e =>
            (string)e!["node"]!["concept"]!["key"]! == "personalLiabilities");
        var country = data["sweden"]!;
        Assert.Equal(311463, (int)country["labourMarket"]!["insurance"]!["recipients"]!["value"]!);
        Assert.Equal("NO_OBSERVATION", (string)country["elections"]!["participation"]!["riksdag"]!["status"]!);
        Assert.Equal(0, (int)country["injuries"]!["totalCount"]!);

        var seats = country["findSeries"]!;
        Assert.Equal(1, (int)seats["totalCount"]!);
        Assert.Equal(68, (int)seats["edges"]![0]!["node"]!["latest"]!["value"]!);
        Assert.Equal(2022, (int)seats["edges"]![0]!["node"]!["latest"]!["year"]!);
    }
}
