using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task HotelSeasonsSeparateGuestNightsFromRevenue()
    {
        var sweden = await QueryWithDiscovery("HotelSeason", "visitorEconomy");
        var tourism = sweden["tourism"]!;
        Assert.Equal(5593937, (int)tourism["previous"]!["july"]!["value"]!);
        var season = tourism["current"]!;
        Assert.Equal(2524202, (int)season["january"]!["value"]!);
        Assert.Equal(5661762, (int)season["july"]!["value"]!);
        Assert.Equal("nights", (string)season["july"]!["unit"]!);
        Assert.Equal("Tillväxtverket", (string)season["july"]!["source"]!["publisher"]!);

        var revenue = SelectedFact(sweden, "revenue");
        Assert.Equal(3696686563L, (long)revenue["value"]!);
        Assert.Equal("SEK", (string)revenue["unit"]!);
    }

    [Fact]
    public async Task RevisedEmploymentEstimatesDistinguishJulyFromTheFullYear()
    {
        var sweden = await QueryWithDiscovery("HouseholdEmployment", "labourParticipation");
        var rates = sweden["work"]!["householdEmployment"]!;
        Assert.Equal(88.8, (double)rates["withChildren"]!["value"]!);
        Assert.Equal(59.1, (double)rates["withoutChildren"]!["value"]!);
        Assert.Equal(77.6, (double)SelectedFact(sweden, "july")["value"]!);
    }

    [Fact]
    public async Task SeparationRateUsesThePublishedGroupOfChildrenUnderEighteen()
    {
        var sweden = await QueryWithDiscovery("ChildSeparation", "familyChanges");
        var separation = sweden["childhood"]!["childSeparation"]!;
        Assert.Equal(55211, (int)separation["affected"]!["value"]!);
        Assert.Equal(1747526, (int)separation["population"]!["value"]!);
        Assert.Equal(3.2, (double)separation["share"]!["value"]!);
    }

    [Fact]
    public async Task EmploymentIn2023CanBeSelectedForThe2015ReceptionCohort()
    {
        var sweden = await QueryWithDiscovery("SettlementWork", "refugeeSettlement");
        var rates = sweden["migration"]!["settlementWork"]!;
        Assert.Equal(55.2, (double)rates["belowUpperSecondary"]!["value"]!);
        Assert.Equal(72.9, (double)rates["upperSecondary"]!["value"]!);
        Assert.Equal(68.8, (double)rates["postSecondary"]!["value"]!);
        Assert.Equal(65.6, (double)SelectedFact(sweden, "cohort")["value"]!);
    }

    [Fact]
    public async Task DoctoralCareersUseTheFollowUpYearForBothSexes()
    {
        var sweden = await QueryWithDiscovery("DoctoralWork", "doctoralCareers");
        var medicine = sweden["higherEducation"]!["doctoralWork"]!;
        Assert.Equal(489, (int)medicine["women"]!["value"]!);
        Assert.Equal(590, (int)medicine["men"]!["value"]!);
    }

    [Fact]
    public async Task FloorAreaUsesAllLayoutsWithinEachBuildingType()
    {
        var sweden = await QueryWithDiscovery("NewDwellingSize", "buildingProjects");
        var area = sweden["housing"]!["dwellingSize"]!;
        Assert.Equal(69.9, (double)area["apartments"]!["value"]!);
        Assert.Equal(124.5, (double)area["houses"]!["value"]!);
        Assert.Equal("m²", (string)area["houses"]!["unit"]!);
    }

    [Fact]
    public async Task EarlierGoodsTradeRetainsThePublishedScale()
    {
        var sweden = await QueryWithDiscovery("HistoricalGoodsTrade", "merchandise");
        var trade = sweden["commerce"]!["historicalGoodsTrade"]!;
        Assert.Equal(1097902541, (int)trade["imports"]!["value"]!);
        Assert.Equal(1194411385, (int)trade["exports"]!["value"]!);
        Assert.Equal("thousand SEK", (string)trade["exports"]!["unit"]!);
    }

    [Fact]
    public async Task TrailheadsAndBathingSitesShareTheSameCoordinateOrder()
    {
        var sweden = await QueryWithDiscovery("TrailAccess", "outdoorFacilities");
        foreach (var (group, count) in new[] { ("trails", 7), ("beaches", 9) })
        {
            var edge = Assert.Single(sweden[group]!["edges"]!.AsArray());
            var sites = edge!["node"]!["locations"]!;
            Assert.Equal(count, (int)sites["totalCount"]!);
            Assert.All(sites["edges"]!.AsArray(), site =>
            {
                Assert.InRange((double)site!["node"]!["latitude"]!, 58.8, 59.5);
                Assert.InRange((double)site["node"]!["longitude"]!, 17.1, 18);
            });
        }
    }
}
