using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task FoodSelectionDistinguishesDryOatsFromPreparedPorridge()
    {
        var sweden = await QueryWithDiscovery("FoodComposition", "foodComposition");
        var oats = sweden["food"]!["oatComposition"]!;
        Assert.Equal(375, (int)oats["energy"]!["value"]!);
        Assert.Equal("kcal", (string)oats["energy"]!["unit"]!);
        var protein = oats["protein"]!;
        Assert.Equal(9.5, (double)protein["value"]!);
        Assert.Equal("Livsmedelsverket", (string)protein["source"]!["publisher"]!);
        Assert.Equal("CC BY 4.0", (string)protein["source"]!["licence"]!);

        var match = Assert.Single(sweden["findSeries"]!["edges"]!.AsArray());
        var porridge = match!["node"]!["latest"]!;
        Assert.Equal(1.7, (double)porridge["value"]!);
        Assert.Equal("g", (string)porridge["unit"]!);
    }

    [Fact]
    public async Task LakeFishCoverageKeepsTheAssessmentIndicesSeparate()
    {
        var sweden = await QueryWithDiscovery("LakeFish", "freshwaterEcosystems");
        var water = sweden["water"]!;
        var indices = water["lakeFishStatus"]!["classifications"]!["edges"]!.AsArray();
        Assert.Equal(3, indices.Count);
        Assert.Equal(15, (int)water["earlier"]!["assessed"]!["value"]!);
        Assert.Equal(15, (int)water["later"]!["assessed"]!["value"]!);
        Assert.Equal(2, (int)water["later"]!["high"]!["value"]!);
        Assert.Equal(8, (int)water["later"]!["good"]!["value"]!);
    }

    [Fact]
    public async Task FundBalanceReconcilesAndRegionalResultsRetainTheirOwnUnits()
    {
        var sweden = await QueryWithDiscovery("PublicAccounts", "governmentBalance");
        var funds = sweden["governmentAccounts"]!["securityFunds"]!;
        var revenue = (int)funds["inflows"]!["value"]!;
        var spending = (int)funds["outflows"]!["value"]!;
        Assert.Equal(26764, revenue - spending);
        Assert.Equal(revenue - spending, (int)funds["balance"]!["value"]!);
        Assert.Equal("million SEK", (string)funds["balance"]!["unit"]!);

        var margins = sweden["regionalFinance"]!["regionalMargins"]!;
        Assert.Equal("%", (string)margins["region"]!["unit"]!);
        Assert.Equal(-2.234315, (double)margins["region"]!["value"]!, 6);
        Assert.Equal(-2.173686, (double)margins["group"]!["value"]!, 6);
    }
}
