using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task PopulationTargetsShareTheSameBaseYear()
    {
        var sweden = await QueryWithDiscovery("SkaneOutlook", "populationProjections");
        var outlook = sweden["demography"]!["skaneOutlook"]!;
        Assert.Equal("Region Skåne", (string)outlook["womenBase"]!["source"]!["publisher"]!);
        Assert.Equal(9373, (double)outlook["womenBase"]!["value"]!);
        Assert.Equal(4656, (double)outlook["menBase"]!["value"]!);
        Assert.Equal(8878.821224524389, (double)outlook["menProjected"]!["value"]!);

        var row = sweden["compare"]!["rows"]![0]!;
        Assert.Equal(2025, (int)row["year"]!);
        Assert.Equal(14310.016252483325, (double)row["readings"]![1]!["value"]!);
        Assert.Equal((double)outlook["womenProjected"]!["value"]!, (double)row["readings"]![1]!["value"]!);
    }

    [Fact]
    public async Task CountyFrameUsesLongitudeForEastAndLatitudeForNorth()
    {
        var sweden = await QueryWithDiscovery("CountyFrame", "administrativeGeography");
        var frame = sweden["landUse"]!["countyFrame"]!;
        Assert.Equal("Västra Götalandsregionen", (string)frame["west"]!["source"]!["publisher"]!);
        Assert.Equal("degrees", (string)frame["west"]!["unit"]!);
        Assert.Equal(12.459082, (double)frame["west"]!["value"]!);
        Assert.Equal(14.594618, (double)frame["east"]!["value"]!);
        Assert.Equal(55.340044, (double)frame["south"]!["value"]!);
        Assert.Equal(56.532822, (double)frame["north"]!["value"]!);
    }

    [Fact]
    public async Task SurveyMarginsAreReportedInPercentagePoints()
    {
        var sweden = await QueryWithDiscovery("MayOpinions", "internationalAttitudes");
        var opinions = sweden["publicOpinion"]!["mayOpinions"]!;
        Assert.Equal(32, (double)opinions["euro"]!["value"]!);
        Assert.Equal(68.7, (double)opinions["nato"]!["value"]!);

        var readings = sweden["compare"]!["rows"]![1]!["readings"]!;
        Assert.Equal(64.4, (double)readings[0]!["value"]!);
        Assert.Equal("%", (string)readings[0]!["unit"]!);
        Assert.Equal(1.5, (double)readings[1]!["value"]!);
        Assert.Equal("percentage points", (string)readings[1]!["unit"]!);
    }

    [Fact]
    public async Task GreenSecuritiesUseTheMatchingSecuritiesBalance()
    {
        var sweden = await QueryWithDiscovery("GreenDebt", "debtSecurities");
        var balances = sweden["finance"]!["greenDebt"]!;
        Assert.Equal(20000, (double)balances["green"]!["value"]!);
        Assert.Equal(1159222, (double)balances["all"]!["value"]!);
        Assert.Equal("million SEK", (string)balances["all"]!["unit"]!);
        var debt = sweden["governmentAccounts"]!["decemberDebt"]!;
        Assert.Equal(1243878, (double)debt["total"]!["value"]!);
    }

    [Fact]
    public async Task DieselDeliveriesAndStockChangesKeepTheirPhysicalUnits()
    {
        var sweden = await QueryWithDiscovery("JanuaryEnergy", "fuelBalance");
        var supply = sweden["energy"]!["dieselSupply"]!;
        Assert.Equal(431552, (double)supply["domestic"]!["value"]!);
        Assert.Equal("m³", (string)supply["domestic"]!["unit"]!);
        Assert.Equal(-25035, (double)supply["stockChange"]!["value"]!);
        Assert.Equal("tonnes", (string)supply["stockChange"]!["unit"]!);
    }

    [Fact]
    public async Task PassengerOpinionsAndPublicOpinionsRemainDistinct()
    {
        var sweden = await QueryWithDiscovery("PublicServices", "publicTransport");
        var satisfaction = sweden["transport"]!["transportOpinions"]!;
        Assert.Equal(53, (double)satisfaction["public"]!["value"]!);
        Assert.Equal(59.3, (double)satisfaction["passengers"]!["value"]!);
        var visits = sweden["hospitalCare"]!["psychiatryWaitingTimes"]!;
        Assert.Equal(89.9874481, (double)visits["children"]!["value"]!);
        Assert.Equal(81.84668648, (double)visits["general"]!["value"]!);
    }
}
