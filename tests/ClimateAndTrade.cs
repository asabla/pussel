using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task DailyMeansRequireACompleteStationYearAndRetainTheQualityFlag()
    {
        var sweden = await QueryWithDiscovery("TemperatureDays", "temperatureExtremes");
        var weather = sweden["weather"]!;
        var incomplete = weather["incomplete"]!["kiruna"]!;
        Assert.Equal("NO_OBSERVATION", (string)incomplete["status"]!);
        Assert.Null(incomplete["value"]);

        var days = weather["dailyMeanThresholds"]!;
        var kiruna = days["kiruna"]!;
        Assert.Equal(172, (int)kiruna["value"]!);
        Assert.Equal("Y", (string)kiruna["evidence"]![0]!["observation"]!["flag"]!);
        Assert.Equal(26, (int)days["gothenburg"]!["value"]!);
        Assert.Equal(20, (int)days["lund"]!["value"]!);
        Assert.Equal(17, (int)SelectedFact(sweden, "warmDays")["value"]!);
    }

    [Fact]
    public async Task ShorelineDevelopmentSeparatesBuildingCountsFromAffectedLength()
    {
        var sweden = await QueryWithDiscovery("ShorelinePressure", "shorelineDevelopment");
        var shore = sweden["landUse"]!["shorelinePressure"]!;
        Assert.Equal(16130, (int)shore["buildings"]!["value"]!);
        Assert.Equal(4347, (int)SelectedFact(sweden, "sea")["value"]!);
        Assert.Equal(60946, (int)shore["developed"]!["value"]!);
        Assert.Equal(167, (int)shore["newDevelopment"]!["value"]!);
        Assert.Equal("km", (string)shore["newDevelopment"]!["unit"]!);
    }

    [Fact]
    public async Task DecemberTradeCanBeNarrowedToOneDestination()
    {
        var sweden = await QueryWithDiscovery("PartnerTrade", "trade");
        var trade = sweden["economy"]!["decemberGoodsTrade"]!;
        Assert.Equal(159315374, (int)trade["imports"]!["value"]!);
        Assert.Equal(163109585, (int)trade["exports"]!["value"]!);
        Assert.Equal(16158241, (int)SelectedFact(sweden, "norway")["value"]!);
        Assert.Equal("thousand SEK", (string)SelectedFact(sweden, "norway")["unit"]!);
    }

    [Fact]
    public async Task ParentalBenefitDistinguishesRecipientsAndNetDays()
    {
        var sweden = await QueryWithDiscovery("ParentalBenefitMonths", "parenthood");
        var benefit = sweden["familySupport"]!["decemberParentalBenefit"]!;
        Assert.Equal(219708, (int)benefit["recipients"]!["value"]!);
        Assert.Equal(2944038, (int)benefit["days"]!["value"]!);
        Assert.Equal(754569, (int)SelectedFact(sweden, "men")["value"]!);
    }

    [Fact]
    public async Task CorporateCreditAndIndustrialOutputRetainTheirOwnUnits()
    {
        var sweden = await QueryWithDiscovery("BusinessBorrowing", "creditMarkets");
        var loans = sweden["finance"]!["decemberBusinessCredit"]!;
        var output = sweden["business"]!["decemberIndustry"]!;
        Assert.Equal(2847828, (int)loans["outstanding"]!["value"]!);
        Assert.Equal(193093, (int)loans["borrowers"]!["value"]!);
        Assert.Equal(4.07, (double)loans["medianRate"]!["value"]!);
        Assert.Equal("%", (string)loans["medianRate"]!["unit"]!);
        Assert.Equal(110.1, (double)output["adjusted"]!["value"]!);
        Assert.Equal("index (2021 = 100)", (string)output["adjusted"]!["unit"]!);
    }

    [Fact]
    public async Task ConversionsAndDemolitionHaveDifferentScopesFromNewConstruction()
    {
        var sweden = await QueryWithDiscovery("HousingConversions", "apartmentStockChanges");
        var changes = sweden["housing"]!["apartmentChanges"]!;
        var prices = sweden["prices"]!["newApartmentPrices"]!;
        Assert.Equal(1459, (int)changes["converted"]!["value"]!);
        Assert.Equal(1255, (int)changes["demolishedRentals"]!["value"]!);
        Assert.Equal(3582800, (int)prices["perDwelling"]!["value"]!);
        Assert.Equal(60018, (int)prices["perSquareMetre"]!["value"]!);
        Assert.Equal("SEK/m²", (string)prices["perSquareMetre"]!["unit"]!);
    }

    [Fact]
    public async Task ResidenceAndEmploymentUseTheOriginalArrivalYear()
    {
        var sweden = await QueryWithDiscovery("RegisteredArrivals", "arrivalOutcomes");
        var cohort = sweden["migration"]!["newResidentOutcomes"]!;
        Assert.Equal(33663, (int)cohort["arrivals"]!["value"]!);
        Assert.Equal(27632, (int)cohort["remaining"]!["value"]!);
        Assert.Equal(19950, (int)cohort["employed"]!["value"]!);
    }

    [Fact]
    public async Task CentralGovernmentHeadcountAndFullTimeEquivalentsStayDistinct()
    {
        var sweden = await QueryWithDiscovery("PublicEmployment", "publicEmployment");
        var staff = sweden["work"]!["centralEmployment"]!;
        Assert.Equal(281100, (int)staff["employees"]!["value"]!);
        Assert.Equal(268700, (int)staff["fullTime"]!["value"]!);
        Assert.Equal("full-time equivalents", (string)staff["fullTime"]!["unit"]!);
    }

    [Fact]
    public async Task ArtsProgrammesHaveSeparateAnnualEntrantsAndCompletions()
    {
        var sweden = await QueryWithDiscovery("ArtsCompletions", "artsProgrammes");
        var arts = sweden["artsEducation"]!["artsCourseOutcomes"]!;
        Assert.Equal(2976, (int)arts["entrants"]!["value"]!);
        Assert.Equal(2501, (int)arts["completions"]!["value"]!);
    }

    [Fact]
    public async Task WeeklyDeathsCanBeSelectedByPublicationAndWeek()
    {
        var sweden = await QueryWithDiscovery("WeeklyDeaths", "deathCounts");
        Assert.Equal(1900, (int)SelectedFact(sweden, "firstWeek")["value"]!);
    }
}
