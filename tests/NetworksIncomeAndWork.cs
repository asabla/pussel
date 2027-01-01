using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task OutagesKeepCustomerAndConnectionCountsSeparate()
    {
        var sweden = await QueryWithDiscovery("LocalOutages", "networkConnections");
        var local = sweden["energy"]!["localSupply"]!;
        var households = SelectedFact(sweden, "households");
        var regional = SelectedFact(sweden, "regional");

        Assert.Equal(5_661_194, (int)local["customers"]!["value"]!);
        Assert.Equal(18_847, (int)local["longOutage"]!["value"]!);
        Assert.Equal("customers", (string)local["longOutage"]!["unit"]!);
        Assert.Equal(4_830_214, (int)households["value"]!);
        Assert.Equal(1_671, (int)regional["value"]!);
        Assert.Equal("points", (string)regional["unit"]!);
    }

    [Fact]
    public async Task DecemberClaimsDistinguishCasesFromPrincipalAndTotalAmount()
    {
        var sweden = await QueryWithDiscovery("PublicPaymentOrders", "paymentOrders");
        var filings = sweden["debtEnforcement"]!["publicFilings"]!;

        Assert.Equal(12_015, (int)filings["cases"]!["value"]!);
        Assert.Equal(32_934_222, (int)filings["principal"]!["value"]!);
        Assert.Equal(45_381_095, (int)filings["claimed"]!["value"]!);
        Assert.Equal("SEK", (string)filings["claimed"]!["unit"]!);
        Assert.Equal(735, (int)SelectedFact(sweden, "entities")["value"]!);
    }

    [Fact]
    public async Task AuctionsUseTheMonthWhenTheSaleClosed()
    {
        var sweden = await QueryWithDiscovery("JuneAuctionSales", "enforcementSales");
        var auctions = sweden["debtEnforcement"]!["auctionResults"]!;

        Assert.Equal(649, (int)auctions["sales"]!["value"]!);
        Assert.Equal(19_463_650, (int)auctions["paid"]!["value"]!);
        Assert.Equal(17_786_650, (int)SelectedFact(sweden, "priorJune")["value"]!);
    }

    [Fact]
    public async Task SeptemberIncomeSeparatesCurrentLevelsFromRealChange()
    {
        var sweden = await QueryWithDiscovery("SeptemberIncome", "householdIncome");
        var levels = sweden["householdEconomy"]!["disposableIncomeLevels"]!;
        var change = SelectedFact(sweden, "change");

        Assert.Equal(25.6, (double)levels["median"]!["value"]!);
        Assert.Equal("thousand SEK", (string)levels["median"]!["unit"]!);
        Assert.Equal(1.7, (double)change["value"]!);
        Assert.Equal("%", (string)change["unit"]!);
    }

    [Fact]
    public async Task IndustryQuartilesPreserveNegativeOperatingMargins()
    {
        var sweden = await QueryWithDiscovery("ManufacturingMargins", "enterprisePerformance");
        var margins = sweden["business"]!["industryBenchmarks"]!;

        Assert.Equal(-2.1, (double)margins["lower"]!["value"]!);
        Assert.Equal(5.2, (double)margins["median"]!["value"]!);
        Assert.Equal(14.6, (double)margins["upper"]!["value"]!);
        Assert.Equal(54, (double)SelectedFact(sweden, "equity")["value"]!);
    }

    [Fact]
    public async Task JobChangersAndEntrantsReconcileWithTotalInflow()
    {
        var sweden = await QueryWithDiscovery("IndustryEntrants", "jobMobility");
        var jobs = sweden["work"]!["newJobs"]!;
        var entrants = (int)jobs["entrants"]!["value"]!;
        var changers = (int)jobs["changers"]!["value"]!;

        Assert.Equal(904_452, entrants + changers);
        Assert.Equal(entrants + changers, (int)SelectedFact(sweden, "flow")["value"]!);
    }

    [Fact]
    public async Task EmploymentChangesUsePercentagePoints()
    {
        var sweden = await QueryWithDiscovery("EmploymentByBirth", "labourParticipation");
        var rate = sweden["work"]!["labourByBirth"]!["abroad"]!;
        var change = SelectedFact(sweden, "change");

        Assert.Equal(66.3, (double)rate["value"]!);
        Assert.Equal("%", (string)rate["unit"]!);
        Assert.Equal(0.5, (double)change["value"]!);
        Assert.Equal("percentage points", (string)change["unit"]!);
    }

    [Theory]
    [InlineData("ApartmentLayout", "apartmentDesign", "rooms", 3.8)]
    [InlineData("TwoRoomRent", "housingCosts", "margin", 30)]
    [InlineData("ResidentAgeBands", "ageStructure", "bornHere", 8_394_893)]
    [InlineData("StudyAcrossCounties", "studyGeography", "withinCounty", 54_961)]
    [InlineData("NovemberEmployment", "employmentTerms", "margin", 75.9)]
    [InlineData("IndustryWorkingHours", "workingHours", "health", 20.3)]
    public async Task DiscoverableExamplesSelectOnePublishedValue(
        string example, string concept, string selection, double expected)
    {
        var sweden = await QueryWithDiscovery(example, concept);

        Assert.Equal(expected, (double)SelectedFact(sweden, selection)["value"]!);
    }
}
