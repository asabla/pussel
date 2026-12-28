using Microsoft.AspNetCore.TestHost;
using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task SwedishSearchLeadsToDistinctMedicineNoticesByPublicationYear()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("MedicineSupply"));
        Assert.Null(response["errors"]);
        var data = response["data"]!;
        Assert.Contains(data["discover"]!["edges"]!.AsArray(), hit =>
            (string)hit!["node"]!["concept"]!["key"]! == "supplyDisruptions");

        var sweden = data["sweden"]!;
        var supply = sweden["medicineSupply"]!;
        var notices = supply["supplyNotices"]!;
        var source = notices["shortages"]!["source"]!;
        Assert.Equal("Läkemedelsverket", (string)source["publisher"]!);
        Assert.Equal("CC BY 4.0", (string)source["licence"]!);
        Assert.Equal(2370, (int)notices["shortages"]!["value"]!);
        Assert.Equal(625, (int)notices["cessations"]!["value"]!);
        Assert.Equal("NO_OBSERVATION", (string)supply["earlier"]!["cessations"]!["status"]!);

        var counts = sweden["compare"]!["rows"]![0]!["readings"]!;
        Assert.Equal(2443, (int)counts[0]!["value"]!);
        Assert.Equal(600, (int)counts[1]!["value"]!);
        Assert.Equal(76, (int)counts[2]!["value"]!);
    }

    [Fact]
    public async Task RecentGraduatesHaveOnlyCompletedTheShortFollowUp()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("ArtsCohorts"));
        Assert.Null(response["errors"]);
        var sweden = response["data"]!["sweden"]!;
        var entrants = sweden["artsEducation"]!["artsProgression"]!;
        Assert.Equal(229, (int)entrants["oneYear"]!["value"]!);
        Assert.Equal("NO_OBSERVATION", (string)entrants["threeYears"]!["status"]!);
        Assert.Null(entrants["threeYears"]!["value"]);
        var rows = sweden["compare"]!["rows"]!;
        Assert.Equal(792, (int)rows[0]!["readings"]![2]!["value"]!);
        Assert.Equal("NO_OBSERVATION", (string)rows[10]!["readings"]![2]!["status"]!);
    }

    [Fact]
    public async Task ChildcareAndDentalMeasuresKeepTheirRespectiveDenominators()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("ChildcareAndCare"));
        Assert.Null(response["errors"]);
        var sweden = response["data"]!["sweden"]!;
        var preschool = sweden["childcare"]!["preschoolEnrolment"]!;
        Assert.Equal(468070, (int)preschool["children"]!["value"]!);
        var comparison = sweden["compare"]!;
        var columns = comparison["columns"]!.AsArray();
        Assert.Equal(["children", "%", "prescriptions per 1,000 residents"],
            columns.Select(column => (string)column!["series"]!["unit"]!).ToArray());
        var readings = comparison["rows"]![2]!["readings"]!;
        Assert.Equal(84.896843, (double)readings[1]!["value"]!);
        Assert.Equal(16.2, (double)readings[2]!["value"]!);
    }

    [Fact]
    public async Task InstalledCapacityAndFinalEnergyUseKeepDifferentUnits()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("RenewablePower"));
        Assert.Null(response["errors"]);
        var sweden = response["data"]!["sweden"]!;
        var energy = sweden["energy"]!;
        Assert.Equal("MW", (string)energy["renewableCapacity"]!["wind"]!["unit"]!);
        Assert.Equal("MWh", (string)energy["energyUse"]!["transport"]!["unit"]!);
        var capacity = sweden["compare"]!["rows"]![5]!["readings"]!;
        Assert.Equal(5541.37, (double)capacity[0]!["value"]!);
        Assert.Equal(18126.51, (double)capacity[1]!["value"]!);
    }
}
