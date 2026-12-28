using Microsoft.AspNetCore.TestHost;
using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task PublicApplicationsStaySeparateFromCorrectionsAndTranslations()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("PatentDocuments"));
        Assert.Null(response["errors"]);
        var data = response["data"]!;
        Assert.Contains(data["discover"]!["edges"]!.AsArray(), hit =>
            (string)hit!["node"]!["concept"]!["key"]! == "patentPublication");
        var sweden = data["sweden"]!;
        var documents = sweden["researchAndDevelopment"]!["patentDocuments"]!;
        Assert.Equal(1161, (int)documents["applications"]!["value"]!);
        Assert.Equal(1340, (int)documents["specifications"]!["value"]!);
        Assert.Equal(5887, (int)documents["translations"]!["value"]!);
        Assert.Equal("CC0 1.0", (string)documents["applications"]!["source"]!["licence"]!);
        var rows = sweden["compare"]!["rows"]!;
        Assert.Equal(1302, (int)rows[0]!["readings"]![0]!["value"]!);
        Assert.Equal(5, (int)rows[1]!["readings"]![1]!["value"]!);
    }

    [Fact]
    public async Task ClubAttendanceUsesThePopulationOfEachAgeBand()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("ClubParticipation"));
        Assert.Null(response["errors"]);
        var data = response["data"]!;
        Assert.Contains(data["discover"]!["edges"]!.AsArray(), hit =>
            (string)hit!["node"]!["concept"]!["key"]! == "clubSport");
        var sweden = data["sweden"]!;
        var sport = sweden["sport"]!;
        Assert.Contains("2025", (string)sport["clubAttendance"]!["description"]!);
        var football = sport["clubSports"]!["football"]!;
        Assert.Equal("participations per resident", (string)football["unit"]!);
        Assert.Equal(13.26434842, (double)football["value"]!);
        var ages = sweden["compare"]!["rows"]![1]!["readings"]!;
        Assert.Equal(40.74799277, (double)ages[0]!["value"]!);
        Assert.Equal(16.57123544, (double)ages[1]!["value"]!);
    }

    [Fact]
    public async Task NaturalLossIsOnePartOfTotalTimberLoss()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("TimberFlows"));
        Assert.Null(response["errors"]);
        var flows = response["data"]!["sweden"]!["forestry"]!["timberBalance"]!;
        Assert.Equal("million m³sk", (string)flows["growth"]!["unit"]!);
        Assert.Equal(122.4, (double)flows["growth"]!["value"]!);
        Assert.Equal(94.9, (double)flows["loss"]!["value"]!);
        Assert.Equal(13.2, (double)flows["natural"]!["value"]!);
    }

    [Fact]
    public async Task WithdrawalsUseAidRecipientsInTheSameSchoolYear()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("StudentAbsence"));
        Assert.Null(response["errors"]);
        var aid = response["data"]!["sweden"]!["studentFinance"]!["absenceWithdrawals"]!;
        Assert.Equal(363400, (int)aid["recipients"]!["value"]!);
        Assert.Equal(39127, (int)aid["withdrawn"]!["value"]!);
        Assert.Equal(10.8, (double)aid["share"]!["value"]!);
    }

    [Fact]
    public async Task IndoorHeatComparisonsLeaveGapsBetweenSurveyWaves()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("IndoorHeat"));
        Assert.Null(response["errors"]);
        var sweden = response["data"]!["sweden"]!;
        var heat = sweden["environmentalHealth"]!["summerHeat"]!;
        Assert.Equal(30.9, (double)heat["nearGreenery"]!["value"]!);
        Assert.Equal(38.4, (double)heat["withoutGreenery"]!["value"]!);
        var rows = sweden["compare"]!["rows"]!;
        Assert.Equal("NO_OBSERVATION", (string)rows[0]!["readings"]![0]!["status"]!);
        Assert.Equal(38.4, (double)rows[1]!["readings"]![1]!["value"]!);
    }
}
