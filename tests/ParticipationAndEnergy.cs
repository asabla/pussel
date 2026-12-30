using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task DistrictHeatOutputAndHistoricalElectricityUseDifferentEnergyUnits()
    {
        var sweden = await QueryWithDiscovery("HeatAndPower", "heat");
        var energy = sweden["energy"]!;
        var heat = energy["heatSources"]!;
        Assert.Equal(30597331, (int)heat["combinedPlants"]!["value"]!);
        Assert.Equal(4984955, (int)heat["heatPumps"]!["value"]!);
        Assert.Equal(5623421, (int)heat["wasteHeat"]!["value"]!);
        Assert.Equal("MWh", (string)heat["combinedPlants"]!["unit"]!);
        var trade = energy["energySupply"]!;
        Assert.Equal(49576, (int)trade["imports"]!["value"]!);
        Assert.Equal(32706, (int)trade["exports"]!["value"]!);
        Assert.Equal("TJ", (string)trade["imports"]!["unit"]!);
    }

    [Fact]
    public async Task StudyCircleCountsAndLibraryRatingsRetainTheirOwnUnits()
    {
        var sweden = await QueryWithDiscovery("LearningAndLibraries", "studyAssociations");
        var circles = sweden["adultEducation"]!["studyCircles"]!;
        Assert.Equal(3737, (int)circles["distance"]!["value"]!);
        Assert.Equal(88712, (int)circles["inPerson"]!["value"]!);
        Assert.Equal(989, (int)circles["blended"]!["value"]!);
        Assert.Equal("events", (string)circles["blended"]!["unit"]!);

        var digital = sweden["publicOpinion"]!["libraryRatings"]!["digital"]!;
        Assert.Equal(89, (int)digital["value"]!);
        Assert.Equal("%", (string)digital["unit"]!);
        var match = Assert.Single(sweden["findSeries"]!["edges"]!.AsArray());
        var uncertainty = match!["node"]!["latest"]!;
        Assert.Equal(2026, (int)uncertainty["year"]!);
        Assert.Equal(1.8, (double)uncertainty["value"]!);
        Assert.Equal("percentage points", (string)uncertainty["unit"]!);
    }

    [Fact]
    public async Task CountySelectionsKeepSchoolYearsAndCareSurveyCoverageExplicit()
    {
        var sweden = await QueryWithDiscovery("CountyParticipation", "studySupport");
        var students = sweden["studentFinance"]!["countyTransitionAid"]!;
        Assert.Equal(5595, (int)students["stockholm"]!["value"]!);
        Assert.Equal(2851, (int)students["skane"]!["value"]!);
        var match = Assert.Single(sweden["findSeries"]!["edges"]!.AsArray());
        var withdrawal = match!["node"]!["latest"]!;
        Assert.Equal(2025, (int)withdrawal["year"]!);
        Assert.Equal(11.4, (double)withdrawal["value"]!);
        Assert.Equal("%", (string)withdrawal["unit"]!);

        var care = sweden["elderCare"]!;
        Assert.Equal(58, (int)care["countyCareSurvey"]!["skane"]!["value"]!);
        Assert.Equal(3, (int)care["countyAntibiotics"]!["skane"]!["value"]!);
    }

    [Fact]
    public async Task FacilitySelectionsKeepThePublisherAndMappedListingCount()
    {
        var sweden = await QueryWithDiscovery("PublicFacilities", "outdoorFacilities");
        var jetties = Assert.Single(sweden["jetties"]!["edges"]!.AsArray())!["node"]!;
        Assert.Equal("Lidingö stad", (string)jetties["source"]!["publisher"]!);
        Assert.Equal(24, (int)jetties["locations"]!["totalCount"]!);
        var site = jetties["locations"]!["edges"]![0]!["node"]!;
        Assert.InRange((double)site["longitude"]!, 18, 19);
        Assert.InRange((double)site["latitude"]!, 59, 60);

        var racks = Assert.Single(sweden["racks"]!["edges"]!.AsArray())!["node"]!;
        Assert.Equal("Lomma kommun", (string)racks["source"]!["publisher"]!);
        Assert.Equal(884, (int)racks["locations"]!["totalCount"]!);
        Assert.Equal(3, racks["locations"]!["edges"]!.AsArray().Count);
    }
}
