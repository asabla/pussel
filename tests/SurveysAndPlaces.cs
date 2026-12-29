using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task EnterpriseAdoptionSeparatesSharesFromMargins()
    {
        var sweden = await QueryWithDiscovery("EnterpriseAdoption", "enterpriseSystems");
        var adoption = sweden["digital"]!;
        Assert.Equal(40, (int)adoption["workplaceAi"]!["small"]!["value"]!);
        Assert.Equal(79, (int)adoption["workplaceAi"]!["large"]!["value"]!);
        Assert.Equal(96, (int)adoption["workplaceCloud"]!["large"]!["value"]!);

        var readings = sweden["compare"]!["rows"]![0]!["readings"]!;
        Assert.Equal(74, (int)readings[0]!["value"]!);
        Assert.Equal("%", (string)readings[0]!["unit"]!);
        Assert.Equal(2, (int)readings[1]!["value"]!);
        Assert.Equal("percentage points", (string)readings[1]!["unit"]!);
    }

    [Fact]
    public async Task ExerciseSurveyKeepsConfidenceLimitsCountsAndGaps()
    {
        var sweden = await QueryWithDiscovery("CountyExercise", "physicalActivity");
        var habits = sweden["livingHabits"]!;
        var counties = habits["countyActivity"]!["classifications"]!["edges"]!.AsArray();
        Assert.Equal(21, counties.Count);
        Assert.Equal(65.2, (double)habits["countyExercise"]!["skane"]!["value"]!);

        var rows = sweden["compare"]!["rows"]!;
        Assert.Equal(66.2, (double)rows[0]!["readings"]![0]!["value"]!);
        Assert.Null(rows[1]!["readings"]![0]!["value"]);
        var readings = rows[2]!["readings"]!;
        Assert.Equal(63.8, (double)readings[1]!["value"]!);
        Assert.Equal(66.7, (double)readings[2]!["value"]!);
        Assert.Equal(4314, (int)readings[3]!["value"]!);
        Assert.Equal("responses", (string)readings[3]!["unit"]!);
    }

    [Fact]
    public async Task FunctionalLimitationsUseTheSelectedAgeBase()
    {
        var sweden = await QueryWithDiscovery("EverydayLimitations", "functionalLimitations");
        var limitations = sweden["healthEquity"]!["dailyDifficulties"]!;
        Assert.Equal(1.9, (double)limitations["hearing"]!["value"]!);
        Assert.Equal(4.6, (double)limitations["walking"]!["value"]!);
        Assert.Equal(18145, (int)sweden["compare"]!["rows"]![0]!["readings"]![1]!["value"]!);
    }

    [Fact]
    public async Task LanguageChoiceKeepsTheCourseGradeAndSex()
    {
        var sweden = await QueryWithDiscovery("SchoolLanguageChoice", "schoolLanguages");
        var languages = sweden["education"]!["gradeNineLanguages"]!;
        Assert.Equal(11880, (int)languages["frenchGirls"]!["value"]!);
        var readings = sweden["compare"]!["rows"]![1]!["readings"]!;
        Assert.Equal(18901, (int)readings[0]!["value"]!);
        Assert.Equal(15576, (int)readings[1]!["value"]!);
    }

    [Fact]
    public async Task FourthQuarterPricesUseTheSameQuarterAsConstruction()
    {
        var sweden = await QueryWithDiscovery("PropertyAndConstruction", "residentialSales");
        var prices = sweden["propertyMarket"]!["yearEndHousePrices"]!;
        Assert.Equal(3814, (int)prices["permanent"]!["value"]!);
        Assert.Equal("thousand SEK", (string)prices["permanent"]!["unit"]!);
        Assert.Equal(2565, (int)sweden["compare"]!["rows"]![1]!["readings"]![1]!["value"]!);

        var housing = sweden["housing"]!;
        Assert.Equal(6383, (int)housing["yearEndConstruction"]!["starts"]!["value"]!);
        Assert.Equal(7376, (int)housing["yearEndConstruction"]!["completions"]!["value"]!);
        Assert.Equal(4.6, (double)housing["annualRentMovement"]!["change"]!["value"]!);
    }

    [Fact]
    public async Task SchoolAndParkingLocationsCountListings()
    {
        var sweden = await QueryWithDiscovery("SchoolAndParkingMaps", "roadInfrastructure");
        var education = sweden["education"]!;
        var schools = education["educationLocations"]!["series"]!["edges"]![0]!["node"]!["locations"]!;
        Assert.Equal(470, (int)schools["totalCount"]!);
        Assert.Equal(3, schools["edges"]!.AsArray().Count);
        Assert.Equal(52, (int)education["schoolMap"]!["skovde"]!["value"]!);

        var parking = sweden["transport"]!["parkingMap"]!;
        Assert.Equal(178, (int)parking["listed"]!["value"]!);
        Assert.Equal(36, (int)parking["accessible"]!["value"]!);
    }

    [Fact]
    public async Task AlcoholReadmissionsCompareTheSameDiagnosisAcrossCounties()
    {
        var sweden = await QueryWithDiscovery("RepeatAdmissions", "substanceTreatment");
        var rates = sweden["hospitalCare"]!["countyReadmissions"]!;
        Assert.Equal(39.7, (double)rates["stockholm"]!["value"]!);
        Assert.Equal(34.9, (double)rates["skane"]!["value"]!);
        Assert.Equal(34.4, (double)sweden["compare"]!["rows"]![0]!["readings"]![1]!["value"]!);
    }

    [Fact]
    public async Task HouseholdPressureComparesSeparateSurveyQuestions()
    {
        var sweden = await QueryWithDiscovery("HouseholdPressure", "materialSecurity");
        var readings = sweden["compare"]!["rows"]![0]!["readings"]!;
        Assert.Equal(18.7, (double)readings[0]!["value"]!);
        Assert.Equal(13.9, (double)readings[1]!["value"]!);
        Assert.Equal(16.3, (double)readings[2]!["value"]!);
    }

    [Fact]
    public async Task MunicipalCostsPreserveDifferentDenominators()
    {
        var sweden = await QueryWithDiscovery("MunicipalServiceCosts", "serviceAccounts");
        var costs = sweden["compare"]!["rows"]![1]!["readings"]!;
        Assert.Equal("per mille", (string)costs[0]!["unit"]!);
        Assert.Equal("SEK per resident", (string)costs[1]!["unit"]!);
        Assert.Equal(115.976676, (double)costs[1]!["value"]!, 6);
    }
}
