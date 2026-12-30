using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task ElectricityShortcutKeepsTheConsumptionBandAndCalendarHalf()
    {
        var sweden = await QueryWithDiscovery("HouseholdEnergy", "consumerEnergyPrices");
        var prices = sweden["energy"]!["householdPowerCosts"]!;
        Assert.Equal(294.45, (double)prices["firstHalf"]!["value"]!);
        Assert.Equal(299.2, (double)prices["secondHalf"]!["value"]!);

        var price = Assert.Single(sweden["price"]!["edges"]!.AsArray());
        var latest = price!["node"]!["latest"]!;
        Assert.Equal(2025, (int)latest["year"]!);
        Assert.Equal((double)prices["secondHalf"]!["value"]!, (double)latest["value"]!);
        Assert.Equal("öre per kWh", (string)latest["unit"]!);
    }

    [Fact]
    public async Task PovertyRiskAndItsMarginReferToTheSamePopulationAndYear()
    {
        var sweden = await QueryWithDiscovery("PovertyByBirthplace", "incomeAdequacy");
        var risk = sweden["householdEconomy"]!["povertyRiskByBirthplace"]!;
        Assert.Equal(11.4, (double)risk["bornInSweden"]!["value"]!);
        Assert.Equal(31.5, (double)risk["bornAbroad"]!["value"]!);
        Assert.Equal("%", (string)risk["bornAbroad"]!["unit"]!);

        var uncertainty = Assert.Single(sweden["uncertainty"]!["edges"]!.AsArray());
        var margin = uncertainty!["node"]!["fact"]!;
        Assert.Equal(2, (int)margin["value"]!);
        Assert.Equal("percentage points", (string)margin["unit"]!);
    }

    [Fact]
    public async Task WastewaterRemovalRatesAndDischargedLoadsKeepSeparateUnits()
    {
        var sweden = await QueryWithDiscovery("WaterTreatment", "waterQuality");
        var rates = sweden["water"]!["nutrientRemoval"]!;
        Assert.Equal(65, (int)rates["nitrogen"]!["value"]!);
        Assert.Equal(95, (int)rates["phosphorus"]!["value"]!);
        Assert.Equal("%", (string)rates["nitrogen"]!["unit"]!);

        var discharged = Assert.Single(sweden["discharged"]!["edges"]!.AsArray());
        var load = discharged!["node"]!["fact"]!;
        Assert.Equal(14844, (int)load["value"]!);
        Assert.Equal("tonnes", (string)load["unit"]!);
    }
}
