using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task ForeignPurchasesLessSalesMatchThePublishedNetFlow()
    {
        var sweden = await QueryWithDiscovery("ForeignShareTrading", "equityTrading");
        var january = sweden["finance"]!["shareFlows"]!;
        var purchases = (double)january["purchases"]!["value"]!;
        var sales = (double)january["sales"]!["value"]!;
        var net = january["net"]!;

        Assert.Equal(1_321, (double)net["value"]!);
        Assert.Equal(purchases - sales, (double)net["value"]!);
        Assert.Equal("million SEK", (string)net["unit"]!);
        Assert.Equal(574, (double)SelectedFact(sweden, "february")["value"]!);
    }

    [Fact]
    public async Task ApprovedReturnsKeepDeductionAmountsSeparateFromCounts()
    {
        var sweden = await QueryWithDiscovery("PayAfterDeductions", "incomeAssessment");
        var pay = sweden["taxation"]!["declaredPay"]!;
        var before = (double)pay["before"]!["value"]!;
        var deductions = pay["deductions"]!;
        var count = SelectedFact(sweden, "count");

        Assert.Equal(23_028_053_982d, (double)deductions["value"]!);
        Assert.Equal("SEK", (string)deductions["unit"]!);
        Assert.Equal(before - (double)deductions["value"]!, (double)pay["after"]!["value"]!);
        Assert.Equal(946_494, (double)count["value"]!);
    }

    [Fact]
    public async Task PersonalTaxLiabilityIncludesSeparateCreditItems()
    {
        var sweden = await QueryWithDiscovery("PersonalTaxCredits", "personalTaxLiability");
        var tax = sweden["taxation"]!["incomeTaxCharges"]!;

        Assert.Equal(912_860_371_450d, (double)tax["finalTax"]!["value"]!);
        Assert.Equal(20_155_083_708d, (double)tax["homeServicesCredit"]!["value"]!);
        Assert.Equal(927_006_872, (double)SelectedFact(sweden, "credit")["value"]!);
    }

    [Fact]
    public async Task DentalExaminationPricesReferToTheSameProcedureAcrossProviders()
    {
        var sweden = await QueryWithDiscovery("DentalExamPrices", "dentalServices");
        var prices = sweden["dentalCare"]!["dentalPrices"]!;
        var volume = SelectedFact(sweden, "volume");

        Assert.Equal(1_080, (double)prices["regional"]!["value"]!);
        Assert.Equal(1_190, (double)prices["privateProvider"]!["value"]!);
        Assert.Equal("SEK", (string)prices["regional"]!["unit"]!);
        Assert.Equal(2_141_819, (double)volume["value"]!);
        Assert.Equal("procedures", (string)volume["unit"]!);
    }

    [Fact]
    public async Task LifeExpectancyDistinguishesAnnualAndRollingMortalityRates()
    {
        var sweden = await QueryWithDiscovery("AnnualLifeExpectancy", "longevity");
        var annual = sweden["lifeExpectancy"]!["lifeAtBirth"]!["women"]!;

        Assert.Equal(85.55, (double)annual["value"]!);
        Assert.Equal(85.07, (double)SelectedFact(sweden, "fiveYears")["value"]!);
    }

    [Fact]
    public async Task EmployedStudentsReportTimeInBothActivities()
    {
        var sweden = await QueryWithDiscovery("CombiningWorkAndStudy", "combinedWorkAndStudy");
        var time = sweden["work"]!["workAndStudyTime"]!;

        Assert.Equal(20.6, (double)time["work"]!["value"]!);
        Assert.Equal(19, (double)time["study"]!["value"]!);
        Assert.Equal("hours", (string)time["study"]!["unit"]!);
    }

    [Fact]
    public async Task PayIndicatorsDistinguishHourlyPayFromMonthlySalary()
    {
        var sweden = await QueryWithDiscovery("OctoberPrivatePay", "earnings");
        var pay = sweden["work"]!["octoberPay"]!;

        Assert.Equal(53_580, (double)pay["monthly"]!["value"]!);
        Assert.Equal("SEK/month", (string)pay["monthly"]!["unit"]!);
        Assert.Equal(210.5, (double)pay["hourly"]!["value"]!);
        Assert.Equal("SEK/hour", (string)pay["hourly"]!["unit"]!);
        Assert.Equal(0.5, (double)SelectedFact(sweden, "monthlyChange")["value"]!);
    }
}
