using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task HydrotreatedVegetableOilIsAComponentOfDecemberDiesel()
    {
        var sweden = await QueryWithDiscovery("DecemberFuels", "fuelBalance");
        var deliveries = sweden["energy"]!["decemberFuelDeliveries"]!;
        Assert.Equal(220098, (int)deliveries["petrol"]!["value"]!);
        Assert.Equal(416279, (int)deliveries["diesel"]!["value"]!);
        Assert.Equal("m³", (string)deliveries["diesel"]!["unit"]!);

        var component = Assert.Single(sweden["component"]!["edges"]!.AsArray());
        var fact = component!["node"]!["fact"]!;
        Assert.Equal(29900, (int)fact["value"]!);
        Assert.Equal("m³", (string)fact["unit"]!);
    }

    [Fact]
    public async Task HousingRepaymentSharesUseTheSelectedHouseholdPopulation()
    {
        var sweden = await QueryWithDiscovery("HousingReviews", "housingAllowance");
        var reviews = sweden["incomeSupport"]!["housingReviews"]!;
        Assert.Equal(152026, (double)reviews["households"]!["value"]!);
        Assert.Equal(34.8, (double)reviews["repaymentShare"]!["value"]!);
        Assert.Equal("CC BY 4.0", (string)reviews["repaymentShare"]!["source"]!["licence"]!);

        var families = Assert.Single(sweden["families"]!["edges"]!.AsArray());
        Assert.Equal(34.4, (double)families!["node"]!["fact"]!["value"]!);
    }

    [Fact]
    public async Task CommonAndScientificNamesSelectTheSameDistributionReport()
    {
        var sweden = await QueryWithDiscovery("SpeciesDistribution", "biologicalInvasions");
        var common = Assert.Single(sweden["common"]!["edges"]!.AsArray());
        var scientific = Assert.Single(sweden["scientific"]!["edges"]!.AsArray());
        var report = common!["node"]!["fact"]!;
        Assert.Equal("features", (string)report["unit"]!);
        Assert.Equal(325, (int)report["value"]!);
        Assert.Equal((int)report["value"]!, (int)scientific!["node"]!["fact"]!["value"]!);
    }

    [Fact]
    public async Task ProgrammeSpellingVariantsProduceOneModuleCount()
    {
        var sweden = await QueryWithDiscovery("TrainingModules", "employmentTraining");
        Assert.Equal(385, (int)sweden["adultEducation"]!["trainingModules"]!["seriesCount"]!);
        var programme = Assert.Single(sweden["programme"]!["edges"]!.AsArray());
        var fact = programme!["node"]!["fact"]!;
        Assert.Equal(18, (int)fact["value"]!);
        Assert.Equal("module titles", (string)fact["unit"]!);
    }

    [Fact]
    public async Task BusinessTechnologySurveyReportsItsMarginInPercentagePoints()
    {
        var sweden = await QueryWithDiscovery("BusinessAI", "enterpriseSystems");
        var estimate = Assert.Single(sweden["estimate"]!["edges"]!.AsArray());
        var margin = Assert.Single(sweden["uncertainty"]!["edges"]!.AsArray());
        Assert.Equal(49, (double)estimate!["node"]!["fact"]!["value"]!);
        Assert.Equal("%", (string)estimate["node"]!["fact"]!["unit"]!);
        Assert.Equal(2, (double)margin!["node"]!["fact"]!["value"]!);
        Assert.Equal("percentage points", (string)margin["node"]!["fact"]!["unit"]!);
    }
}
