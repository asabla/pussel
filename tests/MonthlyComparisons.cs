using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task ElectricityMonthsResolveIndependentlyWithinTheSameYear()
    {
        var sweden = await QueryWithDiscovery("JanuaryPower", "electricity");
        var match = sweden["findSeries"]!["edges"]![0]!["node"]!;
        Assert.Equal("{named: JANUARY_POWER_WIND}", (string)match["selector"]!);

        var january = sweden["energy"]!["januaryPower"]!;
        Assert.Equal(17049, (double)january["generation"]!["value"]!);
        Assert.Equal("GWh", (string)january["generation"]!["unit"]!);

        var readings = sweden["compare"]!["rows"]![1]!["readings"]!;
        Assert.Equal(4546, (double)readings[0]!["value"]!);
        Assert.Equal(3379, (double)readings[1]!["value"]!);
        Assert.Equal(14232, (double)readings[2]!["value"]!);
    }

    [Fact]
    public async Task NewMortgageRatesAndPriceChangesKeepTheirOwnDefinitions()
    {
        var sweden = await QueryWithDiscovery("JanuaryEconomy", "creditMarkets");
        var trade = sweden["commerce"]!["januaryTrade"]!;
        Assert.Equal(11000, (double)trade["balance"]!["value"]!);
        Assert.Equal("million SEK", (string)trade["balance"]!["unit"]!);

        var rates = sweden["finance"]!["januaryBorrowing"]!;
        Assert.Equal("Sveriges riksbank", (string)rates["newLoans"]!["source"]!["publisher"]!);
        Assert.Equal(3.2875, (double)rates["outstanding"]!["value"]!);
        var readings = sweden["compare"]!["rows"]![2]!["readings"]!;
        Assert.Equal(0.9, (double)readings[0]!["value"]!);
        Assert.Equal(3.3763, (double)readings[1]!["value"]!);
    }

    [Fact]
    public async Task BatteryCarsAndPlugInHybridsAreSeparateRegistrationFlows()
    {
        var sweden = await QueryWithDiscovery("VehicleRegistrations", "mobility");
        var cars = sweden["transport"]!["januaryVehicles"]!;
        Assert.Equal(4513, (double)cars["hybrid"]!["value"]!);
        Assert.Equal(5722, (double)cars["electric"]!["value"]!);

        var readings = sweden["compare"]!["rows"]![1]!["readings"]!;
        Assert.Equal(5722, (double)readings[0]!["value"]!);
        Assert.Equal(20308, (double)readings[1]!["value"]!);
    }

    [Fact]
    public async Task StationExtremesIncludeTheirObservedDays()
    {
        var sweden = await QueryWithDiscovery("SnowAndRain", "snowCover");
        var weather = sweden["weather"]!;
        var snow = weather["snowObservations"]!;
        Assert.Equal("m", (string)snow["maximum"]!["unit"]!);
        Assert.Equal(1.91, (double)snow["maximum"]!["value"]!);
        Assert.Equal(118, (double)snow["days"]!["value"]!);

        var rain = weather["heavyRain"]!;
        Assert.Equal("mm", (string)rain["maximum"]!["unit"]!);
        Assert.Equal(9, (double)rain["wetDays"]!["value"]!);
        Assert.Equal(365, (double)rain["days"]!["value"]!);
    }

    [Fact]
    public async Task FinalGradeDifferencesAndOverlappingStudyOutcomesUsePublishedShares()
    {
        var sweden = await QueryWithDiscovery("SchoolOutcomes", "gradeOutcomes");
        var grades = sweden["education"]!["testComparisons"]!;
        Assert.Equal(25.9, (double)grades["above"]!["value"]!);
        Assert.Equal(2.3, (double)grades["below"]!["value"]!);

        var exits = sweden["adultEducation"]!["languageCourseExits"]!;
        Assert.Equal(72.2, (double)exits["either"]!["value"]!);
        Assert.True((double)exits["working"]!["value"]! + (double)exits["studying"]!["value"]! > 72.2);
    }

    [Fact]
    public async Task SchoolSurveyCountsAndSharesRemainMissingBetweenRounds()
    {
        var sweden = await QueryWithDiscovery("ChildHealth", "pupilWellbeing");
        var vaccination = sweden["immunisation"]!["registerCoverage"]!;
        Assert.Equal(93.7, (double)vaccination["mmr"]!["value"]!);
        var rows = sweden["compare"]!["rows"]!;
        var survey = rows[0]!["readings"]!;
        Assert.Equal(46, (double)survey[0]!["value"]!);
        Assert.Equal(39046, (double)survey[1]!["value"]!);
        Assert.Equal("responses", (string)survey[1]!["unit"]!);
        Assert.All(rows[1]!["readings"]!.AsArray(), reading =>
            Assert.Equal("NO_OBSERVATION", (string)reading!["status"]!));
    }
}
