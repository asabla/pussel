using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task SupplementaryDirectivesAreIncludedInThePublishedTotal()
    {
        var sweden = await QueryWithDiscovery("InquiryDocuments", "publicInquiries");
        var facts = sweden["publicAdministration"]!["inquiryDocuments"]!;
        Assert.Equal(118, (int)facts["published"]!["value"]!);
        Assert.Equal("documents", (string)facts["published"]!["unit"]!);
        Assert.Equal(48, (int)facts["supplementary"]!["value"]!);
        Assert.Equal("documents", (string)facts["supplementary"]!["unit"]!);
    }

    [Fact]
    public async Task MerchantCertificatesAndPersonalWatercraftPermitsHaveDifferentUnits()
    {
        var sweden = await QueryWithDiscovery("MaritimeCredentials", "maritimeQualifications");
        var facts = sweden["transport"]!["maritimeCredentials"]!;
        Assert.Equal(14112, (int)facts["seafarers"]!["value"]!);
        Assert.Equal("certificates", (string)facts["seafarers"]!["unit"]!);
        Assert.Equal(121579, (int)facts["watercraft"]!["value"]!);
        Assert.Equal("permits", (string)facts["watercraft"]!["unit"]!);
        Assert.Equal(5068, (int)SelectedFact(sweden, "deck")["value"]!);
        Assert.Equal(38678, (int)SelectedFact(sweden, "county")["value"]!);
    }

    [Fact]
    public async Task DebtRestructuringGrantsUseTheDecisionYear()
    {
        var sweden = await QueryWithDiscovery("RestructuringDecisions", "debtRestructuring");
        var facts = sweden["debtEnforcement"]!["restructuringDecisions"]!;
        Assert.Equal(5618, (int)facts["women"]!["value"]!);
        Assert.Equal("decisions", (string)facts["women"]!["unit"]!);
        Assert.Equal(5970, (int)facts["men"]!["value"]!);
        Assert.Equal("decisions", (string)facts["men"]!["unit"]!);
        Assert.Equal(33, (int)SelectedFact(sweden, "filed")["value"]!);
        Assert.Equal(31, (int)SelectedFact(sweden, "online")["value"]!);
    }

    [Fact]
    public async Task MonthlyAmountsKeepTheirPublishedHouseholdBasis()
    {
        var sweden = await QueryWithDiscovery("AttachmentAllowances", "personalLiabilities");
        var facts = sweden["debtEnforcement"]!["attachmentAllowances"]!;
        Assert.Equal(5157, (int)facts["single"]!["value"]!);
        Assert.Equal("SEK", (string)facts["single"]!["unit"]!);
        Assert.Equal(8520, (int)facts["couple"]!["value"]!);
        Assert.Equal("SEK", (string)facts["couple"]!["unit"]!);
    }

    [Fact]
    public async Task SpellsPerThousandRemainSeparateFromAverageDays()
    {
        var sweden = await QueryWithDiscovery("SicknessAtWork", "sicknessInsurance");
        var facts = sweden["incomeSupport"]!["sicknessAtWork"]!;
        Assert.Equal(5109541, (int)facts["population"]!["value"]!);
        Assert.Equal("persons", (string)facts["population"]!["unit"]!);
        Assert.Equal(86.2, (double)facts["rate"]!["value"]!);
        Assert.Equal("cases per 1,000 people", (string)facts["rate"]!["unit"]!);
        Assert.Equal(9.1, (double)facts["days"]!["value"]!);
        Assert.Equal("days", (string)facts["days"]!["unit"]!);
        Assert.Equal(4322, (int)SelectedFact(sweden, "stress")["value"]!);
    }

    [Fact]
    public async Task YouthTurnoutRetainsTheSurveyMarginAndSample()
    {
        var sweden = await QueryWithDiscovery("ParliamentarySurvey", "voting");
        var facts = sweden["elections"]!["parliamentarySurvey"]!;
        Assert.Equal(82.2, (double)facts["turnout"]!["value"]!);
        Assert.Equal("%", (string)facts["turnout"]!["unit"]!);
        Assert.Equal(0.9, (double)facts["margin"]!["value"]!);
        Assert.Equal("percentage points", (string)facts["margin"]!["unit"]!);
        Assert.Equal(7995, (int)facts["sample"]!["value"]!);
        Assert.Equal("observations", (string)facts["sample"]!["unit"]!);
    }

    [Fact]
    public async Task SickDaysAndCasesShareTheEmployeeDenominator()
    {
        var sweden = await QueryWithDiscovery("QuarterlySickness", "occupationalHealth");
        var facts = sweden["work"]!["quarterlySickness"]!;
        Assert.Equal(2.08, (double)facts["days"]!["value"]!);
        Assert.Equal("days per employee", (string)facts["days"]!["unit"]!);
        Assert.Equal(0.52, (double)facts["cases"]!["value"]!);
        Assert.Equal("cases per employee", (string)facts["cases"]!["unit"]!);
    }

    [Fact]
    public async Task OrdersAndTurnoverUseTheSamePriceBasis()
    {
        var sweden = await QueryWithDiscovery("IndustrialOrderBook", "industryActivity");
        var facts = sweden["business"]!["industrialOrderBook"]!;
        Assert.Equal(121.2, (double)facts["orders"]!["value"]!);
        Assert.Equal("index", (string)facts["orders"]!["unit"]!);
        Assert.Equal(108.1, (double)facts["turnover"]!["value"]!);
        Assert.Equal("index", (string)facts["turnover"]!["unit"]!);
    }

    [Fact]
    public async Task BedCapacityIsSeparateFromGuestNights()
    {
        var sweden = await QueryWithDiscovery("SummerLodging", "visitorEconomy");
        var facts = sweden["tourism"]!["summerLodging"]!;
        Assert.Equal(322794, (int)facts["beds"]!["value"]!);
        Assert.Equal("beds", (string)facts["beds"]!["unit"]!);
        Assert.Equal(5797712, (int)facts["nights"]!["value"]!);
        Assert.Equal("nights", (string)facts["nights"]!["unit"]!);
        Assert.Equal(57.9, (double)facts["occupancy"]!["value"]!);
        Assert.Equal("%", (string)facts["occupancy"]!["unit"]!);
    }

    [Fact]
    public async Task TheDecemberBalanceUsesTheSameMonthForBothFlows()
    {
        var sweden = await QueryWithDiscovery("SocialFundBudget", "governmentBalance");
        var facts = sweden["governmentAccounts"]!["socialFundBudget"]!;
        Assert.Equal(32608, (int)facts["inflows"]!["value"]!);
        Assert.Equal("million SEK", (string)facts["inflows"]!["unit"]!);
        Assert.Equal(32433, (int)facts["outflows"]!["value"]!);
        Assert.Equal("million SEK", (string)facts["outflows"]!["unit"]!);
        Assert.Equal(175, (int)facts["balance"]!["value"]!);
        Assert.Equal("million SEK", (string)facts["balance"]!["unit"]!);
    }

    [Fact]
    public async Task TaxableDaysAndChargingPointsMeasureDifferentThings()
    {
        var sweden = await QueryWithDiscovery("RoadPricing", "roadPricing");
        Assert.Equal(232, (int)SelectedFact(sweden, "days")["value"]!);
        Assert.Equal(161, (int)SelectedFact(sweden, "points")["value"]!);
    }

    [Fact]
    public async Task MonitoringSitesAreDistinctEvenWhereRouteCentresCoincide()
    {
        var sweden = await QueryWithDiscovery("SurveySites", "environmentalMonitoring");
        Assert.Equal(29932, (int)SelectedFact(sweden, "sites")["value"]!);
        Assert.Equal(42, (int)SelectedFact(sweden, "places")["value"]!);
    }
}
