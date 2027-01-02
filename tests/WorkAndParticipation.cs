using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task FootballPitchCountsAndRatesShowTheirReportingPopulations()
    {
        var sweden = await QueryWithDiscovery("FootballPitchCoverage", "sportsFacilities");
        var pitches = sweden["sport"]!["footballPitches"]!;

        Assert.Equal(5_108, (double)pitches["reported"]!["value"]!);
        Assert.Equal(12, (double)pitches["median"]!["value"]!);
        Assert.Equal(265, (int)pitches["reporting"]!["value"]!);
        Assert.Equal(6.345395, (double)SelectedFact(sweden, "density")["value"]!);
        Assert.Equal(265, (int)SelectedFact(sweden, "densityReports")["value"]!);
    }

    [Fact]
    public async Task DanceProvisionIncludesTheDenominatorForEachYear()
    {
        var sweden = await QueryWithDiscovery("ArtsSchoolDance", "artsSchoolOffer");
        var dance = sweden["artsEducation"]!["danceClasses"]!;

        Assert.Equal("municipalities", (string)dance["offering"]!["unit"]!);
        Assert.Equal(182, (double)dance["offering"]!["value"]!);
        Assert.Equal(234, (int)dance["reporting"]!["value"]!);
        Assert.Equal(180, (double)SelectedFact(sweden, "previousOffering")["value"]!);
        Assert.Equal(234, (int)SelectedFact(sweden, "previousReporting")["value"]!);
    }

    [Fact]
    public async Task PreschoolEngagementSeparatesLeadershipFromTheOverallIndex()
    {
        var sweden = await QueryWithDiscovery("PreschoolStaffSurvey", "employeeEngagement");
        var staff = sweden["work"]!["preschoolEngagement"]!;

        Assert.Equal(87, (int)staff["reporting"]!["value"]!);
        Assert.Equal(81.83333333, (double)staff["median"]!["value"]!, 6);
        Assert.Equal(78.83333333, (double)SelectedFact(sweden, "leadership")["value"]!, 6);
    }

    [Fact]
    public async Task EmploymentRateGapUsesPercentagePoints()
    {
        var sweden = await QueryWithDiscovery("EducationAndJobMatch", "trainingMatch");
        var rates = sweden["work"]!["matchedEmployment"]!;

        Assert.Equal(75.7, (double)rates["employed"]!["value"]!);
        Assert.Equal(49.2, (double)rates["matched"]!["value"]!);
        Assert.Equal("percentage points", (string)rates["gap"]!["unit"]!);
        Assert.Equal(26.5, (double)rates["gap"]!["value"]!);
        Assert.Equal(52.1, (double)SelectedFact(sweden, "younger")["value"]!);
    }

    [Fact]
    public async Task PrivateSalariesAllowSelectingAnOccupation()
    {
        var sweden = await QueryWithDiscovery("PrivateSalaries", "earnings");
        var pay = sweden["work"]!["salariedPay"]!;

        Assert.Equal(53_600, (int)pay["all"]!["value"]!);
        Assert.Equal("SEK/month", (string)pay["all"]!["unit"]!);
        Assert.Equal(55_900, (int)SelectedFact(sweden, "developers")["value"]!);
    }

    [Fact]
    public async Task JobSearchDurationIncludesTheLatestReviewedMonth()
    {
        var sweden = await QueryWithDiscovery("WeeksWithoutWork", "labourUnderuse");
        var annual = sweden["work"]!["jobSearchByEducation"]!;

        Assert.Equal(24.2, (double)annual["basic"]!["value"]!);
        Assert.Equal(39.6, (double)annual["secondary"]!["value"]!);
        Assert.Equal(34.3, (double)annual["further"]!["value"]!);
        Assert.Equal(38.7, (double)SelectedFact(sweden, "november")["value"]!);
    }

    [Fact]
    public async Task IncomeMobilityUsesTheEndingYearOfEachFiveYearWindow()
    {
        var sweden = await QueryWithDiscovery("FiveYearIncomeMobility", "incomeMobility");
        var mobility = sweden["householdEconomy"]!["fiveYearMobility"]!;

        Assert.Equal(8.2, (double)mobility["includingGains"]!["value"]!);
        Assert.Equal(5.8, (double)mobility["excludingGains"]!["value"]!);
        Assert.Equal(8.5, (double)SelectedFact(sweden, "previous")["value"]!);
    }

    [Fact]
    public async Task ForeignCitizenshipCountsSpanTheChangeInAgeBands()
    {
        var sweden = await QueryWithDiscovery("CitizenshipAgeBands", "ageStructure");
        var people = sweden["demography"]!["foreignResidents"]!;

        Assert.Equal(388_942, (int)people["women"]!["value"]!);
        Assert.Equal(442_871, (int)people["men"]!["value"]!);
        Assert.Equal(828_544, (int)SelectedFact(sweden, "nextYear")["value"]!);
    }

    [Fact]
    public async Task NursingAwardsDistinguishAgeWithinTheSameProgramme()
    {
        var sweden = await QueryWithDiscovery("NursingQualifications", "degreeAwards");
        var awards = sweden["higherEducation"]!["karolinskaNursingAtTwentyThree"]!;

        Assert.Equal(26, (int)awards["women"]!["value"]!);
        Assert.Equal(4, (int)awards["men"]!["value"]!);
        Assert.Equal(26, (int)SelectedFact(sweden, "age24")["value"]!);
    }
}
