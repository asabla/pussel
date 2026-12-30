using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task DownwardActivationKeepsItsSignAndTheNumberOfReportedHours()
    {
        var sweden = await QueryWithDiscovery("ReserveEnergy", "electricityBalancing");
        var facts = sweden["energy"]!["reserveEnergy"]!;
        Assert.Equal(324.46174075, (double)facts["up"]!["value"]!);
        Assert.Equal("MWh", (string)facts["up"]!["unit"]!);
        Assert.Equal(-4022.56999975, (double)facts["down"]!["value"]!);
        Assert.Equal("MWh", (string)facts["down"]!["unit"]!);
        Assert.Equal(3048, (int)SelectedFact(sweden, "downHours")["value"]!);
        Assert.Equal(6999, (int)SelectedFact(sweden, "normalHours")["value"]!);
    }

    [Fact]
    public async Task GeneralDentalAllowanceUsesTheYearEndingInJune()
    {
        var sweden = await QueryWithDiscovery("DentalAllowance", "oralHealth");
        var facts = sweden["health"]!["dentalAllowance"]!;
        Assert.Equal(5066104, (int)facts["recipients"]!["value"]!);
        Assert.Equal("persons", (string)facts["recipients"]!["unit"]!);
        Assert.Equal(66.6, (double)facts["share"]!["value"]!);
        Assert.Equal("%", (string)facts["share"]!["unit"]!);
    }

    [Fact]
    public async Task DecemberBirthsRetainTheSharedAllowanceDenominator()
    {
        var sweden = await QueryWithDiscovery("ChildAllowanceChange", "parenthood");
        var facts = sweden["familySupport"]!["childAllowanceChange"]!;
        Assert.Equal(5627, (int)facts["shared"]!["value"]!);
        Assert.Equal("children", (string)facts["shared"]!["unit"]!);
        Assert.Equal(1217, (int)facts["changed"]!["value"]!);
        Assert.Equal("children", (string)facts["changed"]!["unit"]!);
        Assert.Equal(21.6, (double)facts["share"]!["value"]!);
        Assert.Equal("%", (string)facts["share"]!["unit"]!);
    }

    [Fact]
    public async Task DecemberPriceChangesCompareWithThePreviousDecember()
    {
        var sweden = await QueryWithDiscovery("TradePrices", "producerPrices");
        var facts = sweden["economy"]!["tradePrices"]!;
        Assert.Equal(-6.7, (double)facts["imports"]!["value"]!);
        Assert.Equal("%", (string)facts["imports"]!["unit"]!);
        Assert.Equal(-6.5, (double)facts["exports"]!["value"]!);
        Assert.Equal("%", (string)facts["exports"]!["unit"]!);
    }

    [Fact]
    public async Task FourthQuarterVolumesUseTheSameIndexBase()
    {
        var sweden = await QueryWithDiscovery("TradeVolume", "merchandise");
        var facts = sweden["commerce"]!["tradeVolume"]!;
        Assert.Equal(130, (int)facts["imports"]!["value"]!);
        Assert.Equal("index", (string)facts["imports"]!["unit"]!);
        Assert.Equal(134, (int)facts["exports"]!["value"]!);
        Assert.Equal("index", (string)facts["exports"]!["unit"]!);
    }

    [Fact]
    public async Task OnlineTurnoverDistinguishesPercentAndPercentagePoints()
    {
        var sweden = await QueryWithDiscovery("OnlineTurnoverShare", "electronicCommerce");
        var facts = sweden["digital"]!["onlineTurnoverShare"]!;
        Assert.Equal(26, (int)facts["share"]!["value"]!);
        Assert.Equal("%", (string)facts["share"]!["unit"]!);
        Assert.Equal(1, (int)facts["margin"]!["value"]!);
        Assert.Equal("percentage points", (string)facts["margin"]!["unit"]!);
    }

    [Fact]
    public async Task DesignatedLandExcludesTheWaterArea()
    {
        var sweden = await QueryWithDiscovery("DesignatedInterests", "nationalInterests");
        var facts = sweden["landUse"]!["designatedInterests"]!;
        Assert.Equal(16745516, (int)facts["chapterThree"]!["value"]!);
        Assert.Equal("hectares", (string)facts["chapterThree"]!["unit"]!);
        Assert.Equal(13166806, (int)facts["chapterFour"]!["value"]!);
        Assert.Equal(24261586, (int)SelectedFact(sweden, "surface")["value"]!);
    }

    [Fact]
    public async Task OperatingCostsAndInvestmentExplainThePublishedTotal()
    {
        var sweden = await QueryWithDiscovery("UniversitySpending", "researchExpenditure");
        var facts = sweden["researchAndDevelopment"]!["universitySpending"]!;
        Assert.Equal(51154, (int)facts["total"]!["value"]!);
        Assert.Equal("million SEK", (string)facts["total"]!["unit"]!);
        Assert.Equal(49669, (int)facts["operations"]!["value"]!);
        Assert.Equal(1485, (int)facts["investment"]!["value"]!);
    }

    [Fact]
    public async Task ResearchWorkAndItsMarginUseFullTimeEquivalents()
    {
        var sweden = await QueryWithDiscovery("UniversityResearchTime", "researchLabour");
        var facts = sweden["researchAndDevelopment"]!["universityResearchTime"]!;
        Assert.Equal(22145, (int)facts["work"]!["value"]!);
        Assert.Equal("full-time equivalents", (string)facts["work"]!["unit"]!);
        Assert.Equal(451, (int)facts["margin"]!["value"]!);
        Assert.Equal("full-time equivalents", (string)facts["margin"]!["unit"]!);
    }

    [Fact]
    public async Task TheNationalRegisterIncludesOtherHouseholdTypes()
    {
        var sweden = await QueryWithDiscovery("HouseholdBreakdown", "householdComposition");
        var facts = sweden["housing"]!["householdBreakdown"]!;
        Assert.Equal(5002559, (int)facts["total"]!["value"]!);
        Assert.Equal("households", (string)facts["total"]!["unit"]!);
        Assert.Equal(1071474, (int)facts["couples"]!["value"]!);
        Assert.Equal(354168, (int)facts["single"]!["value"]!);
    }

    [Fact]
    public async Task TheApartmentSurveyKeepsItsSampleSizeAndAreaUnit()
    {
        var sweden = await QueryWithDiscovery("ApartmentMeasurements", "buildingProjects");
        var facts = sweden["housing"]!["apartmentMeasurements"]!;
        Assert.Equal(11653, (int)facts["dwellings"]!["value"]!);
        Assert.Equal("dwellings", (string)facts["dwellings"]!["unit"]!);
        Assert.Equal(59.7, (double)facts["livingArea"]!["value"]!);
        Assert.Equal("m² per dwelling", (string)facts["livingArea"]!["unit"]!);
    }

    [Fact]
    public async Task ThePublishedCitizenshipTotalSurvivesDisclosureProtection()
    {
        var sweden = await QueryWithDiscovery("NewCitizens", "citizenshipAcquisition");
        var facts = sweden["migration"]!["newCitizens"]!;
        Assert.Equal(37494, (int)facts["total"]!["value"]!);
        Assert.Equal("persons", (string)facts["total"]!["unit"]!);
        Assert.Equal(18233, (int)facts["women"]!["value"]!);
        Assert.Equal(19259, (int)facts["men"]!["value"]!);
        Assert.Equal(8915, (int)SelectedFact(sweden, "quarter")["value"]!);
    }

    [Fact]
    public async Task ElectricityFlowsRetainTheirPublishedTerajouleValues()
    {
        var sweden = await QueryWithDiscovery("ElectricityBalance", "energyAccounts");
        Assert.Equal(18590, (int)SelectedFact(sweden, "imports")["value"]!);
        Assert.Equal(3146, (int)SelectedFact(sweden, "exports")["value"]!);
    }

    [Fact]
    public async Task CommissionedResearchSeparatesEducationFromCulture()
    {
        var sweden = await QueryWithDiscovery("ResearchPurpose", "publicResearch");
        var education = SelectedFact(sweden, "education");
        Assert.Equal(206, (int)education["value"]!);
        Assert.Equal("million SEK", (string)education["unit"]!);
        Assert.Equal(34, (int)SelectedFact(sweden, "culture")["value"]!);
    }
}
