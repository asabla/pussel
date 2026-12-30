using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task StationMeansKeepTheirReportingMonthAndQualityCode()
    {
        var sweden = await QueryWithDiscovery("StationTemperatures", "seasonalTemperatures");
        var july = sweden["weather"]!["julyTemperatures"]!;
        Assert.Equal(19.3, (double)july["lund"]!["value"]!);
        Assert.Equal(18.2, (double)july["gallivare"]!["value"]!);
        Assert.Equal("CC BY 4.0", (string)july["lund"]!["source"]!["licence"]!);

        var january = SelectedFact(sweden, "january");
        Assert.Equal(2.5, (double)january["value"]!);
        Assert.Equal("°C", (string)january["unit"]!);
        var evidence = Assert.Single(january["evidence"]!.AsArray());
        Assert.Equal("Y", (string)evidence!["observation"]!["flag"]!);
    }

    [Fact]
    public async Task FoodActivitiesAndServingAudiencesUseSeparateRegisters()
    {
        var sweden = await QueryWithDiscovery("FoodServiceRegisters", "foodServiceRegisters");
        var entries = sweden["business"]!["foodServiceEntries"]!;
        Assert.Equal(1588, (int)entries["restaurants"]!["value"]!);
        Assert.Equal(487, (int)entries["cafes"]!["value"]!);
        Assert.Equal("Göteborgs stad", (string)entries["restaurants"]!["source"]!["publisher"]!);
        Assert.Equal(942, (int)entries["publicOnly"]!["value"]!);
        Assert.Equal(40, (int)SelectedFact(sweden, "privateParties")["value"]!);
    }

    [Fact]
    public async Task EvictionApplicationsAndPeopleAtRiskHaveDifferentUnits()
    {
        var sweden = await QueryWithDiscovery("EvictionActivity", "evictionProceedings");
        var proceedings = sweden["housing"]!["evictionActivity"]!;
        Assert.Equal(503, (int)proceedings["applications"]!["value"]!);
        Assert.Equal("applications", (string)proceedings["applications"]!["unit"]!);
        Assert.Equal(254, (int)proceedings["completed"]!["value"]!);
        Assert.Equal(2779, (int)proceedings["atRisk"]!["value"]!);
        Assert.Equal("persons", (string)proceedings["atRisk"]!["unit"]!);
        Assert.Equal(241, (int)SelectedFact(sweden, "local")["value"]!);
    }

    [Fact]
    public async Task InjuryAnnuityRecipientsAreCountedInDecember()
    {
        var sweden = await QueryWithDiscovery("OccupationalAnnuities", "occupationalAnnuityCoverage");
        var recipients = sweden["incomeSupport"]!["decemberInjuryRecipients"]!;
        Assert.Equal(11644, (int)recipients["total"]!["value"]!);
        Assert.Equal(1845, (int)recipients["women"]!["value"]!);
        Assert.Equal(9799, (int)recipients["men"]!["value"]!);
    }

    [Fact]
    public async Task VocationalCourseStartsCanBeSelectedByField()
    {
        var sweden = await QueryWithDiscovery("VocationalCourses", "vocationalTraining");
        var courses = sweden["adultEducation"]!["courseEntrants"]!;
        Assert.Equal(1383, (int)courses["itSecurity"]!["value"]!);
        Assert.Equal(1040, (int)courses["marketing"]!["value"]!);
        Assert.Equal(575, (int)SelectedFact(sweden, "marketing")["value"]!);
    }

    [Fact]
    public async Task VocationalOutcomesUseTheGraduatingCohortYear()
    {
        var sweden = await QueryWithDiscovery("DrivingInstructorOutcomes", "vocationalOutcomes");
        var cohort = sweden["adultEducation"]!["drivingInstructorOutcomes"]!;
        Assert.Equal(175, (int)cohort["graduates"]!["value"]!);
        Assert.Equal(135, (int)cohort["working"]!["value"]!);
        Assert.Equal(308368, (int)cohort["income"]!["value"]!);
        Assert.Equal("SEK", (string)cohort["income"]!["unit"]!);
    }

    [Fact]
    public async Task GrossDomesticProductAndDeflatorKeepComponentUnits()
    {
        var sweden = await QueryWithDiscovery("HistoricExpenditure", "output");
        var gdp = sweden["economy"]!["historicExpenditure"]!;
        Assert.Equal(1517432, (int)gdp["total"]!["value"]!);
        Assert.Equal("million SEK", (string)gdp["total"]!["unit"]!);
        Assert.Equal(172, (int)gdp["perPerson"]!["value"]!);
        Assert.Equal("thousand SEK per person", (string)gdp["perPerson"]!["unit"]!);
        var deflator = SelectedFact(sweden, "deflator");
        Assert.Equal(111, (int)deflator["value"]!);
        Assert.Equal("index (1991 = 100)", (string)deflator["unit"]!);
    }

    [Fact]
    public async Task UnemployedStudentsArePartOfTheQuarterlyTotal()
    {
        var sweden = await QueryWithDiscovery("StudentUnemployment", "labourUnderuse");
        var quarter = sweden["work"]!["studentUnemployment"]!;
        Assert.Equal(484.8, (double)quarter["total"]!["value"]!);
        Assert.Equal(168.4, (double)quarter["students"]!["value"]!);
        Assert.Equal("thousand persons", (string)quarter["students"]!["unit"]!);
    }
}
