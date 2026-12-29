using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task FourthQuarterServiceTradeAgreesAcrossPartnersAndActivities()
    {
        var sweden = await QueryWithDiscovery("TradeInServices", "serviceFlows");
        var trade = sweden["commerce"]!["fourthQuarterServices"]!;
        Assert.Equal(355095, (int)trade["exports"]!["value"]!);
        Assert.Equal(377717, (int)trade["imports"]!["value"]!);
        Assert.Equal(-22622, (int)trade["balance"]!["value"]!);
        Assert.Equal("million SEK", (string)trade["balance"]!["unit"]!);

        var rows = sweden["compare"]!["rows"]!;
        Assert.Equal(-8619, (int)rows[0]!["readings"]![1]!["value"]!);
        Assert.Equal(355095, (int)rows[1]!["readings"]![0]!["value"]!);
    }

    [Fact]
    public async Task CorporateAssetsSeparateYearEndBalancesFromQuarterlyFlows()
    {
        var sweden = await QueryWithDiscovery("EnterpriseMargins", "enterprisePerformance");
        var business = sweden["business"]!;
        var assets = business["yearEndCorporateAssets"]!;
        Assert.Equal(13690138, (int)assets["balance"]!["value"]!);
        Assert.Equal(80013, (int)assets["transactions"]!["value"]!);
        Assert.Equal(10.1, (double)business["fourthQuarterMargins"]!["margin"]!["value"]!);
        Assert.Equal(78200, (int)sweden["work"]!["quarterlyMatching"]!["immediate"]!["value"]!);
    }

    [Fact]
    public async Task RespiratorySeasonsUseTheYearInWhichJuneFalls()
    {
        var sweden = await QueryWithDiscovery("SeasonalMortality", "respiratoryOutcomes");
        var season = sweden["health"]!["seasonalMortality"]!;
        Assert.Equal(58.6, (double)season["covid"]!["value"]!);
        Assert.Equal(12.8, (double)season["influenza"]!["value"]!);
        var rows = sweden["compare"]!["rows"]!;
        Assert.Equal(18.9, (double)rows[0]!["readings"]![0]!["value"]!);
        Assert.Equal(10.4, (double)rows[1]!["readings"]![0]!["value"]!);
    }

    [Fact]
    public async Task PersistentHardshipSeparatesIncomeAndEssentialExpenseThresholds()
    {
        var sweden = await QueryWithDiscovery("PersistentHardship", "incomeAdequacy");
        var relative = sweden["householdEconomy"]!["hardshipTrends"]!;
        Assert.Equal(10.5, (double)relative["young"]!["value"]!);
        var adults = sweden["compare"]!["rows"]![1]!["readings"]!;
        Assert.Equal(7.1, (double)adults[0]!["value"]!);
        Assert.Equal(1.3, (double)adults[1]!["value"]!);
    }

    [Fact]
    public async Task JanuaryDemandKeepsDistrictHeatingSeparateFromElectricity()
    {
        var sweden = await QueryWithDiscovery("DistrictEnergy", "territorialEnergy");
        var demand = sweden["energy"]!["januaryDemand"]!;
        Assert.Equal("kWh", (string)demand["electricity"]!["unit"]!);
        Assert.Equal(17173564.399935, (double)demand["heat"]!["value"]!, 6);
        Assert.Equal(7974037.195579, (double)sweden["compare"]!["rows"]![1]!["readings"]![0]!["value"]!, 6);
    }

    [Fact]
    public async Task ServiceDirectoriesCountListingsIncludingUnspecifiedStatus()
    {
        var sweden = await QueryWithDiscovery("LocalRegisters", "parkingAccess");
        var listings = sweden["compare"]!["rows"]![0]!["readings"]!;
        Assert.Equal("listings", (string)listings[0]!["unit"]!);
        Assert.Equal(186, (int)listings[0]!["value"]!);
        Assert.Equal(120, (int)listings[1]!["value"]!);
        Assert.Equal(69, (int)listings[2]!["value"]!);

        var grants = sweden["educationFinance"]!["schoolFunding"]!;
        Assert.Equal("SEK per pupil", (string)grants["compulsory"]!["unit"]!);
        Assert.Equal("SEK per resident", (string)grants["upperSecondary"]!["unit"]!);
    }

    [Fact]
    public async Task MissingDecemberLedgersLeaveGapsBetweenVoucherCounts()
    {
        var sweden = await QueryWithDiscovery("SupplierActivity", "purchasing");
        var rows = sweden["compare"]!["rows"]!;
        Assert.Equal("NO_OBSERVATION", (string)rows[0]!["readings"]![0]!["status"]!);
        Assert.Equal(11403, (int)rows[1]!["readings"]![1]!["value"]!);
        Assert.Null(rows[2]!["readings"]![1]!["value"]);
        var december = rows[3]!["readings"]!;
        Assert.Equal(12068, (int)december[0]!["value"]!);
        Assert.Equal(10401, (int)december[1]!["value"]!);
        Assert.Equal(167, (int)december[2]!["value"]!);
    }

    [Fact]
    public async Task PackagingCollectionRetainsThePublishedTotal()
    {
        var sweden = await QueryWithDiscovery("PackagingRecovery", "circularEconomy");
        var rows = sweden["compare"]!["rows"]!;
        Assert.Equal(2245, (int)rows[3]!["readings"]![0]!["value"]!);
        Assert.Equal(686, (int)rows[3]!["readings"]![1]!["value"]!);
        Assert.Equal(1799, (int)rows[4]!["readings"]![0]!["value"]!);
    }
}
