using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task OneNeighbourhoodLabelSelectsTheSameAreaAcrossFiveSubjects()
    {
        var sweden = await QueryWithDiscovery("NeighbourhoodProfile", "neighbourhoodResources");

        Assert.Equal(5920, (double)SelectedFact(sweden, "residents")["value"]!);
        Assert.Equal(427.3, (double)SelectedFact(sweden, "income")["value"]!);
        Assert.Equal("thousand SEK", (string)SelectedFact(sweden, "income")["unit"]!);
        Assert.Equal(1.5, (double)SelectedFact(sweden, "poverty")["value"]!);
        Assert.Equal(7.5, (double)SelectedFact(sweden, "crowding")["value"]!);
        Assert.Equal(100, (double)SelectedFact(sweden, "enrolment")["value"]!);
        Assert.Equal(93.9, (double)SelectedFact(sweden, "eligibility")["value"]!);
    }

    [Fact]
    public async Task PensionParticipationUsesAllIncomeEarnersAsItsDenominator()
    {
        var sweden = await QueryWithDiscovery("PensionSavingParticipation", "retirementRights");
        var saving = sweden["pensions"]!["privateSaving"]!;

        Assert.Equal(7_723_194, (double)saving["earners"]!["value"]!);
        Assert.Equal(17.3, (double)saving["share"]!["value"]!);
        Assert.Equal("%", (string)saving["share"]!["unit"]!);
    }

    [Fact]
    public async Task CountyAndNationalSicknessRatesUseTheSameMonthAndInsuredPopulation()
    {
        var sweden = await QueryWithDiscovery("SicknessFrequency", "sicknessInsurance");
        var national = sweden["incomeSupport"]!["sicknessFrequency"]!;
        var stockholm = SelectedFact(sweden, "stockholm");

        Assert.Equal("cases per 1,000 insured", (string)stockholm["unit"]!);
        Assert.Equal(30.7, (double)stockholm["value"]!);
        Assert.Equal(39.7, (double)national["women"]!["value"]!);
        Assert.Equal(20.3, (double)national["men"]!["value"]!);
    }

    [Fact]
    public async Task ReliefKeepsTheCorrectedNationalAmountSeparateFromRegionalSupport()
    {
        var sweden = await QueryWithDiscovery("ContributionSavings", "contributionReductions");
        var reductions = sweden["taxation"]!["contributionSavings"]!;

        var excluded = sweden["taxation"]!["earlier"]!["regional"]!;
        Assert.Equal("NO_OBSERVATION", (string)excluded["status"]!);
        Assert.Null(excluded["value"]);
        Assert.Equal(27_045_605, (double)SelectedFact(sweden, "corrected")["value"]!);
        Assert.Equal(26_575_453, (double)reductions["general"]!["value"]!);
        Assert.Equal(60_881_105, (double)reductions["regional"]!["value"]!);
    }

    [Fact]
    public async Task ManualPayCarriesItsPublishedConfidenceMarginInKronor()
    {
        var sweden = await QueryWithDiscovery("HourlyPayEstimate", "earnings");
        var pay = sweden["work"]!["manualHourlyEstimate"]!;

        Assert.Equal(211.6, (double)pay["hourly"]!["value"]!);
        Assert.Equal(1.1, (double)pay["margin"]!["value"]!);
        Assert.Equal("SEK", (string)pay["margin"]!["unit"]!);
    }
}
