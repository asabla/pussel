using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task PublishedCommuterRoutesKeepTheirDirection()
    {
        var sweden = await QueryWithDiscovery("CommutingRoutes", "workLocation");
        var route = sweden["compare"]!["rows"]![0]!["readings"]![0]!;
        Assert.Equal(7240, (int)route["value"]!);
        Assert.Equal("commuters", (string)route["unit"]!);
    }

    [Fact]
    public async Task OccupationsWithoutAnAssessmentStaySeparateFromStableDemand()
    {
        var sweden = await QueryWithDiscovery("OccupationDemand", "staffDemand");
        var shortages = sweden["work"]!["nationalOutlook"]!;
        Assert.Equal(32, (int)shortages["rising"]!["value"]!);
        Assert.Equal(3, (int)shortages["stable"]!["value"]!);
        Assert.Equal(2, (int)shortages["falling"]!["value"]!);
        Assert.Equal(54, (int)sweden["compare"]!["rows"]![0]!["readings"]![0]!["value"]!);
    }

    [Fact]
    public async Task RetailSupervisionSeparatesPurchasesFromOutletsAndStaffTime()
    {
        var sweden = await QueryWithDiscovery("RetailChecks", "retailSupervision");
        var prevention = sweden["prevention"]!;
        Assert.Equal(708, (int)prevention["retailChecks"]!["outlets"]!["value"]!);
        Assert.Equal(925, (int)prevention["retailChecks"]!["purchases"]!["value"]!);
        Assert.Equal(83.99, (double)prevention["supervisionStaff"]!["tobacco"]!["value"]!);
        Assert.Equal(179, (int)prevention["schoolPolicies"]!["compulsory"]!["value"]!);
    }

    [Fact]
    public async Task HeatExposureUsesTheSameSurveyQuestionAcrossSettlementGroups()
    {
        var sweden = await QueryWithDiscovery("SummerHeat", "indoorExposure");
        var summer = sweden["environmentalHealth"]!["summerHeatByArea"]!;
        Assert.Equal(16.3, (double)summer["metropolitan"]!["value"]!);
        Assert.Equal(14.4, (double)summer["largerCities"]!["value"]!);
        Assert.Equal(11.2, (double)summer["smallerTownsAndRural"]!["value"]!);
        Assert.Equal(16.3, (double)sweden["compare"]!["rows"]![0]!["readings"]![0]!["value"]!);
    }

    [Fact]
    public async Task VehicleGasKeepsVolumeSeparateFromMass()
    {
        var sweden = await QueryWithDiscovery("VehicleGas", "roadFuelSupply");
        var fuel = sweden["energy"]!["decemberVehicleGas"]!;
        Assert.Equal("thousand normal cubic metres", (string)fuel["compressed"]!["unit"]!);
        Assert.Equal("thousand kg", (string)fuel["liquefied"]!["unit"]!);
        var rows = sweden["compare"]!["rows"]!;
        Assert.Equal(12246, (int)rows[0]!["readings"]![0]!["value"]!);
        Assert.Equal(4743, (int)rows[1]!["readings"]![1]!["value"]!);
    }

    [Fact]
    public async Task MonthlyCareCoverageAndRollingAssistanceDecisionsKeepTheirUnits()
    {
        var sweden = await QueryWithDiscovery("CareDecisions", "familyCare");
        var care = sweden["familySupport"]!["decemberCare"]!;
        Assert.Equal(104706, (int)care["children"]!["value"]!);
        Assert.Equal(107447, (int)care["recipients"]!["value"]!);
        var decisions = sweden["personalAssistance"]!["decemberAssistance"]!;
        Assert.Equal(430, (int)decisions["granted"]!["value"]!);
        Assert.Equal("decisions", (string)decisions["declined"]!["unit"]!);
    }

    [Fact]
    public async Task DecemberInflationComparesLikeMonthsAtDifferentInterestAssumptions()
    {
        var sweden = await QueryWithDiscovery("DecemberPrices", "livingCosts");
        var inflation = sweden["economy"]!["decemberInflation"]!;
        Assert.Equal(2.3, (double)inflation["excludingEnergy"]!["value"]!);
        var rows = sweden["compare"]!["rows"]!;
        Assert.Equal(0.8, (double)rows[0]!["readings"]![0]!["value"]!);
        Assert.Equal(2.1, (double)rows[1]!["readings"]![1]!["value"]!);
        Assert.Equal(203272549, (int)sweden["work"]!["decemberPayroll"]!["payroll"]!["value"]!);
    }

    [Fact]
    public async Task BicycleAndBathingListingsExposeCoordinatesAndComparableCounts()
    {
        var sweden = await QueryWithDiscovery("CyclingAndBathing", "roadInfrastructure");
        var parking = sweden["transport"]!["travelFacilities"]!["series"]!["edges"]![0]!["node"]!;
        Assert.Equal(46, (int)parking["locations"]!["totalCount"]!);
        var bathing = sweden["culture"]!["recreationLocations"]!["series"]!["edges"]![0]!["node"]!;
        var sites = bathing["locations"]!;
        Assert.Equal(8, (int)sites["totalCount"]!);
        Assert.All(sites["edges"]!.AsArray(), site =>
        {
            Assert.InRange((double)site!["node"]!["latitude"]!, 60, 61);
            Assert.InRange((double)site["node"]!["longitude"]!, 17, 18);
        });
        var counts = sweden["compare"]!["rows"]![0]!["readings"]!;
        Assert.Equal(12, (int)counts[0]!["value"]!);
        Assert.Equal(23, (int)counts[1]!["value"]!);
        Assert.Equal(4, (int)counts[2]!["value"]!);
    }
}
