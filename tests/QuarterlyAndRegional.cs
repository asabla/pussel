using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task GrowthEstimatesKeepTheirQuarterAndComparisonBasis()
    {
        var sweden = await QueryWithDiscovery("QuarterlyOutput", "output");
        var growth = sweden["economy"]!["fourthQuarterGrowth"]!;
        Assert.Equal(1, (double)growth["quarterly"]!["value"]!);
        Assert.Equal(2.3, (double)growth["annual"]!["value"]!);
        Assert.Equal(1.8, (double)growth["firstEstimate"]!["value"]!);

        var rows = sweden["compare"]!["rows"]!;
        Assert.Equal(3.9, (double)rows[0]!["readings"]![1]!["value"]!);
        var latest = rows[1]!["readings"]!;
        Assert.Equal(0.2, (double)latest[0]!["value"]!);
        Assert.Equal(2.3, (double)latest[1]!["value"]!);
        Assert.Equal(1.8, (double)latest[2]!["value"]!);
    }

    [Fact]
    public async Task PublishedSharesRemainAvailableWithoutAMargin()
    {
        var sweden = await QueryWithDiscovery("SurveyPrecision", "trustInJustice");
        var rows = sweden["compare"]!["rows"]!;
        var earlier = rows[0]!["readings"]!;
        Assert.Equal(60.42900349, (double)earlier[0]!["value"]!);
        Assert.Null(earlier[1]!["value"]);
        Assert.Equal("NO_OBSERVATION", (string)earlier[1]!["status"]!);

        var latest = rows[1]!["readings"]!;
        Assert.Equal(62.0401887, (double)latest[0]!["value"]!);
        Assert.Equal("%", (string)latest[0]!["unit"]!);
        Assert.Equal(0.47, (double)latest[1]!["value"]!);
        Assert.Equal("percentage points", (string)latest[1]!["unit"]!);
        Assert.Equal(0.48, (double)latest[3]!["value"]!);
    }

    [Fact]
    public async Task OpeningsAndTheirMarginShareTheSameCountUnit()
    {
        var sweden = await QueryWithDiscovery("JobOpenings", "staffDemand");
        var jobs = sweden["work"]!["secondQuarterVacancies"]!;
        Assert.Equal(147500, (double)jobs["total"]!["value"]!);
        Assert.Equal(113800, (double)jobs["advertised"]!["value"]!);
        Assert.Equal(33700, (double)jobs["unadvertised"]!["value"]!);
        Assert.Equal(8900, (double)jobs["margin"]!["value"]!);
        Assert.Equal("jobs", (string)jobs["margin"]!["unit"]!);

        var readings = sweden["compare"]!["rows"]![1]!["readings"]!;
        Assert.Equal(2.7, (double)readings[1]!["value"]!);
        Assert.Equal("%", (string)readings[1]!["unit"]!);
    }

    [Fact]
    public async Task LocalMeasuresIdentifyThePublisherAndReportingArea()
    {
        var sweden = await QueryWithDiscovery("LocalServices", "circularEconomy");
        var waste = sweden["environment"]!["umeaCollection"]!;
        Assert.Equal("Vatten- och avfallskompetens i norr AB", (string)waste["bulky"]!["source"]!["publisher"]!);
        Assert.Equal(91, (double)waste["bulky"]!["value"]!);
        Assert.Equal("kg per person", (string)waste["bulky"]!["unit"]!);
        Assert.Equal(159, (double)waste["foodAndResidual"]!["value"]!);

        var buses = sweden["transport"]!["malmoNetwork"]!;
        Assert.Equal("Malmö stad", (string)buses["city"]!["source"]!["publisher"]!);
        Assert.Equal(46, (double)buses["city"]!["value"]!);
        Assert.Equal(36, (double)buses["regional"]!["value"]!);
        Assert.Equal("directional services", (string)buses["city"]!["unit"]!);
    }

    [Fact]
    public async Task ExternalFlowsAndGovernmentBalancesKeepTheirOwnScale()
    {
        var sweden = await QueryWithDiscovery("FourthQuarterFinance", "balanceOfPayments");
        var external = sweden["finance"]!["fourthQuarterExternalBalance"]!;
        Assert.Equal("Sveriges riksbank", (string)external["current"]!["source"]!["publisher"]!);
        Assert.Equal("billion SEK", (string)external["current"]!["unit"]!);
        Assert.Equal(72.7, (double)external["current"]!["value"]!);
        var accounts = sweden["governmentAccounts"]!;
        var budget = accounts["fourthQuarterBudget"]!;
        Assert.Equal(-88970, (double)budget["balance"]!["value"]!);
        Assert.Equal("million SEK", (string)budget["balance"]!["unit"]!);
        Assert.Equal(2330629, (double)accounts["fourthQuarterDebt"]!["total"]!["value"]!);
    }

    [Fact]
    public async Task IndustryCapacityKeepsTheSeasonalAdjustmentVisible()
    {
        var sweden = await QueryWithDiscovery("IndustryAndConstruction", "industrialCapacity");
        var capacity = sweden["business"]!["fourthQuarterCapacity"]!;
        Assert.Equal(87.7, (double)capacity["actual"]!["value"]!);
        Assert.Equal(88.2, (double)capacity["adjusted"]!["value"]!);
        var area = sweden["housing"]!["fourthQuarterPermits"]!["apartments"]!;
        Assert.Equal("m²", (string)area["unit"]!);
        Assert.Equal(557651, (double)area["value"]!);
        var gas = sweden["energy"]!["fourthQuarterGas"]!["imports"]!;
        Assert.Equal("million m³", (string)gas["unit"]!);
        Assert.Equal(199, (double)gas["value"]!);
    }
}
