using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task WorldHeritagePropertiesCanSpanSeveralMappedParts()
    {
        var sweden = await QueryWithDiscovery("HeritageCoverage", "historicProtection");
        var facts = sweden["culture"]!["heritageCoverage"]!;
        Assert.Equal(15, (int)facts["sites"]!["value"]!);
        Assert.Equal("sites", (string)facts["sites"]!["unit"]!);
        Assert.Equal(39, (int)facts["parts"]!["value"]!);
        Assert.Equal("parts", (string)facts["parts"]!["unit"]!);
        Assert.Equal(11, (int)SelectedFact(sweden, "port")["value"]!);
        Assert.Equal(275, (int)SelectedFact(sweden, "protected")["value"]!);
    }

    [Fact]
    public async Task CollectionTotalsIncludeOtherArtForms()
    {
        var sweden = await QueryWithDiscovery("RegionalArt", "heritageCollections");
        var facts = sweden["culture"]!["regionalArt"]!;
        Assert.Equal(67885, (int)facts["works"]!["value"]!);
        Assert.Equal("works", (string)facts["works"]!["unit"]!);
        Assert.Equal(40655, (int)facts["prints"]!["value"]!);
        Assert.Equal(13828, (int)facts["paintings"]!["value"]!);
        Assert.Equal(2102, (int)SelectedFact(sweden, "sculpture")["value"]!);
    }

    [Fact]
    public async Task CareStatisticsCountDirectoryListings()
    {
        var sweden = await QueryWithDiscovery("CareLocations", "careCapacity");
        var facts = sweden["health"]!["careLocations"]!;
        Assert.Equal(22, (int)facts["hospitals"]!["value"]!);
        Assert.Equal("listings", (string)facts["hospitals"]!["unit"]!);
        Assert.Equal(215, (int)facts["centres"]!["value"]!);
        Assert.Equal("listings", (string)facts["centres"]!["unit"]!);
    }

    [Fact]
    public async Task InnovationServicesCanShareAPostalAddress()
    {
        var sweden = await QueryWithDiscovery("InnovationLocations", "businessInnovation");
        var facts = sweden["business"]!["innovationLocations"]!;
        Assert.Equal(8, (int)facts["incubators"]!["value"]!);
        Assert.Equal("listings", (string)facts["incubators"]!["unit"]!);
        Assert.Equal(6, (int)facts["parks"]!["value"]!);
        Assert.Equal("listings", (string)facts["parks"]!["unit"]!);
    }

    [Fact]
    public async Task TheConstructionShareUsesAllFlatsAsItsDenominator()
    {
        var sweden = await QueryWithDiscovery("FlatConstruction", "homes");
        var facts = sweden["housing"]!["flatConstruction"]!;
        Assert.Equal(2777269, (int)facts["total"]!["value"]!);
        Assert.Equal("flats", (string)facts["total"]!["unit"]!);
        Assert.Equal(884878, (int)facts["cohort"]!["value"]!);
        Assert.Equal("flats", (string)facts["cohort"]!["unit"]!);
        Assert.Equal(31.9, (double)facts["share"]!["value"]!);
        Assert.Equal("%", (string)facts["share"]!["unit"]!);
        Assert.Equal(621459, (int)SelectedFact(sweden, "early")["value"]!);
    }

    [Fact]
    public async Task FinancialTransactionsRemainSeparateFromClosingBalances()
    {
        var sweden = await QueryWithDiscovery("SectorBalanceSummary", "sectorAccounts");
        var facts = sweden["finance"]!["sectorBalanceSummary"]!;
        Assert.Equal(27084, (int)facts["transactions"]!["value"]!);
        Assert.Equal("million SEK", (string)facts["transactions"]!["unit"]!);
        Assert.Equal(4059475, (int)facts["position"]!["value"]!);
        Assert.Equal("million SEK", (string)facts["position"]!["unit"]!);
    }

    [Fact]
    public async Task OrdinaryAndEnhancedBaseAmountsUseKronor()
    {
        var sweden = await QueryWithDiscovery("PriceBaseAmounts", "livingCosts");
        var facts = sweden["economy"]!["priceBaseAmounts"]!;
        Assert.Equal(58800, (int)facts["ordinary"]!["value"]!);
        Assert.Equal("SEK", (string)facts["ordinary"]!["unit"]!);
        Assert.Equal(60000, (int)facts["enhanced"]!["value"]!);
        Assert.Equal("SEK", (string)facts["enhanced"]!["unit"]!);
    }

    [Fact]
    public async Task PublicWorkplaceSharesKeepTheirSurveyMargins()
    {
        var sweden = await QueryWithDiscovery("InnovationPractice", "publicInnovation");
        var facts = sweden["publicAdministration"]!["innovationPractice"]!;
        Assert.Equal(174, (int)facts["organisations"]!["value"]!);
        Assert.Equal("organisations", (string)facts["organisations"]!["unit"]!);
        Assert.Equal(10418, (int)facts["workplaces"]!["value"]!);
        Assert.Equal("workplaces", (string)facts["workplaces"]!["unit"]!);
        Assert.Equal(51, (int)facts["share"]!["value"]!);
        Assert.Equal("%", (string)facts["share"]!["unit"]!);
        Assert.Equal(4, (int)facts["margin"]!["value"]!);
        Assert.Equal("percentage points", (string)facts["margin"]!["unit"]!);
    }

    [Fact]
    public async Task VitalRatesHaveDifferentNumerators()
    {
        var sweden = await QueryWithDiscovery("VitalRates", "populationDynamics");
        var facts = sweden["demography"]!["vitalRates"]!;
        Assert.Equal(9.2, (double)facts["births"]!["value"]!);
        Assert.Equal("births per 1,000 people", (string)facts["births"]!["unit"]!);
        Assert.Equal(8.7, (double)facts["deaths"]!["value"]!);
        Assert.Equal("deaths per 1,000 people", (string)facts["deaths"]!["unit"]!);
        Assert.Equal(10605529, (int)SelectedFact(sweden, "residents")["value"]!);
    }

    [Fact]
    public async Task DirectoryCoordinatesUseTheSameGeographicOrderAcrossPublishers()
    {
        var sweden = await QueryWithDiscovery("WestSwedenLocations", "visitorEconomy");
        var tourism = Assert.Single(sweden["visitors"]!["edges"]!.AsArray());
        var visitors = tourism!["node"]!["locations"]!;
        Assert.Equal(1832, (int)visitors["totalCount"]!);
        Assert.All(visitors["edges"]!.AsArray(), entry =>
        {
            var point = entry!["node"]!;
            Assert.InRange((double)point["latitude"]!, 57, 60);
            Assert.InRange((double)point["longitude"]!, 10, 15);
        });

        var business = Assert.Single(sweden["incubators"]!["edges"]!.AsArray());
        var sites = business!["node"]!["locations"]!["edges"]!.AsArray();
        var boras = sites.Single(entry => (string)entry!["node"]!["name"]! == "Borås INK")!["node"]!;
        Assert.Equal(57.724742, (double)boras["latitude"]!, 6);
        Assert.Equal(12.937444, (double)boras["longitude"]!, 6);
    }
}
