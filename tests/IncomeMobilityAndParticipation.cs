using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task StartingAndEndingInTheLowestDecileAllowsLeavingAndReturning()
    {
        var sweden = await QueryWithDiscovery("IncomeMobility", "incomeMobility");
        var group = sweden["householdEconomy"]!["decileMovement"]!;
        var movedUp = SelectedFact(sweden, "movedUpOne");

        Assert.Equal(356_629, (double)group["sameAtEnd"]!["value"]!);
        Assert.Equal(243_181, (double)group["continuous"]!["value"]!);
        Assert.Equal(99_928, (double)movedUp["value"]!);
        Assert.Equal("persons", (string)movedUp["unit"]!);
    }

    [Fact]
    public async Task SchoolLeaversKeepTheSameCohortAtBothFollowUps()
    {
        var sweden = await QueryWithDiscovery("SchoolLeaverDestinations", "graduateOutcomes");
        var firstYear = sweden["education"]!["schoolLeaverDestinations"]!;

        Assert.Equal(38_645, (double)firstYear["working"]!["value"]!);
        Assert.Equal(14_030, (double)firstYear["both"]!["value"]!);
        Assert.Equal(32_645, (double)SelectedFact(sweden, "threeYearsLater")["value"]!);
    }

    [Fact]
    public async Task RetailAreasKeepLandAndEmployeesInSeparateUnits()
    {
        var sweden = await QueryWithDiscovery("RetailFootprint", "commercialAreas");
        var inside = sweden["business"]!["retailFootprint"]!["inside"]!;
        var employees = SelectedFact(sweden, "employees");

        Assert.Equal(8_785, (double)inside["value"]!);
        Assert.Equal("hectares", (string)inside["unit"]!);
        Assert.Equal(165_400, (double)employees["value"]!);
    }

    [Fact]
    public async Task AutumnVaccinationSeparatesCoverageFromPeopleVaccinated()
    {
        var sweden = await QueryWithDiscovery("AutumnVaccination", "adultVaccination");
        var older = sweden["immunisation"]!["autumnVaccination"]!["age75Plus"]!;

        Assert.Equal(57.5, (double)older["value"]!);
        Assert.Equal("%", (string)older["unit"]!);
        Assert.Equal(705_582, (double)SelectedFact(sweden, "vaccinated")["value"]!);
    }

    [Fact]
    public async Task EarlyTestingAndLaterWeeklyRatesUseDifferentDenominators()
    {
        var sweden = await QueryWithDiscovery("WeeklyTesting", "respiratorySurveillance");
        var later = sweden["health"]!["weeklyTestActivity"]!;

        Assert.Equal(29, (double)SelectedFact(sweden, "weekEight")["value"]!);
        Assert.Equal(128_565, (double)later["tests"]!["value"]!);
        Assert.Equal(1_220, (double)later["testedPerHundredThousand"]!["value"]!);
        Assert.Equal("persons per 100,000 residents", (string)later["testedPerHundredThousand"]!["unit"]!);
    }

    [Fact]
    public async Task ChildMaintenanceSeparatesSupportTypeAndChildAge()
    {
        var sweden = await QueryWithDiscovery("DecemberMaintenance", "familyCare");
        var children = sweden["familySupport"]!["decemberMaintenance"]!;

        Assert.Equal(152_692, (double)children["regular"]!["value"]!);
        Assert.Equal(8_693, (double)children["extended"]!["value"]!);
        Assert.Equal(28_213, (double)SelectedFact(sweden, "youngChildren")["value"]!);
    }
}
