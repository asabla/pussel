using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task MotalaExtremesUseTheSameGaugeAsTheAnnualMean()
    {
        var sweden = await QueryWithDiscovery("GaugeLevels", "inlandWaterLevels");
        var levels = sweden["water"]!["motalaLevels"]!;
        Assert.Equal(8832, (double)levels["low"]!["value"]!);
        Assert.Equal(8847.890411, (double)levels["mean"]!["value"]!, 6);
        Assert.Equal(8865, (double)levels["high"]!["value"]!);
        var reading = SelectedFact(sweden, "reading");
        Assert.Equal("cm", (string)reading["unit"]!);
        Assert.Equal(8865, (double)reading["value"]!);
    }

    [Fact]
    public async Task ContractPricesHoldTheBiddingZoneMonthAndUsageConstant()
    {
        var sweden = await QueryWithDiscovery("ElectricityTerms", "consumerEnergyPrices");
        var prices = sweden["energy"]!["winterContracts"]!;
        Assert.Equal(86.281865, (double)prices["variable"]!["value"]!, 6);
        Assert.Equal(85.428293, (double)prices["fixed"]!["value"]!, 6);
        var longerTerm = SelectedFact(sweden, "threeYears");
        Assert.Equal(83.228188, (double)longerTerm["value"]!, 6);
        Assert.Equal("öre/kWh", (string)longerTerm["unit"]!);
    }

    [Fact]
    public async Task BirthCohortKeepsCumulativeLeaveAtEachAge()
    {
        var sweden = await QueryWithDiscovery("LeaveByBirthday", "parenthood");
        var firstYear = sweden["familySupport"]!["firstYearLeave"]!;
        Assert.Equal(201.4, (double)firstYear["women"]!["value"]!);
        Assert.Equal(30.7, (double)firstYear["men"]!["value"]!);
        Assert.Equal(232.1, (double)firstYear["total"]!["value"]!);
        Assert.Equal(121.9, (double)SelectedFact(sweden, "sixMonths")["value"]!);
    }

    [Fact]
    public async Task ForeignAllowancesUseTheDestinationAndTravelYear()
    {
        var sweden = await QueryWithDiscovery("DailyAllowances", "travelExpenses");
        var rates = sweden["taxation"]!["nordicTravel"]!;
        Assert.Equal(1095, (int)rates["norway"]!["value"]!);
        Assert.Equal(1268, (int)rates["denmark"]!["value"]!);
        Assert.Equal(952, (int)SelectedFact(sweden, "finland")["value"]!);
    }

    [Fact]
    public async Task CountySelectionsKeepSicknessDaysSeparateFromPopulationShares()
    {
        var sweden = await QueryWithDiscovery("SicknessByCounty", "sicknessInsurance");
        var index = sweden["incomeSupport"]!["countySickness"]!;
        Assert.Equal(16.7, (double)index["days"]!["value"]!);
        Assert.Equal(11.4, (double)index["share"]!["value"]!);
        var skane = SelectedFact(sweden, "skane");
        Assert.Equal("days", (string)skane["unit"]!);
        Assert.Equal(21.6, (double)skane["value"]!);
    }

    [Fact]
    public async Task DomesticNetMigrationCanBeNegative()
    {
        var sweden = await QueryWithDiscovery("CountyMoveRates", "migration");
        var stockholm = sweden["demography"]!["countyMobility"]!;
        Assert.Equal(-0.12, (double)stockholm["domestic"]!["value"]!);
        Assert.Equal(0.57, (double)SelectedFact(sweden, "uppsala")["value"]!);
    }

    [Fact]
    public async Task CountyEligibilityDistinguishesTheTwoSchoolTransitions()
    {
        var sweden = await QueryWithDiscovery("SchoolTransitions", "schoolAccess");
        var eligibility = sweden["education"]!["countyEligibility"]!;
        Assert.Equal(89, (double)eligibility["secondary"]!["value"]!);
        Assert.Equal(80.6, (double)eligibility["higher"]!["value"]!);
        Assert.Equal(85.6, (double)SelectedFact(sweden, "skane")["value"]!);
    }

    [Fact]
    public async Task LifeExpectancyUsesTheEndOfTheFiveYearWindow()
    {
        var sweden = await QueryWithDiscovery("CountyLongevity", "longevity");
        var stockholm = sweden["lifeExpectancy"]!["countyLifeAtBirth"]!;
        Assert.Equal(86.01, (double)stockholm["women"]!["value"]!);
        Assert.Equal(82.71, (double)stockholm["men"]!["value"]!);
        Assert.Equal(85.64, (double)SelectedFact(sweden, "uppsala")["value"]!);
    }
}
