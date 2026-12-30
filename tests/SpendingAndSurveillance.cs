using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task DailySpendingKeepsLeapDaysSeparateFromMarch()
    {
        var sweden = await QueryWithDiscovery("DailyFood", "consumerSpending");
        var holiday = sweden["householdEconomy"]!["christmasFoodSpending"]!;
        Assert.Equal(601, (int)holiday["constantPrices"]!["value"]!);

        var day = Assert.Single(sweden["leapDay"]!["edges"]!.AsArray())!["node"]!;
        Assert.Equal(931, (int)day["fact"]!["value"]!);
        Assert.Equal("million SEK", (string)day["fact"]!["unit"]!);
        Assert.Equal("NO_OBSERVATION", (string)day["gap"]!["status"]!);
        Assert.Null(day["gap"]!["value"]);
    }

    [Fact]
    public async Task RespiratoryReportsKeepAgeGroupsAndIsoWeeksDistinct()
    {
        var sweden = await QueryWithDiscovery("RespiratoryWeeks", "respiratorySurveillance");
        var winter = sweden["health"]!["winterReports"]!;
        Assert.Equal(731, (int)winter["influenza"]!["value"]!);
        Assert.Equal(691, (int)winter["covid"]!["value"]!);
        Assert.Equal(160, (int)winter["rsv"]!["value"]!);

        Assert.Equal(39, (int)SelectedFact(sweden, "infants")["value"]!);
        Assert.Equal(1, (int)SelectedFact(sweden, "extraWeek")["value"]!);
    }

    [Fact]
    public async Task DisabilityBenefitsKeepSeparateRecipientCountsAndAttribution()
    {
        var sweden = await QueryWithDiscovery("BenefitLevels", "disabilitySupport");
        var december = sweden["incomeSupport"]!["decemberDisabilityPayments"]!;
        var allowance = december["allowance"]!;
        Assert.Equal(33037, (int)allowance["value"]!);
        Assert.Equal("CC BY 4.0", (string)allowance["source"]!["licence"]!);
        Assert.Equal(18541, (int)december["additionalCosts"]!["value"]!);
    }

    [Fact]
    public async Task IncomeWindowsCompareCapitalGainsOnTheSamePeriod()
    {
        var sweden = await QueryWithDiscovery("IncomeWindows", "incomeConcentration");
        var distribution = sweden["householdEconomy"]!["twoYearInequality"]!;
        Assert.Equal(0.301, (double)distribution["includingGains"]!["value"]!);
        Assert.Equal(0.280, (double)distribution["excludingGains"]!["value"]!);
    }

    [Fact]
    public async Task PayAndHoursPreserveTheirOwnPublishersAndUnits()
    {
        var sweden = await QueryWithDiscovery("PayAndHours", "earnings");
        var pay = sweden["work"]!["nationalPay"]!["women"]!;
        Assert.Equal("Medlingsinstitutet", (string)pay["source"]!["publisher"]!);
        Assert.Equal(40600, (int)pay["value"]!);
        Assert.Equal("SEK/month", (string)pay["unit"]!);

        var hours = sweden["hours"]!["contractedWeek"]!["women"]!;
        Assert.Equal("SCB", (string)hours["source"]!["publisher"]!);
        Assert.Equal(36.2, (double)hours["value"]!);
        Assert.Equal("hours/week", (string)hours["unit"]!);
    }

    [Fact]
    public async Task EnterpriseSelectionsDistinguishIndustryClassifications()
    {
        var sweden = await QueryWithDiscovery("BusinessWorkforce", "businessPopulation");
        Assert.Equal(1018821, (int)SelectedFact(sweden, "employerSize")["value"]!);
        Assert.Equal(224619, (int)SelectedFact(sweden, "primary")["value"]!);
    }

    [Fact]
    public async Task AnnualChangeInTheYouthShareUsesPercentagePoints()
    {
        var sweden = await QueryWithDiscovery("YouthWorkStudy", "youthParticipation");
        var change = SelectedFact(sweden, "change");
        Assert.Equal(-0.8, (double)change["value"]!);
        Assert.Equal("percentage points", (string)change["unit"]!);
    }

    [Fact]
    public async Task ParliamentaryTermsUseTheYearOfCompletion()
    {
        var sweden = await QueryWithDiscovery("ParliamentaryTerms", "representation");
        var members = sweden["elections"]!["parliamentaryTurnover"]!;
        Assert.Equal(39, (int)members["resigned"]!["value"]!);
        Assert.Equal(310, (int)members["completed"]!["value"]!);
    }
}
