using Microsoft.AspNetCore.TestHost;
using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task RepairAccreditationsDistinguishDisclosedOrganisationsAndMissingNumbers()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("Accreditation"));
        Assert.Null(response["errors"]);
        var data = response["data"]!;
        Assert.Contains(data["discover"]!["edges"]!.AsArray(), hit =>
            (string)hit!["node"]!["concept"]!["key"]! == "technicalInspection");
        var sweden = data["sweden"]!;
        var repairs = sweden["accreditation"]!["vehicleRepair"]!;
        Assert.Equal(385, (int)repairs["accreditations"]!["value"]!);
        Assert.Equal(381, (int)repairs["organisations"]!["value"]!);
        Assert.Equal(4, (int)repairs["undisclosed"]!["value"]!);
        Assert.Equal("CC0 1.0", (string)repairs["accreditations"]!["source"]!["licence"]!);

        var rows = sweden["compare"]!["rows"]!;
        Assert.Equal("NO_OBSERVATION", (string)rows[0]!["readings"]![0]!["status"]!);
        Assert.Equal(153, (int)rows[1]!["readings"]![0]!["value"]!);
    }

    [Fact]
    public async Task YoungPeopleInBothAndNeitherActivitiesUseTheSameScale()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("YouthParticipation"));
        Assert.Null(response["errors"]);
        var data = response["data"]!;
        Assert.Contains(data["discover"]!["edges"]!.AsArray(), hit =>
            (string)hit!["node"]!["path"]! == "sweden.work.youthStatusByParentEducation");
        var sweden = data["sweden"]!;
        var youth = sweden["work"]!["studyAndWork"]!;
        Assert.Equal(173.8, (double)youth["both"]!["value"]!);
        Assert.Equal(60.5, (double)youth["neither"]!["value"]!);
        var columns = sweden["compare"]!["columns"]!.AsArray();
        Assert.All(columns, column => Assert.Equal("thousand persons", (string)column!["series"]!["unit"]!));
    }

    [Fact]
    public async Task ProgrammeEligibilityAndPassingEverySubjectRemainDistinct()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("SchoolPathways"));
        Assert.Null(response["errors"]);
        var sweden = response["data"]!["sweden"]!;
        var routes = sweden["education"]!["programmeRoutes"]!;
        Assert.Equal(78.9, (double)routes["science"]!["value"]!);
        Assert.Equal(84.1, (double)routes["vocational"]!["value"]!);
        var results = sweden["compare"]!["rows"]![1]!["readings"]!;
        Assert.Equal(71.9, (double)results[2]!["value"]!);
    }

    [Fact]
    public async Task WheelchairsIssuedHaveSeparateCountsAndPopulationRates()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("MobilityAids"));
        Assert.Null(response["errors"]);
        var sweden = response["data"]!["sweden"]!;
        var activity = sweden["assistiveTechnology"]!["wheelchairActivity"]!;
        Assert.Equal(63642, (int)activity["purchased"]!["value"]!);
        Assert.Equal(103472, (int)activity["issued"]!["value"]!);
        Assert.Equal(122535, (int)activity["returned"]!["value"]!);
        var comparison = sweden["compare"]!;
        Assert.Equal("per 10,000 residents", (string)comparison["columns"]![1]!["series"]!["unit"]!);
        Assert.Equal(97.564204, (double)comparison["rows"]![1]!["readings"]![1]!["value"]!);
    }
}
