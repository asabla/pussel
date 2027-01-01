using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task JanuaryPricesAndAdjustedExportsKeepTheirOwnUnits()
    {
        var sweden = await QueryWithDiscovery("PricesAndTrade", "commodityTrade");
        var coffee = sweden["economy"]!["foodBasket"]!["coffee"]!;
        var electricity = sweden["energy"]!["energyBasket"]!["electricity"]!;
        var exports = SelectedFact(sweden, "exports");

        Assert.Equal(22, (double)coffee["value"]!);
        Assert.Equal("%", (string)coffee["unit"]!);
        Assert.Equal(1076.01, (double)electricity["value"]!);
        Assert.Equal("index", (string)electricity["unit"]!);
        Assert.Equal(19_657_403, (double)exports["value"]!);
        Assert.Equal("thousand SEK", (string)exports["unit"]!);
    }

    [Fact]
    public async Task VehicleTradeSeparatesShipmentWeightFromValueInBothDirections()
    {
        var sweden = await QueryWithDiscovery("VehicleTrade", "commodityTrade");
        var trade = sweden["commerce"]!["goodsByChapter"]!;
        var weight = SelectedFact(sweden, "exportWeight");

        Assert.Equal(260_251_726, (double)trade["exports"]!["value"]!);
        Assert.Equal(218_574_876, (double)trade["imports"]!["value"]!);
        Assert.Equal("thousand SEK", (string)trade["exports"]!["unit"]!);
        Assert.Equal(1_771_007, (double)weight["value"]!);
        Assert.Equal("tonnes", (string)weight["unit"]!);
    }

    [Fact]
    public async Task ManualPayQuartilesAndTheFemaleMedianUseHourlyEarnings()
    {
        var sweden = await QueryWithDiscovery("HourlyPaySpread", "earnings");
        var pay = sweden["work"]!["privatePayQuartiles"]!;

        Assert.Equal(177.5, (double)pay["lower"]!["value"]!);
        Assert.Equal(202.3, (double)pay["median"]!["value"]!);
        Assert.Equal(233.1, (double)pay["upper"]!["value"]!);
        Assert.Equal(187.5, (double)SelectedFact(sweden, "women")["value"]!);
    }

    [Fact]
    public async Task ASeasonCanStartInThePreviousCalendarYear()
    {
        var sweden = await QueryWithDiscovery("ReportingCalendar", "respiratorySurveillance");

        Assert.Equal(12, (double)SelectedFact(sweden, "leapDay")["value"]!);
        Assert.Equal(198, (double)SelectedFact(sweden, "september")["value"]!);
        Assert.Equal(260, (double)SelectedFact(sweden, "openingWeek")["value"]!);
    }

    [Fact]
    public async Task SeasonalReportsSeparateIntensiveCareFromVoluntaryCaseReports()
    {
        var sweden = await QueryWithDiscovery("SeasonalIntensiveCare", "respiratorySeasons");
        var care = sweden["health"]!["seasonalCare"]!;

        Assert.Equal(13, (double)care["influenza"]!["value"]!);
        Assert.Equal(3, (double)care["covid"]!["value"]!);
        Assert.Equal(160, (double)SelectedFact(sweden, "rsv")["value"]!);
    }

    [Fact]
    public async Task SicknessBenefitsDistinguishSpellsPeopleAndNetDays()
    {
        var sweden = await QueryWithDiscovery("SicknessSpellsAndBenefits", "diagnosisBenefits");
        var support = sweden["incomeSupport"]!;
        var matches = support["paymentsByCondition"]!["classifications"]!["edges"]!.AsArray();
        var benefits = support["sicknessByCondition"]!;
        var stress = SelectedFact(sweden, "stress");

        Assert.Equal("F43 Reaction to severe stress and adjustment disorders",
            (string)Assert.Single(matches)!["node"]!["value"]!);
        Assert.Equal(502_064, (double)benefits["starts"]!["value"]!);
        Assert.Equal(619_311, (double)benefits["recipients"]!["value"]!);
        Assert.Equal(59_255_310, (double)benefits["netDays"]!["value"]!);
        Assert.Equal(58_117, (double)stress["value"]!);
        Assert.Equal("persons", (string)stress["unit"]!);
    }
}
