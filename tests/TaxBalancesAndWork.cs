using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task TaxBalanceIncludesTheSignedDeficitInWholeKronor()
    {
        var sweden = await QueryWithDiscovery("DecemberTaxBalances", "taxAccounts");
        var balances = sweden["taxation"]!["yearEndBalances"]!;
        var earlier = sweden["taxation"]!["earlier"]!["net"]!;
        Assert.Equal(122_399_902_517d, (double)earlier["value"]!);
        Assert.Equal("https://skatteverket.entryscape.net/store/9/resource/1532", (string)earlier["source"]!["url"]!);
        Assert.Equal("https://skatteverket.entryscape.net/store/9/resource/2405", (string)balances["net"]!["source"]!["url"]!);
        var surplus = (double)balances["surplus"]!["value"]!;
        var deficit = (double)balances["deficit"]!["value"]!;
        Assert.Equal(-4_288_834_132d, deficit);
        Assert.Equal(105_537_440_583d, surplus + deficit);
        Assert.Equal(surplus + deficit, (double)balances["net"]!["value"]!);
        Assert.Equal("SEK", (string)balances["net"]!["unit"]!);
        Assert.Equal(22_994_598_603d, (double)SelectedFact(sweden, "individuals")["value"]!);
    }

    [Fact]
    public async Task SicknessStartsAndOngoingCasesUseDifferentClassifications()
    {
        var sweden = await QueryWithDiscovery("SicknessByDiagnosis", "sicknessInsurance");
        var cases = sweden["incomeSupport"]!["sicknessCaseload"]!;
        Assert.Equal(184675, (double)cases["ongoing"]!["value"]!);
        Assert.Equal(132150, (double)SelectedFact(sweden, "full")["value"]!);
        Assert.Equal(31892, (double)cases["starts"]!["value"]!);
        Assert.Equal(8007, (double)cases["mentalHealth"]!["value"]!);
    }

    [Fact]
    public async Task DirectFoodDeliveriesKeepProductUnitsAndSeparateRawCommodityUse()
    {
        var sweden = await QueryWithDiscovery("FoodDeliveryVolumes", "foodSupply");
        var deliveries = sweden["food"]!["foodDeliveries"]!;
        Assert.Equal("litres per person", (string)deliveries["milk"]!["unit"]!);
        Assert.Equal(129.9, (double)deliveries["milk"]!["value"]!);
        Assert.Equal("kg per person", (string)deliveries["flour"]!["unit"]!);
        Assert.Equal(6.9, (double)deliveries["flour"]!["value"]!);
        Assert.Equal(99.5, (double)SelectedFact(sweden, "rawMilk")["value"]!);
    }

    [Fact]
    public async Task TradeWeightAndValueUseTheSameCommodity()
    {
        var sweden = await QueryWithDiscovery("MeatTradeVolumes", "trade");
        var trade = sweden["economy"]!["meatTrade"]!;
        Assert.Equal("tonnes", (string)trade["imports"]!["unit"]!);
        Assert.Equal(314265, (double)trade["imports"]!["value"]!);
        Assert.Equal(104569, (double)trade["exports"]!["value"]!);
        var value = SelectedFact(sweden, "importValue");
        Assert.Equal("thousand SEK", (string)value["unit"]!);
        Assert.Equal(16727055, (double)value["value"]!);
    }

    [Fact]
    public async Task WeeklyHouseworkUsesDecimalHours()
    {
        var sweden = await QueryWithDiscovery("UnpaidHousework", "timeUse");
        var weekly = sweden["socialConditions"]!["weeklyHousework"]!;
        Assert.Equal("hours per week", (string)weekly["women"]!["unit"]!);
        Assert.Equal(12.37, (double)weekly["women"]!["value"]!);
        Assert.Equal(7.23, (double)weekly["men"]!["value"]!);
        Assert.Equal(4.43, (double)SelectedFact(sweden, "cooking")["value"]!);
    }
}
