using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task JobSatisfactionKeepsTheConfidenceIntervalInPercentagePoints()
    {
        var sweden = await QueryWithDiscovery("JobQuality", "workEnvironment");
        var satisfied = sweden["work"]!["jobQuality"]!["satisfied"]!;
        Assert.Equal(86, (int)satisfied["value"]!);
        Assert.Equal("%", (string)satisfied["unit"]!);
        Assert.Equal("Arbetsmiljöverket (AV)", (string)satisfied["source"]!["publisher"]!);

        var match = Assert.Single(sweden["findSeries"]!["edges"]!.AsArray());
        var uncertainty = match!["node"]!["latest"]!;
        Assert.Equal(2024, (int)uncertainty["year"]!);
        Assert.Equal(1, (int)uncertainty["value"]!);
        Assert.Equal("percentage points", (string)uncertainty["unit"]!);
    }

    [Fact]
    public async Task StudyAidAndLibraryLoansKeepTheirReportingPeriodsAndSources()
    {
        var sweden = await QueryWithDiscovery("OverseasAid", "overseasStudyFunding");
        var students = sweden["studentFinance"]!["overseasAid"]!;
        Assert.Equal(16903, (int)students["firstHalf"]!["value"]!);
        Assert.Equal(18356, (int)students["secondHalf"]!["value"]!);
        Assert.Equal("persons", (string)students["firstHalf"]!["unit"]!);

        var loans = sweden["culture"]!["digitalBorrowing"]!;
        Assert.Equal(1510, (int)loans["ebooks"]!["value"]!);
        Assert.Equal(3182, (int)loans["audiobooks"]!["value"]!);
        var source = loans["ebooks"]!["source"]!;
        Assert.Equal("Heby kommun", (string)source["publisher"]!);
        Assert.Equal("CC0 1.0", (string)source["licence"]!);
        Assert.Equal("2026-12-30", (string)source["retrieved"]!);
    }

    [Fact]
    public async Task CareSurveyUsesCountySharesAndGuardianshipUsesResidentAndAssignmentRates()
    {
        var sweden = await QueryWithDiscovery("CareSurvey", "residentialPrescribing");
        var counties = sweden["elderCare"]!["countyAntibiotics"]!;
        Assert.Equal(4.4, (double)counties["stockholm"]!["value"]!);
        Assert.Equal(3, (int)counties["skane"]!["value"]!);
        Assert.Equal(2, (int)counties["vasterbotten"]!["value"]!);
        Assert.Equal("%", (string)counties["skane"]!["unit"]!);

        var guardianship = sweden["justice"]!["guardianship"]!;
        Assert.Equal(12.167, (double)guardianship["represented"]!["value"]!, 3);
        Assert.Equal(9640, (int)guardianship["cost"]!["value"]!);
        Assert.Equal("SEK per assignment", (string)guardianship["cost"]!["unit"]!);
        Assert.Equal("CC BY 4.0", (string)guardianship["cost"]!["source"]!["licence"]!);
    }

    [Fact]
    public async Task WheatYieldSelectsAnAgriculturalAreaIndependentlyOfCounties()
    {
        var sweden = await QueryWithDiscovery("ProductionAreas", "farming");
        var areas = sweden["agriculture"]!["cropYieldHistory"]!["classifications"]!["edges"]!.AsArray();
        Assert.Equal(8, areas.Count);
        var match = Assert.Single(sweden["findSeries"]!["edges"]!.AsArray());
        var harvest = match!["node"]!["latest"]!;
        Assert.Equal(2007, (int)harvest["year"]!);
        Assert.Equal(7580, (int)harvest["value"]!);
        Assert.Equal("kg per hectare", (string)harvest["unit"]!);
    }
}
