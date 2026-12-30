using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task PaidAndUnpaidHoursUseThePublishedTotal()
    {
        var sweden = await QueryWithDiscovery("ExtraWork", "workingHours");
        var hours = sweden["work"]!["extraWork"]!;
        Assert.Equal(2699, (int)hours["paid"]!["value"]!);
        Assert.Equal(1115, (int)hours["unpaid"]!["value"]!);

        // Independent rounding makes the published total differ from the sum.
        var total = SelectedFact(sweden, "total");
        Assert.Equal(3815, (int)total["value"]!);
        Assert.Equal("thousand hours", (string)total["unit"]!);
    }

    [Fact]
    public async Task CourseCompletionMarginsApplyToTheSelectedStudyMode()
    {
        var sweden = await QueryWithDiscovery("CourseCredits", "courseExperience");
        var credits = sweden["higherEducation"]!["courseCredits"]!;
        Assert.Equal(57, (int)credits["distance"]!["value"]!);
        Assert.Equal(82, (int)credits["campus"]!["value"]!);
        var margin = SelectedFact(sweden, "distanceMargin");
        Assert.Equal(2, (int)margin["value"]!);
        Assert.Equal("percentage points", (string)margin["unit"]!);
    }

    [Fact]
    public async Task GradeNineEstimatesAndMarginsUseTheCohortEndYear()
    {
        var sweden = await QueryWithDiscovery("GradeNineSupport", "instructionSupport");
        var pupils = sweden["education"]!["gradeNineSupport"]!;
        Assert.Equal(6826, (int)pupils["swedish"]!["value"]!);
        Assert.Equal(7852, (int)pupils["motherTongue"]!["value"]!);
        Assert.Equal(12763, (int)pupils["support"]!["value"]!);
        Assert.Equal(675, (int)SelectedFact(sweden, "margin")["value"]!);
    }

    [Fact]
    public async Task DairyAndEggProductionRetainTheirOwnScales()
    {
        var sweden = await QueryWithDiscovery("DairyAndEggs", "animalProduction");
        var output = sweden["agriculture"]!["dairyAndEggs"]!;
        Assert.Equal(2986, (int)output["milk"]!["value"]!);
        Assert.Equal("thousand tonnes", (string)output["milk"]!["unit"]!);
        Assert.Equal("Jordbruksverket", (string)output["milk"]!["source"]!["publisher"]!);
        Assert.Equal(95000, (int)output["eggs"]!["value"]!);
        Assert.Equal("tonnes", (string)output["eggs"]!["unit"]!);
        Assert.Equal(71000, (int)output["wholesale"]!["value"]!);
        Assert.Equal(264.9, (double)SelectedFact(sweden, "pigs")["value"]!);
    }

    [Fact]
    public async Task PermitTimesUseDatedDecisionsAsTheirSample()
    {
        var sweden = await QueryWithDiscovery("BuildingPermitTimes", "planningProcedures");
        var permits = sweden["housing"]!["buildingPermits"]!;
        Assert.Equal(664, (int)permits["registered"]!["value"]!);
        Assert.Equal(635, (int)permits["sample"]!["value"]!);
        Assert.Equal(27, (int)permits["medianDays"]!["value"]!);
        Assert.Equal(5, (int)SelectedFact(sweden, "notifications")["value"]!);
    }

    [Fact]
    public async Task RefundDecisionsAndAmountsUseTheSameCountyAndMonth()
    {
        var sweden = await QueryWithDiscovery("RefundSeizures", "countyCollections");
        var refunds = sweden["debtEnforcement"]!["refundSeizures"]!;
        Assert.Equal(24378, (int)refunds["decisions"]!["value"]!);
        Assert.Equal(220843998, (int)refunds["amount"]!["value"]!);
        Assert.Equal("SEK", (string)refunds["amount"]!["unit"]!);
        Assert.Equal(220843998, (int)SelectedFact(sweden, "april")["value"]!);
    }

    [Theory]
    [InlineData("LocalFleet", "vehicleFuels", "transport", "localFleet", "electric", 4038)]
    [InlineData("LocalDwellingStock", "homes", "housing", "localDwellingStock", "rental", 34549)]
    [InlineData("HistoricalOutput", "historicalAccounts", "economy", "historicalOutput", "growth", 1.6)]
    [InlineData("ResearchResources", "researchExpenditure", "researchAndDevelopment", "researchResources", "equivalents", 19096)]
    [InlineData("MaySurveyResponses", "preferenceResponse", "publicOpinion", "mayResponses", "unreachable", 18.5)]
    [InlineData("GovernmentJanuaryPay", "publicPay", "work", "statePay", "salary", 46079)]
    [InlineData("HistoricalPaySpread", "earnings", "work", "historicalPaySpread", "median", 28600)]
    [InlineData("ContractMembership", "unionParticipation", "work", "contractMembership", "temporary", 59.2)]
    [InlineData("MainJobAbsence", "employeeAbsence", "work", "absenceProfile", "absent", 1713.1)]
    [InlineData("YouthExperience", "youthParticipation", "work", "youthExperience", "previous", 34.3)]
    [InlineData("ReportedPayroll", "employerStatements", "taxation", "reportedPayroll", "withheld", 34.1)]
    [InlineData("StaffCourseTiming", "employeeTraining", "work", "staffCourseTiming", "atWork", 2633)]
    [InlineData("LongCourseFollowUp", "folkSchoolOutcomes", "adultEducation", "longCourseFollowUp", "match", 20)]
    [InlineData("AdultStudyMotives", "adultLearning", "adultEducation", "adultStudyMotives", "qualification", 22)]
    [InlineData("GraduateJobFit", "trainingMatch", "work", "graduateJobFit", "abroad", 68)]
    [InlineData("StudentPressures", "studentCircumstances", "higherEducation", "studentPressures", "financial", 15)]
    public async Task DiscoveryLeadsToPublishedReadings(
        string example, string concept, string subject, string view, string reading, double expected)
    {
        var sweden = await QueryWithDiscovery(example, concept);
        Assert.Equal(expected, (double)sweden[subject]![view]![reading]!["value"]!);
    }
}
