using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task PopulationEditionsShareATargetYearWithTheRecordedCount()
    {
        var sweden = await QueryWithDiscovery("PopulationBacktest", "populationProjections");
        var population = sweden["demography"]!;
        var outlook = population["archivedOutlook"]!;

        Assert.Equal(10_605_529, (int)population["population"]!["residents"]!["value"]!);
        Assert.Equal(10_073_351, (int)SelectedFact(sweden, "earlier")["value"]!);
        Assert.Equal(11_001_255, (int)outlook["edition2015"]!["value"]!);
        Assert.Equal(10_785_917, (int)outlook["edition2020"]!["value"]!);
        Assert.Equal(10_602_310, (int)outlook["edition2024"]!["value"]!);
    }

    [Fact]
    public async Task RevisionsKeepTheQuarterAndPriceBasisFixed()
    {
        var sweden = await QueryWithDiscovery("OutputRevisions", "accountsRevisions");
        var releases = sweden["economy"]!["gdpReleases"]!;

        Assert.Equal("million SEK", (string)releases["may2025"]!["unit"]!);
        Assert.Equal(1_552_810, (int)releases["may2025"]!["value"]!);
        Assert.Equal(1_557_625, (int)SelectedFact(sweden, "august")["value"]!);
        Assert.Equal(1_558_474, (int)releases["november2025"]!["value"]!);
        Assert.Equal(1_563_360, (int)releases["november2026"]!["value"]!);
    }

    [Fact]
    public async Task FarmReferenceLevelsCarryTheNumberOfAreasInTheRound()
    {
        var sweden = await QueryWithDiscovery("FarmLandLevels", "farmAssessments");
        var round = sweden["propertyMarket"]!["farmLandBenchmarks"]!;

        Assert.Equal(485, (int)round["areas"]!["value"]!);
        Assert.Equal(65, (double)round["median"]!["value"]!);
        Assert.Equal(44, (double)SelectedFact(sweden, "prior")["value"]!);
    }

    [Fact]
    public async Task StandardPlotSizesDependOnHouseType()
    {
        var sweden = await QueryWithDiscovery("ResidentialPlotSizes", "valuationAreas");
        var plots = sweden["propertyMarket"]!["standardPlots"]!;

        Assert.Equal("square metres", (string)plots["detached"]!["unit"]!);
        Assert.Equal(1200, (double)plots["detached"]!["value"]!);
        Assert.Equal(500, (double)plots["linked"]!["value"]!);
        Assert.Equal(300, (double)plots["terraced"]!["value"]!);
        Assert.Equal(1200, (double)SelectedFact(sweden, "farm")["value"]!);
    }

    [Fact]
    public async Task VacancyAndIndustrialLandValuesUseDifferentUnits()
    {
        var sweden = await QueryWithDiscovery("IndustrialLandLevels", "valuationAreas");
        var level = sweden["propertyMarket"]!["industrialLand"]!["median"]!;
        var vacancy = SelectedFact(sweden, "vacancy");

        Assert.Equal("SEK per square metre", (string)level["unit"]!);
        Assert.Equal(120, (double)level["value"]!);
        Assert.Equal("%", (string)vacancy["unit"]!);
        Assert.Equal(7, (double)vacancy["value"]!);
    }

    [Fact]
    public async Task TimberStockSummarisesPerHectareVolumesAcrossAreas()
    {
        var sweden = await QueryWithDiscovery("StandingVolume", "forestResources");
        var stock = sweden["forestry"]!["forestValuationStock"]!;

        Assert.Equal(315, (int)SelectedFact(sweden, "areas")["value"]!);
        Assert.Equal("forest cubic metres per hectare", (string)stock["conifers"]!["unit"]!);
        Assert.Equal(152, (double)stock["conifers"]!["value"]!);
        Assert.Equal(36, (double)stock["broadleaves"]!["value"]!);
    }

    [Fact]
    public async Task EachGridIndicatorHasItsOwnReportingDenominator()
    {
        var sweden = await QueryWithDiscovery("GridResponses", "powerGrid");
        var network = sweden["energy"]!["smartNetworks"]!;

        Assert.Equal(16, (int)network["reporting"]!["value"]!);
        Assert.Equal(2, (int)network["positive"]!["value"]!);
        Assert.Equal(16, (int)SelectedFact(sweden, "tariffResponses")["value"]!);
        Assert.Equal(3, (int)SelectedFact(sweden, "positiveTariffs")["value"]!);
    }

    [Fact]
    public async Task SchoolAidIncludesAPublishedTotalAcrossDestinations()
    {
        var sweden = await QueryWithDiscovery("SchoolAidDestinations", "overseasStudyFunding");
        var aid = sweden["studentFinance"]!["schoolAidAbroadBySex"]!;

        Assert.Equal(1008, (int)aid["total"]!["value"]!);
        Assert.Equal(32, (int)SelectedFact(sweden, "denmark")["value"]!);
    }

    [Fact]
    public async Task OpeningDebtFollowsBorrowerResidence()
    {
        var sweden = await QueryWithDiscovery("DebtByResidence", "loanBalances");
        var total = sweden["studentDebt"]!["overseasDebt"]!["total"]!;

        Assert.Equal("SEK million", (string)total["unit"]!);
        Assert.Equal(14_683.8, (double)total["value"]!);
        Assert.Equal(1564.2, (double)SelectedFact(sweden, "norway")["value"]!);
    }

    [Fact]
    public async Task ProfessorsAreMeasuredInFullTimeEquivalents()
    {
        var sweden = await QueryWithDiscovery("ProfessorWorkload", "academicWorkforce");
        var staffing = sweden["higherEducation"]!["universityStaffing"]!;

        Assert.Equal("full-time equivalents", (string)staffing["women"]!["unit"]!);
        Assert.Equal(35.4, (double)staffing["women"]!["value"]!);
        Assert.Equal(32.6, (double)SelectedFact(sweden, "lund")["value"]!);
    }

    [Fact]
    public async Task MedicalAwardsMatchTheSameAgeAndProgrammeLength()
    {
        var sweden = await QueryWithDiscovery("MedicalGraduates", "degreeOutcomes");
        var medical = sweden["higherEducation"]!["clinicalDegrees"]!;

        Assert.Equal(19, (int)medical["women"]!["value"]!);
        Assert.Equal(15, (int)medical["men"]!["value"]!);
        Assert.Equal(22, (int)SelectedFact(sweden, "uppsala")["value"]!);
    }

    [Fact]
    public async Task NovemberAbsenceDistinguishesWholeAndPartialWeeks()
    {
        var sweden = await QueryWithDiscovery("NovemberAbsence", "employeeAbsence");
        var absence = sweden["work"]!["mainJobAbsence"]!;

        Assert.Equal("thousand persons", (string)absence["wholeWeek"]!["unit"]!);
        Assert.Equal(350, (double)absence["wholeWeek"]!["value"]!);
        Assert.Equal(639.6, (double)absence["partWeek"]!["value"]!);
        Assert.Equal(414.1, (double)SelectedFact(sweden, "prior")["value"]!);
    }

    [Fact]
    public async Task EarlierEmploymentEstimatesRetainTheirMargin()
    {
        var sweden = await QueryWithDiscovery("EarlierWorkforce", "labourParticipation");
        var workforce = sweden["work"]!["historicalParticipation"]!;

        Assert.Equal(5064.3, (double)workforce["employed"]!["value"]!);
        Assert.Equal(23.8, (double)SelectedFact(sweden, "margin")["value"]!);
    }

    [Fact]
    public async Task ThePublishedTaxRateSurvivesIndependentComponentRounding()
    {
        var sweden = await QueryWithDiscovery("TaxRateComponents", "incomeAssessment");
        var rates = sweden["taxation"]!["localTaxHistory"]!;

        Assert.Equal(32.41, (double)rates["total"]!["value"]!);
        Assert.Equal(20.71, (double)rates["municipality"]!["value"]!);
        Assert.Equal(11.69, (double)rates["region"]!["value"]!);
        Assert.Equal(1.19, (double)SelectedFact(sweden, "parish")["value"]!);
    }

    [Fact]
    public async Task GovernmentBalanceSeparatesTheQuarterFromTheFullYear()
    {
        var sweden = await QueryWithDiscovery("GovernmentIncomeAndSpending", "subnationalAccounts");
        var flows = sweden["governmentAccounts"]!["governmentFlows"]!;

        Assert.Equal(1_561_346, (int)flows["income"]!["value"]!);
        Assert.Equal(1_490_958, (int)flows["expenditure"]!["value"]!);
        Assert.Equal(70_388, (int)flows["balance"]!["value"]!);
        Assert.Equal(8333, (int)SelectedFact(sweden, "firstQuarter")["value"]!);
    }

    [Fact]
    public async Task PartySelectionCountsOfficeholdersAcrossAgeGroups()
    {
        var sweden = await QueryWithDiscovery("OfficeByParty", "politicalOffice");
        var office = sweden["elections"]!["councilPartyProfile"]!;

        Assert.Equal(33_730, (int)office["total"]!["value"]!);
        Assert.Equal(3604, (int)SelectedFact(sweden, "centre")["value"]!);
    }
}
