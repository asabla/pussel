using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task ACompleteMonthCanSurviveAGapElsewhereInTheStationYear()
    {
        var sweden = await QueryWithDiscovery("SunshineByStation", "sunshineDuration");
        var stockholm = sweden["weather"]!["annualSunshine"]!["stockholm"]!;
        Assert.Equal(1924.583333, (double)stockholm["value"]!, 6);
        Assert.Equal("hours", (string)stockholm["unit"]!);
        Assert.Equal("CC BY 4.0", (string)stockholm["source"]!["licence"]!);

        Assert.Equal(254.751111, (double)SelectedFact(sweden, "july")["value"]!, 6);
        var year = SelectedFact(sweden, "fullYear");
        Assert.Null(year["value"]);
        Assert.Equal("NO_OBSERVATION", (string)year["status"]!);
    }

    [Fact]
    public async Task PriceChangesKeepMortgageInterestTreatmentSeparateFromSpendingCategory()
    {
        var sweden = await QueryWithDiscovery("DecemberPriceChanges", "priceStructure");
        var choices = sweden["economy"]!["consumerInflationByPurpose"]!["classifications"]!;
        Assert.Contains(choices["edges"]!.AsArray(), edge =>
            (string)edge!["node"]!["value"]! == "Food and non-alcoholic drinks");

        var categories = sweden["economy"]!["decemberPriceChanges"]!;
        Assert.Equal(3.7, (double)categories["food"]!["value"]!);
        Assert.Equal(-2.1, (double)categories["transport"]!["value"]!);
        Assert.Equal(0.3, (double)SelectedFact(sweden, "cpi")["value"]!);
        Assert.Equal(2.1, (double)SelectedFact(sweden, "fixed")["value"]!);
    }

    [Fact]
    public async Task IncompleteFollowUpDoesNotImplyZeroEnrolment()
    {
        var sweden = await QueryWithDiscovery("GraduateTransitions", "graduateOutcomes");
        var earlier = sweden["education"]!["graduateTransitions"]!;
        Assert.Equal(22.7, (double)earlier["oneYear"]!["value"]!);
        Assert.Equal(48.6, (double)earlier["threeYears"]!["value"]!);

        var recent = sweden["recent"]!["graduateTransitions"]!;
        Assert.Equal(21.3, (double)recent["oneYear"]!["value"]!);
        Assert.Null(recent["threeYears"]!["value"]);
    }

    [Fact]
    public async Task DailyActivitiesDistinguishPlanningFromParticipantInvolvement()
    {
        var sweden = await QueryWithDiscovery("DailyActivityPlans", "dailyActivityQuality");
        var planning = sweden["disabilitySupport"]!["activityPlanning"]!;
        Assert.Equal(94, (int)planning["current"]!["value"]!);
        Assert.Equal(91, (int)planning["participation"]!["value"]!);
        Assert.Equal(92, (int)planning["goals"]!["value"]!);
    }

    [Fact]
    public async Task SelfSufficiencyOffersBothHeadcountAndShareAtTheSameAges()
    {
        var sweden = await QueryWithDiscovery("IncomeThreshold", "economicSelfSufficiency");
        var income = sweden["householdEconomy"]!["selfSufficiency"]!;
        Assert.Equal(4370692, (int)income["qualifying"]!["value"]!);
        Assert.Equal(74.4, (double)income["share"]!["value"]!);
        Assert.Equal("%", (string)income["share"]!["unit"]!);
    }

    [Fact]
    public async Task AsylumApplicationsRetainTheReportingHalfYear()
    {
        var sweden = await QueryWithDiscovery("HalfYearAsylum", "asylumApplications");
        var applications = sweden["migration"]!["asylumByHalf"]!;
        Assert.Equal(3799, (int)applications["firstHalf"]!["value"]!);
        Assert.Equal(2938, (int)applications["secondHalf"]!["value"]!);
    }
}
