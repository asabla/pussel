using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task StudentCountsFollowTheSelectedHalfWithoutAddingRepeatRecipients()
    {
        var sweden = await QueryWithDiscovery("HalfYearStudentAid", "aidParticipation");
        var payments = sweden["studentFinance"]!["studentPayments"]!;
        Assert.Equal(398966, (int)payments["firstHalfRecipients"]!["value"]!);
        Assert.Equal(404375, (int)payments["secondHalfRecipients"]!["value"]!);
        Assert.Equal(22754.5, (double)payments["firstHalf"]!["value"]!);

        var rows = sweden["compare"]!["rows"]!;
        Assert.Equal(407612, (int)rows[0]!["readings"]![0]!["value"]!);
        Assert.Equal(404375, (int)rows[1]!["readings"]![0]!["value"]!);
        Assert.Equal(21809.8, (double)rows[1]!["readings"]![1]!["value"]!);
    }

    [Fact]
    public async Task ReportedInfectionsSeparateCasesFromPopulationRates()
    {
        var sweden = await QueryWithDiscovery("ReportedInfectionsBySex", "notifiedInfections");
        var rows = sweden["compare"]!["rows"]!;
        Assert.Equal(384, (int)rows[0]!["readings"]![0]!["value"]!);
        Assert.Equal(503, (int)rows[1]!["readings"]![0]!["value"]!);
        Assert.Equal("cases per 100,000 residents", (string)rows[1]!["readings"]![1]!["unit"]!);
        var breakdown = sweden["health"]!["tbeBySex"]!;
        Assert.Equal(183, (int)breakdown["women"]!["value"]!);
        Assert.Equal(320, (int)breakdown["men"]!["value"]!);
    }

    [Fact]
    public async Task HealthSurveyGapsAndConfidenceLimitsSurviveComparison()
    {
        var sweden = await QueryWithDiscovery("HealthWindows", "physicalActivity");
        var activity = sweden["livingHabits"]!["weeklyExercise"]!;
        Assert.Equal(65.6, (double)activity["lower"]!["value"]!);
        Assert.Equal(66.1, (double)activity["share"]!["value"]!);
        Assert.Equal(66.7, (double)activity["upper"]!["value"]!);

        var rows = sweden["compare"]!["rows"]!;
        Assert.Equal("NO_OBSERVATION", (string)rows[1]!["readings"]![0]!["status"]!);
        Assert.Equal(32534, (int)rows[2]!["readings"]![1]!["value"]!);
        Assert.Equal(7565, (int)sweden["health"]!["diabetesRegistration"]!["prevalence"]!["value"]!);
        Assert.Equal("deaths per 1,000 births", (string)sweden["health"]!["infantSurvival"]!["firstYear"]!["unit"]!);
    }

    [Fact]
    public async Task DecemberOwnershipKeepsPortfolioValueSeparateFromParticipation()
    {
        var sweden = await QueryWithDiscovery("DecemberOwnership", "equityOwnership");
        var ownership = sweden["finance"]!["decemberOwnership"]!;
        Assert.Equal(9.2, (double)ownership["populationShare"]!["value"]!);
        Assert.Equal(11.7, (double)ownership["householdShare"]!["value"]!);
        Assert.Equal(12835096, (int)sweden["compare"]!["rows"]![1]!["readings"]![1]!["value"]!);
    }

    [Fact]
    public async Task CourseParticipationAndTimeAtWorkHaveDifferentDenominators()
    {
        var sweden = await QueryWithDiscovery("StaffTraining", "employeeTraining");
        var training = sweden["work"]!["autumnTraining"]!;
        Assert.Equal(46, (double)training["participation"]!["value"]!);
        Assert.Equal(2.2, (double)training["timeShare"]!["value"]!);
    }

    [Fact]
    public async Task DataGovernanceRetainsThePublisherBenchmarkAndLicence()
    {
        var sweden = await QueryWithDiscovery("DataOpenness", "openData");
        var openness = sweden["publicAdministration"]!["dataOpenness"]!;
        Assert.Equal(43, (int)openness["sweden"]!["value"]!);
        Assert.Equal(34, (int)openness["average"]!["value"]!);
        Assert.Equal("CC BY 4.0", (string)openness["sweden"]!["source"]!["licence"]!);
    }

    [Fact]
    public async Task MappedPlaygroundsAreDiscoverableAlongsideLibraryActivity()
    {
        var sweden = await QueryWithDiscovery("LocalFacilities", "recreation");
        var culture = sweden["culture"]!;
        Assert.Equal(726009, (int)culture["centralLibrary"]!["visits"]!["value"]!);
        Assert.Equal(62, (int)culture["playgroundMaps"]!["sodertalje"]!["value"]!);
        var page = culture["playgroundMapsSkovde"]!["locations"]!;
        Assert.Equal(70, (int)page["totalCount"]!);
        Assert.Equal((int)culture["playgroundMaps"]!["skovde"]!["value"]!, (int)page["totalCount"]!);
        Assert.True((bool)page["pageInfo"]!["hasNextPage"]!);
        var first = page["edges"]![0]!["node"]!;
        Assert.InRange((double)first["latitude"]!, 58, 59);
        Assert.InRange((double)first["longitude"]!, 13, 15);
    }
}
