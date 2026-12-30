using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task PrivatePayKeepsSeparateTimeUnitsForTheTwoGroups()
    {
        var sweden = await QueryWithDiscovery("PrivatePay", "earnings");
        var facts = sweden["work"]!["privatePay"]!;
        Assert.Equal(48400, (int)facts["monthlySalary"]!["value"]!);
        Assert.Equal("SEK per month", (string)facts["monthlySalary"]!["unit"]!);
        Assert.Equal(202.3, (double)facts["hourlyPay"]!["value"]!);
        Assert.Equal("SEK per hour", (string)facts["hourlyPay"]!["unit"]!);
    }

    [Fact]
    public async Task CentralGovernmentBasePayAndMonthlySalaryRemainDistinct()
    {
        var sweden = await QueryWithDiscovery("PublicBasePay", "publicPay");
        var facts = sweden["work"]!["publicBasePay"]!;
        Assert.Equal(45300, (int)facts["basePay"]!["value"]!);
        Assert.Equal("SEK per month", (string)facts["basePay"]!["unit"]!);
        Assert.Equal(46300, (int)facts["salary"]!["value"]!);
    }

    [Fact]
    public async Task AnnualPayrollUsesBillionsForBothAmounts()
    {
        var sweden = await QueryWithDiscovery("NationalPayroll", "earnings");
        var facts = sweden["work"]!["nationalPayroll"]!;
        Assert.Equal(2396.2, (double)facts["payroll"]!["value"]!);
        Assert.Equal("billion SEK", (string)facts["payroll"]!["unit"]!);
        Assert.Equal(644, (int)facts["taxWithheld"]!["value"]!);
        Assert.Equal("billion SEK", (string)facts["taxWithheld"]!["unit"]!);
    }

    [Fact]
    public async Task SpendingAndItsSurveyMarginUseTheSameHouseholdPopulation()
    {
        var sweden = await QueryWithDiscovery("HouseholdBudget", "consumerSpending");
        var facts = sweden["householdEconomy"]!["householdBudget"]!;
        Assert.Equal(467110, (int)facts["spending"]!["value"]!);
        Assert.Equal("SEK per household", (string)facts["spending"]!["unit"]!);
        Assert.Equal(494800, (int)facts["income"]!["value"]!);
        Assert.Equal(10640, (int)SelectedFact(sweden, "margin")["value"]!);
    }

    [Fact]
    public async Task CombinedRegionalBalancesRetainTheSignOfTheDeficit()
    {
        var sweden = await QueryWithDiscovery("RegionalFinances", "subnationalAccounts");
        var facts = sweden["governmentAccounts"]!["regionalFinances"]!;
        Assert.Equal(335007, (int)facts["taxRevenue"]!["value"]!);
        Assert.Equal("million SEK", (string)facts["taxRevenue"]!["unit"]!);
        Assert.Equal(-9686, (int)facts["result"]!["value"]!);
    }

    [Fact]
    public async Task FinalTaxIncludesAllAgeGroupsOnce()
    {
        var sweden = await QueryWithDiscovery("PersonalTaxes", "incomeAssessment");
        var facts = sweden["taxation"]!["personalTaxes"]!;
        Assert.Equal(914148.6, (double)facts["finalTax"]!["value"]!);
        Assert.Equal("million SEK", (string)facts["finalTax"]!["unit"]!);
        Assert.Equal(125290.9, (double)facts["capitalIncomeTax"]!["value"]!);
    }

    [Fact]
    public async Task AProductCanAppearInSeveralSafetyLetters()
    {
        var sweden = await QueryWithDiscovery("SafetyLetters", "medicineSafety");
        var facts = sweden["medicineSupply"]!["safetyLetters"]!;
        Assert.Equal(21, (int)facts["letters"]!["value"]!);
        Assert.Equal("documents", (string)facts["letters"]!["unit"]!);
        Assert.Equal(135, (int)facts["products"]!["value"]!);
        Assert.Equal("products", (string)facts["products"]!["unit"]!);
        Assert.Equal(136, (int)facts["links"]!["value"]!);
        Assert.Equal("links", (string)facts["links"]!["unit"]!);
    }

    [Fact]
    public async Task DomesticAndImportedCasesReconcileWithThePublishedTotal()
    {
        var sweden = await QueryWithDiscovery("ReportedCases", "notifiedInfections");
        var facts = sweden["health"]!["campylobacterOrigins"]!;
        Assert.Equal(6693, (int)facts["total"]!["value"]!);
        Assert.Equal("cases", (string)facts["total"]!["unit"]!);
        Assert.Equal(2865, (int)facts["domestic"]!["value"]!);
        Assert.Equal(3828, (int)facts["imported"]!["value"]!);
    }

    [Fact]
    public async Task TheDeepestLevelCountsCategoriesWithinEachClassification()
    {
        var sweden = await QueryWithDiscovery("ClassificationDepth", "occupationProfiles");
        Assert.Equal(400, (int)SelectedFact(sweden, "occupations")["value"]!);
        Assert.Equal(821, (int)SelectedFact(sweden, "industries")["value"]!);
        Assert.Equal(377, (int)SelectedFact(sweden, "fields")["value"]!);
        Assert.Equal(50, (int)SelectedFact(sweden, "levels")["value"]!);
    }

    [Fact]
    public async Task MedianPayAndTheConfidenceMarginUseTheSameOccupationAndSex()
    {
        var sweden = await QueryWithDiscovery("SalaryDistribution", "earnings");
        Assert.Equal(38300, (int)SelectedFact(sweden, "median")["value"]!);
        Assert.Equal(130, (int)SelectedFact(sweden, "margin")["value"]!);
    }
}
