using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task VehicleRegisterSeparatesScrappedVehiclesFromPlateRights()
    {
        var sweden = await QueryWithDiscovery("VehicleRegistration", "vehicleRegistration");
        var facts = sweden["transport"]!["registrationEvents"]!;
        Assert.Equal(120065, (int)facts["scrapped"]!["value"]!);
        Assert.Equal("vehicles", (string)facts["scrapped"]!["unit"]!);
        Assert.Equal(3407, (int)facts["plateRights"]!["value"]!);
        Assert.Equal("rights", (string)facts["plateRights"]!["unit"]!);
    }

    [Fact]
    public async Task VehicleTaxCasesAndAmountsExcludeUnknownMunicipalities()
    {
        var sweden = await QueryWithDiscovery("VehicleDebts", "vehicleDebt");
        var facts = sweden["debtEnforcement"]!["vehicleTaxDebt"]!;
        Assert.Equal(126741, (int)facts["cases"]!["value"]!);
        Assert.Equal(219336638, (int)facts["amount"]!["value"]!);
        Assert.Equal("SEK", (string)facts["amount"]!["unit"]!);
        Assert.Equal(141948, (int)SelectedFact(sweden, "congestion")["value"]!);
    }

    [Fact]
    public async Task YoungVotersStatingAPreferenceAreMeasuredWithinEachNetSample()
    {
        var sweden = await QueryWithDiscovery("PreferenceParticipation", "preferenceResponse");
        var facts = sweden["publicOpinion"]!["preferenceParticipation"]!;
        Assert.Equal(44.3, (double)facts["women"]!["value"]!);
        Assert.Equal(49.9, (double)facts["men"]!["value"]!);
    }

    [Fact]
    public async Task SeatsAfterTheElectionCoverTheWholeParliament()
    {
        var sweden = await QueryWithDiscovery("NewParliament", "representation");
        var facts = sweden["elections"]!["parliamentComposition"]!;
        Assert.Equal(46, (int)facts["women"]!["value"]!);
        Assert.Equal(54, (int)facts["men"]!["value"]!);
    }

    [Fact]
    public async Task MissingRegionalMachineryCountsStayMissing()
    {
        var sweden = await QueryWithDiscovery("FarmMachinery", "farmStructure");
        var facts = sweden["agriculture"]!["southernPlainsEquipment"]!;
        Assert.Equal(16559, (int)facts["tractors"]!["value"]!);
        Assert.Equal(4265, (int)facts["harvesters"]!["value"]!);
        Assert.Null(SelectedFact(sweden, "later")["value"]);
    }

    [Fact]
    public async Task FarmOutputsUseTheSamePriceBasis()
    {
        var sweden = await QueryWithDiscovery("HistoricalFarmOutput", "agriculturalEconomy");
        var facts = sweden["agriculture"]!["historicalFarmOutput"]!;
        Assert.Equal(20583, (int)facts["crops"]!["value"]!);
        Assert.Equal(20033, (int)facts["livestock"]!["value"]!);
        Assert.Equal("million SEK", (string)facts["crops"]!["unit"]!);
    }

    [Fact]
    public async Task TradingDataDistinguishesBuyingAndSelling()
    {
        var sweden = await QueryWithDiscovery("DataTransactions", "enterpriseSystems");
        var facts = sweden["digital"]!["dataTransactions"]!;
        Assert.Equal(3, (int)facts["buyers"]!["value"]!);
        Assert.Equal(1, (int)facts["sellers"]!["value"]!);
    }

    [Fact]
    public async Task HouseholdLoanRatesDistinguishOutstandingAndRenegotiatedLoans()
    {
        var sweden = await QueryWithDiscovery("LoanRates", "creditMarkets");
        var facts = sweden["finance"]!["decemberLoanRates"]!;
        Assert.Equal(3.1449, (double)facts["households"]!["value"]!);
        Assert.Equal(3.2839, (double)facts["companies"]!["value"]!);
        Assert.Equal(4.5441, (double)SelectedFact(sweden, "newHousehold")["value"]!);
    }

    [Fact]
    public async Task ServiceBalancePreservesThePublishedFigureAfterRounding()
    {
        var sweden = await QueryWithDiscovery("ServiceBalance", "serviceFlows");
        var facts = sweden["commerce"]!["firstQuarterServices"]!;
        Assert.Equal(313448, (int)facts["exports"]!["value"]!);
        Assert.Equal(329246, (int)facts["imports"]!["value"]!);
        Assert.Equal(-15798, (int)facts["balance"]!["value"]!);
        var rows = sweden["compare"]!["rows"]!;
        Assert.Equal(-7887, (int)rows[0]!["readings"]![2]!["value"]!);
        Assert.Equal(-15798, (int)rows[1]!["readings"]![2]!["value"]!);
    }

    [Fact]
    public async Task UnderemploymentKeepsTheScaleOfPeopleAndHours()
    {
        var sweden = await QueryWithDiscovery("UnusedCapacity", "labourUnderuse");
        var facts = sweden["work"]!["unusedCapacity"]!;
        Assert.Equal(376.3, (double)facts["people"]!["value"]!);
        Assert.Equal("thousand persons", (string)facts["people"]!["unit"]!);
        Assert.Equal(3.7, (double)facts["hours"]!["value"]!);
        Assert.Equal("million hours", (string)facts["hours"]!["unit"]!);
    }

    [Fact]
    public async Task OvertimeSeparatesCompensatedHours()
    {
        var sweden = await QueryWithDiscovery("OvertimeCompensation", "workingHours");
        var facts = sweden["work"]!["overtimeAtWork"]!;
        Assert.Equal(2276, (int)facts["compensated"]!["value"]!);
        Assert.Equal(1176, (int)facts["uncompensated"]!["value"]!);
    }

    [Fact]
    public async Task RecruitmentAndVacanciesUseTheSameQuarter()
    {
        var sweden = await QueryWithDiscovery("RecruitmentRates", "staffDemand");
        var facts = sweden["work"]!["firstQuarterHiring"]!;
        Assert.Equal(2.5, (double)facts["recruitment"]!["value"]!);
        Assert.Equal(0.9, (double)facts["vacancies"]!["value"]!);
    }

    [Fact]
    public async Task ProfessionalDegreesUseTheAcademicEndYear()
    {
        var sweden = await QueryWithDiscovery("ProfessionalDegrees", "degreeOutcomes");
        var facts = sweden["higherEducation"]!["professionalDegrees"]!;
        Assert.Equal(1561, (int)facts["medicine"]!["value"]!);
        Assert.Equal(4855, (int)facts["engineering"]!["value"]!);
    }

    [Fact]
    public async Task GraduateEmploymentHasAMarginAndAFollowUpPopulation()
    {
        var sweden = await QueryWithDiscovery("GraduateSurvey", "vocationalOutcomes");
        var facts = sweden["adultEducation"]!["graduateSurvey"]!;
        Assert.Equal(23362, (int)facts["graduates"]!["value"]!);
        Assert.Equal(81, (int)facts["employed"]!["value"]!);
        Assert.Equal(1, (int)facts["margin"]!["value"]!);
        Assert.Equal("percentage points", (string)facts["margin"]!["unit"]!);
    }

    [Fact]
    public async Task EmploymentConditionsRemainDistinctFromReportedThreats()
    {
        var sweden = await QueryWithDiscovery("EmploymentConditions", "workEnvironment");
        var facts = sweden["work"]!["employmentConditions"]!;
        Assert.Equal(81, (int)facts["permanent"]!["value"]!);
        Assert.Equal(5, (int)facts["temporary"]!["value"]!);
        Assert.Equal(2.6, (double)SelectedFact(sweden, "threats")["value"]!);
    }
}
