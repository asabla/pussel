using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task SignificantHeightAndMaximumWaveUseDifferentMeasurements()
    {
        var sweden = await QueryWithDiscovery("SeaConditions", "seaState");
        var waves = sweden["water"]!["finngrundetWaves"]!;
        Assert.Equal(299, (double)waves["days"]!["value"]!);
        Assert.Equal("CC BY 4.0", (string)waves["mean"]!["source"]!["licence"]!);
        Assert.Equal(0.889152, (double)waves["mean"]!["value"]!, 6);

        var readings = sweden["compare"]!["rows"]![1]!["readings"]!;
        Assert.Equal(5.18, (double)readings[0]!["value"]!);
        Assert.True((double)readings[1]!["value"]! > (double)readings[0]!["value"]!);
    }

    [Fact]
    public async Task SalinityRetainsDepthAndSampledDays()
    {
        var sweden = await QueryWithDiscovery("SalinityProfile", "seaWater");
        var water = sweden["water"]!;
        var shallow = water["norrbynWater"]!;
        Assert.Equal(181, (double)shallow["salinityDays"]!["value"]!);
        Assert.Equal("PSU", (string)shallow["salinity"]!["unit"]!);
        Assert.Equal(3.884215, (double)shallow["salinity"]!["value"]!, 6);
        Assert.Equal(4, water["seawaterSalinity"]!["series"]!["edges"]!.AsArray().Count);
    }

    [Fact]
    public async Task JulyNotificationsKeepCountsRatesAndHistoricalMeansSeparate()
    {
        var sweden = await QueryWithDiscovery("InfectionSeason", "notifiedInfections");
        var july = sweden["health"]!["summerInfections"]!;
        Assert.Equal(99, (int)july["cases"]!["value"]!);
        Assert.Equal("cases per 100,000 residents", (string)july["rate"]!["unit"]!);
        Assert.Equal(74.4, (double)july["baseline"]!["value"]!);
        Assert.Equal(4, (int)sweden["health"]!["salmonellaOrigins"]!["unknown"]!["value"]!);
    }

    [Fact]
    public async Task WageMediansUseKronorAndShareMarginsUsePercentagePoints()
    {
        var sweden = await QueryWithDiscovery("IncomeAndHours", "householdIncome");
        var wages = sweden["compare"]!["rows"]![1]!["readings"]![0]!;
        Assert.Equal(374000, (int)wages["value"]!);
        Assert.Equal("SEK", (string)wages["unit"]!);
        var hours = sweden["work"]!["partTimeWork"]!;
        Assert.Equal(18.3, (double)hours["women"]!["value"]!);
        Assert.Equal("percentage points", (string)hours["womenMargin"]!["unit"]!);
    }

    [Fact]
    public async Task CareSettingsKeepPopulationDenominatorsVisible()
    {
        var sweden = await QueryWithDiscovery("CareSettings", "careAtHome");
        var care = sweden["elderCare"]!;
        Assert.Equal("%", (string)care["residentialCoverage"]!["older"]!["unit"]!);
        Assert.Equal("persons per 1,000 residents", (string)care["nursingAtHome"]!["older"]!["unit"]!);
        Assert.Equal(78, (double)sweden["disabilitySupport"]!["individualSupport"]!["housing"]!["value"]!);
    }

    [Fact]
    public async Task UniversityStudyUsesTheAcademicEndYearAndCountsDegreesSeparately()
    {
        var sweden = await QueryWithDiscovery("UniversityParticipation", "universityStudy");
        var totals = sweden["higherEducation"]!["universityTotals"]!;
        Assert.Equal(295955, (int)totals["women"]!["value"]!);
        Assert.Equal(56132, (int)totals["womenDegrees"]!["value"]!);
        Assert.Equal("degrees", (string)totals["womenDegrees"]!["unit"]!);
    }
}
