using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task EachReserveMarketReportsItsOwnDeliveryHours()
    {
        var sweden = await QueryWithDiscovery("ReserveCoverage", "reserveProcurement");
        var automatic = sweden["energy"]!["reserveCapacity"]!;
        Assert.Equal(8652, (double)automatic["hours"]!["value"]!);
        Assert.Equal(8760, (double)SelectedFact(sweden, "manualHours")["value"]!);
        Assert.Equal("EUR/MW", (string)automatic["price"]!["unit"]!);
        Assert.Equal(20.016564, (double)automatic["price"]!["value"]!, 6);
        Assert.Equal("MW", (string)automatic["capacity"]!["unit"]!);
        Assert.Equal(40.830444, (double)automatic["capacity"]!["value"]!, 6);
    }

    [Fact]
    public async Task HousingAllowanceTotalsAndHouseholdMeansKeepTheirPublishedScales()
    {
        var sweden = await QueryWithDiscovery("HousingAllowancePayments", "housingAllowance");
        var payments = sweden["incomeSupport"]!["housingPayments"]!;
        Assert.Equal(137227, (double)payments["households"]!["value"]!);
        Assert.Equal(113869, (double)SelectedFact(sweden, "families")["value"]!);
        Assert.Equal("SEK", (string)payments["mean"]!["unit"]!);
        Assert.Equal(24801, (double)payments["mean"]!["value"]!);
        Assert.Equal("thousand SEK", (string)payments["paid"]!["unit"]!);
        Assert.Equal(3403367, (double)payments["paid"]!["value"]!);
    }

    [Fact]
    public async Task NationalAccountsDistinguishSectorTotalsFromAmountsPerResident()
    {
        var sweden = await QueryWithDiscovery("HouseholdNetSaving", "institutionalTransactions");
        var saving = sweden["economy"]!["nationalSaving"]!;
        Assert.Equal("million SEK", (string)saving["total"]!["unit"]!);
        Assert.Equal(466357, (double)saving["total"]!["value"]!);
        Assert.Equal("thousand SEK", (string)saving["perPerson"]!["unit"]!);
        Assert.Equal(44, (double)saving["perPerson"]!["value"]!);
        Assert.Equal(3143421, (double)SelectedFact(sweden, "income")["value"]!);
    }

    [Fact]
    public async Task FoodInflationComparesTheSameMonthAndThePreviousMonthSeparately()
    {
        var sweden = await QueryWithDiscovery("FoodPriceChanges", "priceStructure");
        var food = sweden["economy"]!["foodPrices"]!;
        Assert.Equal(3.7, (double)food["annual"]!["value"]!);
        Assert.Equal(0.3, (double)food["monthly"]!["value"]!);
        Assert.Equal(0.3, (double)SelectedFact(sweden, "headline")["value"]!);
    }

    [Fact]
    public async Task TransportEmissionsRetainIndustryScopeAndPollutantUnits()
    {
        var sweden = await QueryWithDiscovery("TransportIndustry", "regionalAirEmissions");
        var industry = sweden["environmentalEconomy"]!["transportIndustryEmissions"]!;
        Assert.Equal("kilotonnes CO₂e", (string)industry["total"]!["unit"]!);
        Assert.Equal(2654, (double)industry["total"]!["value"]!);
        Assert.Equal(317, (double)industry["transport"]!["value"]!);
        var methane = SelectedFact(sweden, "methane");
        Assert.Equal("tonnes", (string)methane["unit"]!);
        Assert.Equal(21, (double)methane["value"]!);
    }

    [Fact]
    public async Task FirstImmigrationCountsKeepEducationLevelAndFieldSeparate()
    {
        var sweden = await QueryWithDiscovery("FirstImmigration", "migrationHistories");
        var arrivals = sweden["migration"]!["firstMoves"]!;
        Assert.Equal(903, (double)arrivals["science"]!["value"]!);
        Assert.Equal(334, (double)arrivals["health"]!["value"]!);
        Assert.Equal(729, (double)SelectedFact(sweden, "business")["value"]!);
    }

    [Fact]
    public async Task AnnualAllowanceComparisonPreservesPublishersAndColumnOrder()
    {
        var sweden = await QueryWithDiscovery("HousingAllowancePurchasingPower", "housingAllowance");
        var comparison = sweden["compare"]!;
        Assert.Equal(2025, (int)comparison["latestCommonYear"]!);
        var columns = comparison["columns"]!;
        Assert.Equal("Försäkringskassan", (string)columns[0]!["series"]!["source"]!["publisher"]!);
        Assert.Equal("Statistics Sweden", (string)columns[1]!["series"]!["source"]!["publisher"]!);
        var rows = comparison["rows"]!.AsArray();
        Assert.Equal(6, rows.Count);
        var readings = rows.Single(row => (int)row!["year"]! == 2025)!["readings"]!;
        Assert.Equal(24801, (double)readings[0]!["value"]!);
        Assert.Equal(124.43, (double)readings[1]!["value"]!);
        Assert.Equal(137227, (double)readings[2]!["value"]!);
    }

    [Theory]
    [InlineData("SicknessCases", "sicknessInsurance", "allCases", 35056, "cases")]
    [InlineData("DomesticAllowances", "taxableBenefits", "lunch", 90, "SEK")]
    [InlineData("DecemberPriceLevels", "priceStructure", "food", 132.85, "index (2020 = 100)")]
    [InlineData("CerealShipments", "merchandise", "exportValue", 414504, "thousand SEK")]
    [InlineData("DomesticSectorAccounts", "sectorAccounts", "assets", 43424488, "million SEK")]
    [InlineData("CountyOutputGrowth", "regionalProduction", "employment", 1424.8, "thousand persons")]
    [InlineData("CountyHouseholdIncome", "regionalIncomeAccounts", "countyTotal", 418541, "million SEK")]
    [InlineData("HouseholdSpending", "consumerSpending", "groceries", 22900, "SEK")]
    [InlineData("ApartmentRentUnits", "housingCosts", "margin", 352, "SEK/dwelling/year")]
    [InlineData("StudyDestinations", "graduateOutcomes", "arts", 0.3, "%")]
    [InlineData("VocationalCompetition", "vocationalTraining", "eligible", 2.3, "applicants per place")]
    [InlineData("RegionalHiringTime", "recruitmentOutcomes", "south", 1.1, "months")]
    [InlineData("WorkplaceTrainingTime", "employeeTraining", "timeShare", 2.4, "%")]
    public async Task SwedishSearchLeadsToAClassifiedReading(
        string example, string concept, string selection, double expected, string unit)
    {
        var sweden = await QueryWithDiscovery(example, concept);
        var reading = SelectedFact(sweden, selection);
        Assert.Equal(unit, (string)reading["unit"]!);
        Assert.Equal(expected, (double)reading["value"]!);
    }
}
