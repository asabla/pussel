using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task AnnualAidAndOpeningDebtKeepTheSameRegistrationCategories()
    {
        var sweden = await QueryWithDiscovery("StudyRegistration", "studySupport");
        var aid = sweden["studentFinance"]!["studyRegistration"]!;
        var debt = sweden["studentDebt"]!["openingDebtByRegistration"]!;
        Assert.Equal(515457, (int)aid["registered"]!["value"]!);
        Assert.Equal(1666, (int)aid["unregistered"]!["value"]!);
        Assert.Equal(1703077, (int)debt["registered"]!["value"]!);
        Assert.Equal(88162, (int)debt["unregistered"]!["value"]!);

        var recipient = Assert.Single(sweden["recipients"]!["edges"]!.AsArray());
        var fact = recipient!["node"]!["fact"]!;
        Assert.Equal((int)aid["unregistered"]!["value"]!, (int)fact["value"]!);
        Assert.Equal("persons", (string)fact["unit"]!);
    }

    [Fact]
    public async Task EuropeanTurnoutHasAnAgeSpecificMarginInPercentagePoints()
    {
        var sweden = await QueryWithDiscovery("EuropeanTurnout", "voting");
        var turnout = sweden["elections"]!["europeanParticipation"]!;
        Assert.Equal(46.9, (double)turnout["youngAdults"]!["value"]!);
        Assert.Equal(55.1, (double)turnout["olderAdults"]!["value"]!);
        Assert.Equal("%", (string)turnout["olderAdults"]!["unit"]!);

        var margin = Assert.Single(sweden["margin"]!["edges"]!.AsArray());
        var fact = margin!["node"]!["fact"]!;
        Assert.Equal(0.9, (double)fact["value"]!);
        Assert.Equal("percentage points", (string)fact["unit"]!);
    }

    [Fact]
    public async Task CountySurveySeparatesTheEstimateFromItsResponseCount()
    {
        var sweden = await QueryWithDiscovery("CountyLeisure", "physicalActivity");
        var estimate = Assert.Single(sweden["estimate"]!["edges"]!.AsArray());
        var sample = Assert.Single(sweden["sample"]!["edges"]!.AsArray());
        Assert.Equal(15.4, (double)estimate!["node"]!["fact"]!["value"]!);
        Assert.Equal("%", (string)estimate["node"]!["fact"]!["unit"]!);
        Assert.Equal(7790, (int)sample!["node"]!["fact"]!["value"]!);
        Assert.Equal("responses", (string)sample["node"]!["fact"]!["unit"]!);
    }

    [Fact]
    public async Task BathingSiteCountCoversTheFullDirectoryAndRetainsAttribution()
    {
        var sweden = await QueryWithDiscovery("BathingSites", "recreation");
        var site = Assert.Single(sweden["sites"]!["edges"]!.AsArray());
        var series = site!["node"]!;
        var locations = series["locations"]!;
        Assert.Equal(14, (int)series["fact"]!["value"]!);
        Assert.Equal("CC BY 4.0", (string)series["fact"]!["source"]!["licence"]!);
        Assert.Equal(14, (int)locations["totalCount"]!);
        Assert.Equal(3, locations["edges"]!.AsArray().Count);
    }
}
