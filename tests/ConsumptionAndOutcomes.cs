using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task FoodSpendingPreservesThePriceBasisAndOccasionalWeek53()
    {
        var sweden = await QueryWithDiscovery("WeeklyFoodSpending", "consumerSpending");
        var food = sweden["householdEconomy"]!["weeklyFoodSpending"]!;
        Assert.Equal(6342, (int)food["currentPrices"]!["value"]!);
        Assert.Equal(6511, (int)food["constantPrices"]!["value"]!);
        Assert.Equal(5247, (int)SelectedFact(sweden, "extraWeek")["value"]!);
        Assert.Equal("million SEK", (string)SelectedFact(sweden, "extraWeek")["unit"]!);
    }

    [Fact]
    public async Task NewCarEmissionsUseThePublishedMeanAndAllowFuelSelection()
    {
        var sweden = await QueryWithDiscovery("NewPassengerCars", "newCarEmissions");
        var cars = sweden["transport"]!["newPassengerCars"]!;
        Assert.Equal(257778, (int)cars["registrations"]!["value"]!);
        Assert.Equal(98315, (int)cars["electric"]!["value"]!);
        Assert.Equal(53.92, (double)cars["meanEmissions"]!["value"]!);
        Assert.Equal("g CO₂/km", (string)cars["meanEmissions"]!["unit"]!);
        Assert.Equal(129.56, (double)SelectedFact(sweden, "petrol")["value"]!);
    }

    [Fact]
    public async Task FolkSchoolFollowUpKeepsTheSameQualificationCohort()
    {
        var sweden = await QueryWithDiscovery("FolkSchoolTransitions", "folkSchoolOutcomes");
        var firstYear = sweden["adultEducation"]!["folkSchoolTransitions"]!;
        Assert.Equal(13.8, (double)firstYear["established"]!["value"]!);
        Assert.Equal(28.6, (double)SelectedFact(sweden, "thirdYear")["value"]!);
    }

    [Fact]
    public async Task DentalAntibioticsUseTheNovemberEndingYear()
    {
        var sweden = await QueryWithDiscovery("DentalAntibioticYear", "prescribing");
        var dental = sweden["medicineSupply"]!["dentalAntibioticYear"]!;
        Assert.Equal(17.42, (double)dental["total"]!["value"]!);
        Assert.Equal("prescriptions per 1,000 residents", (string)dental["total"]!["unit"]!);
        Assert.Equal(13.51, (double)dental["penicillin"]!["value"]!);
    }

    [Fact]
    public async Task DecemberCreditAndJobsCanBeReadTogether()
    {
        var sweden = await QueryWithDiscovery("DecemberLending", "creditMarkets");
        var credit = sweden["finance"]!["decemberCredit"]!;
        var jobs = sweden["work"]!["decemberJobs"]!;
        Assert.Equal(2.9, (double)credit["householdGrowth"]!["value"]!);
        Assert.Equal(2.69, (double)credit["mortgageRate"]!["value"]!);
        Assert.Equal(5545633, (int)jobs["jobs"]!["value"]!);
        Assert.Equal(0.6, (double)jobs["growth"]!["value"]!);
    }

    [Fact]
    public async Task EnterpriseTechnologySeparatesServiceAndEquipmentPurchases()
    {
        var sweden = await QueryWithDiscovery("FirmsAndTechnology", "technologySpending");
        var purchases = sweden["digital"]!["technologyPurchases"]!;
        Assert.Equal(76922, (int)purchases["services"]!["value"]!);
        Assert.Equal(131087, (int)purchases["equipmentAndSoftware"]!["value"]!);
    }

    [Fact]
    public async Task HousingCostShareHasAMarginInPercentagePoints()
    {
        var sweden = await QueryWithDiscovery("SurveyHousingPressure", "housingHardship");
        var costs = sweden["housing"]!["housingCostPressure"]!;
        Assert.Equal(8.3, (double)costs["share"]!["value"]!);
        Assert.Equal(0.7, (double)costs["margin"]!["value"]!);
        Assert.Equal("percentage points", (string)costs["margin"]!["unit"]!);
    }

    [Fact]
    public async Task HouseholdPortfoliosSeparateOwnersFromMeanHoldings()
    {
        var sweden = await QueryWithDiscovery("OwnershipByIncome", "equityOwnership");
        var portfolios = sweden["finance"]!["decemberPortfolios"]!;
        Assert.Equal(1004950, (int)portfolios["owners"]!["value"]!);
        Assert.Equal(1260515, (int)portfolios["meanValue"]!["value"]!);
        Assert.Equal("SEK", (string)portfolios["meanValue"]!["unit"]!);
    }
}
