using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task ResidencePeriodsIdentifyDifferentPopulationsInTheSameYear()
    {
        var sweden = await QueryWithDiscovery("ResidentIncomes", "personalIncome");
        var income = sweden["householdEconomy"]!["residencePeriodIncome"]!;

        Assert.Equal("thousand SEK", (string)income["fullYear"]!["unit"]!);
        Assert.Equal(401.4, (double)income["fullYear"]!["value"]!);
        Assert.Equal(397.6, (double)income["yearEnd"]!["value"]!);
        Assert.Equal(386.4, (double)SelectedFact(sweden, "prior")["value"]!);
    }

    [Fact]
    public async Task AgeComparisonSeparatesMeanFromMedian()
    {
        var sweden = await QueryWithDiscovery("AgeAndIncome", "personalIncome");
        var income = sweden["householdEconomy"]!["incomeAtAge"]!;

        Assert.Equal(273.1, (double)income["age25"]!["value"]!);
        Assert.Equal(461.2, (double)income["age45"]!["value"]!);
        Assert.Equal(399.2, (double)income["age65"]!["value"]!);
        Assert.Equal(505.8, (double)SelectedFact(sweden, "mean")["value"]!);
    }

    [Fact]
    public async Task SectorPaySupportsAnOccupationWithinThePrivateSector()
    {
        var sweden = await QueryWithDiscovery("MonthlySectorPay", "earnings");
        var pay = sweden["work"]!["payBySector"]!;
        var developers = SelectedFact(sweden, "developers");

        Assert.Equal(41_000, (int)pay["publicSector"]!["value"]!);
        Assert.Equal(43_700, (int)pay["privateSector"]!["value"]!);
        Assert.Equal(42_900, (int)pay["allSectors"]!["value"]!);
        Assert.Equal("SEK/month", (string)developers["unit"]!);
        Assert.Equal(55_900, (int)developers["value"]!);
    }

    [Fact]
    public async Task PayPercentilesAndMeanUseTheSamePopulation()
    {
        var sweden = await QueryWithDiscovery("MonthlyPayDeciles", "earnings");
        var distribution = sweden["work"]!["monthlyPaySpread"]!;

        Assert.Equal(25_000, (int)distribution["lowerDecile"]!["value"]!);
        Assert.Equal(34_200, (int)distribution["median"]!["value"]!);
        Assert.Equal(55_000, (int)distribution["upperDecile"]!["value"]!);
        Assert.Equal(38_300, (int)SelectedFact(sweden, "mean")["value"]!);
    }

    [Fact]
    public async Task PostSecondaryPayDistinguishesDurationAndResearchTraining()
    {
        var sweden = await QueryWithDiscovery("PayAndEducation", "earnings");
        var pay = sweden["work"]!["payByEducation"]!;

        Assert.Equal(43_100, (int)SelectedFact(sweden, "shorter")["value"]!);
        Assert.Equal(51_000, (int)pay["tertiary"]!["value"]!);
        Assert.Equal(65_600, (int)pay["research"]!["value"]!);
    }

    [Fact]
    public async Task MedicalEmploymentUsesTheSelectedBirthRegion()
    {
        var sweden = await QueryWithDiscovery("DoctorsByBirthplace", "occupationalMix");
        var doctors = sweden["work"]!["employeesByBirth"]!;

        Assert.Equal(15_589, (int)doctors["women"]!["value"]!);
        Assert.Equal(12_906, (int)doctors["men"]!["value"]!);
        Assert.Equal(2066, (int)SelectedFact(sweden, "asia")["value"]!);
    }

    [Fact]
    public async Task TemporaryEmploymentHasItsOwnSurveyMargin()
    {
        var sweden = await QueryWithDiscovery("ActualHoursByContract", "workingHours");
        var weekly = sweden["work"]!["actualWeek"]!;

        Assert.Equal(29.4, (double)weekly["permanent"]!["value"]!);
        Assert.Equal(25.2, (double)weekly["temporary"]!["value"]!);
        Assert.Equal(0.5, (double)SelectedFact(sweden, "temporaryMargin")["value"]!);
    }

    [Fact]
    public async Task AgreedHoursIncludePublishedTotalsAndIndustryBreakdowns()
    {
        var sweden = await QueryWithDiscovery("AgreedWorkingTime", "workingHours");
        var agreed = sweden["work"]!["agreedWeek"]!;

        Assert.Equal("hours per week", (string)agreed["total"]!["unit"]!);
        Assert.Equal(37, (double)agreed["total"]!["value"]!);
        Assert.Equal(34.8, (double)SelectedFact(sweden, "health")["value"]!);
    }

    [Fact]
    public async Task ParentHoursCanBeSelectedByAgeOfYoungestChild()
    {
        var sweden = await QueryWithDiscovery("ParentsWorkingTime", "workingHours");
        var parents = sweden["work"]!["parentalHours"]!;

        Assert.Equal(26, (double)parents["women"]!["value"]!);
        Assert.Equal(34.5, (double)parents["men"]!["value"]!);
        Assert.Equal(23.3, (double)SelectedFact(sweden, "youngest")["value"]!);
    }

    [Fact]
    public async Task AbsenceHoursAndPeopleKeepDifferentUnits()
    {
        var sweden = await QueryWithDiscovery("HoursAbsent", "employeeAbsence");
        var illness = sweden["work"]!["absenceHours"]!["illness"]!;
        var people = SelectedFact(sweden, "people");

        Assert.Equal("thousand hours", (string)illness["unit"]!);
        Assert.Equal(7961, (double)illness["value"]!);
        Assert.Equal("thousand persons", (string)people["unit"]!);
        Assert.Equal(318.7, (double)people["value"]!);
    }

    [Fact]
    public async Task HousingDamageUsesPercentagePointsForItsMargin()
    {
        var sweden = await QueryWithDiscovery("HousingConditions", "housingHardship");
        var conditions = sweden["housing"]!["housingDefects"]!;
        var margin = SelectedFact(sweden, "damageMargin");

        Assert.Equal(7.1, (double)conditions["damage"]!["value"]!);
        Assert.Equal("%", (string)conditions["damage"]!["unit"]!);
        Assert.Equal(0.8, (double)margin["value"]!);
        Assert.Equal("percentage points", (string)margin["unit"]!);
    }

    [Fact]
    public async Task ReferenceRentUsesOneMedianPerPropertyUseAndValueYear()
    {
        var sweden = await QueryWithDiscovery("ReferenceRentBands", "valuationAreas");
        var rents = sweden["propertyMarket"]!["referenceRents"]!;

        Assert.Equal(1050, (double)rents["residential"]!["value"]!);
        Assert.Equal(1750, (double)rents["shop"]!["value"]!);
        Assert.Equal(900, (double)rents["premises"]!["value"]!);
        Assert.Equal(1979, (int)SelectedFact(sweden, "areas")["value"]!);
    }

    [Fact]
    public async Task PooledLaboratoryVolumesIncludeIndividualSites()
    {
        var sweden = await QueryWithDiscovery("LaboratoryVolumes", "diagnosticActivity");
        var pooled = sweden["health"]!["bloodCultureResults"]!;

        Assert.Equal("cultures", (string)pooled["total"]!["unit"]!);
        Assert.Equal(36_589, (int)pooled["positive"]!["value"]!);
        Assert.Equal(252_325, (int)pooled["negative"]!["value"]!);
        Assert.Equal(288_914, (int)pooled["total"]!["value"]!);
        Assert.Equal(69_329, (int)SelectedFact(sweden, "lund")["value"]!);
    }

    [Fact]
    public async Task ResidentTurnoutVariesByBallotAndAge()
    {
        var sweden = await QueryWithDiscovery("ResidentTurnout", "voting");
        var ballots = sweden["elections"]!["turnoutByBallot"]!;

        Assert.Equal(85.7, (double)ballots["parliament"]!["value"]!);
        Assert.Equal(80.4, (double)ballots["region"]!["value"]!);
        Assert.Equal(80.8, (double)ballots["municipality"]!["value"]!);
        Assert.Equal(82.4, (double)SelectedFact(sweden, "young")["value"]!);
    }

    [Fact]
    public async Task PaidOfficesFollowTheFinalYearOfEachTerm()
    {
        var sweden = await QueryWithDiscovery("PaidRepresentatives", "politicalOffice");
        var office = sweden["elections"]!["paidOffices"]!;

        Assert.Equal(533, (int)office["fullTime"]!["value"]!);
        Assert.Equal(887, (int)office["partTime"]!["value"]!);
        Assert.Equal(1420, (int)office["total"]!["value"]!);
        Assert.Equal(1365, (int)SelectedFact(sweden, "prior")["value"]!);
    }
}
