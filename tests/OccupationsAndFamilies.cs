using Microsoft.AspNetCore.TestHost;
using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task SwedishSkillsSearchFindsTheOccupationProfileAlongsideNationalPay()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("OccupationPay"));
        Assert.Null(response["errors"]);
        var data = response["data"]!;
        Assert.Contains(data["discover"]!["edges"]!.AsArray(), match =>
            (string)match!["node"]!["path"]! == "sweden.work.occupationLinks"
            && (string)match["node"]!["concept"]!["key"]! == "occupationProfiles");

        var work = data["sweden"]!["work"]!;
        var skills = work["developerProfile"]!["skills"]!;
        Assert.Equal(407, (int)skills["value"]!);
        Assert.Equal("Arbetsförmedlingen", (string)skills["source"]!["publisher"]!);
        var salary = work["occupationPay"]!["monthly"]!;
        Assert.Equal(55500, (int)salary["value"]!);
        Assert.Equal("SEK/month", (string)salary["unit"]!);
        Assert.Equal("Medlingsinstitutet", (string)salary["source"]!["publisher"]!);
        Assert.Equal(65, (int)work["matching"]!["full"]!["value"]!);
    }

    [Fact]
    public async Task OccupationComparisonKeepsClassificationLinksOutOfEarlierSalaryYears()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("CompareOccupations"));
        Assert.Null(response["errors"]);
        var sweden = response["data"]!["sweden"]!;
        Assert.Equal(400, (int)sweden["work"]!["occupationLinks"]!["classifications"]!["totalCount"]!);
        var comparison = sweden["compare"]!;
        Assert.Empty(comparison["commonYears"]!.AsArray());
        var rows = comparison["rows"]!.AsArray();
        Assert.Equal(37600, (int)rows[2]!["readings"]![0]!["value"]!);
        Assert.Null(rows[2]!["readings"]![2]!["value"]);
        Assert.Null(rows[3]!["readings"]![0]!["value"]);
        Assert.Equal(30, (int)rows[3]!["readings"]![2]!["value"]!);
    }

    [Fact]
    public async Task SchoolTravelRetainsConfidenceLimitsForTheSameAgeAndWave()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("ChildEnvironment"));
        Assert.Null(response["errors"]);
        var data = response["data"]!;
        Assert.Contains(data["discover"]!["edges"]!.AsArray(), match =>
            (string)match!["node"]!["concept"]!["key"]! == "childMobility");
        var sweden = data["sweden"]!;
        var travel = sweden["environmentalHealth"]!["schoolTravel"]!;
        Assert.Equal(25.1, (double)travel["active"]!["value"]!);

        var comparison = sweden["compare"]!;
        Assert.Equal(new[] { 2011, 2019 }, comparison["commonYears"]!.AsArray().Select(year => (int)year!));
        var rows = comparison["rows"]!.AsArray();
        Assert.Null(rows[1]!["readings"]![0]!["value"]);
        Assert.Equal(24.3, (double)rows[8]!["readings"]![1]!["value"]!);
        Assert.Equal(25.9, (double)rows[8]!["readings"]![2]!["value"]!);
    }

    [Fact]
    public async Task AcademicFundingUsesThePublishedTotalWhenStudyLocationsOverlap()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("AcademicFunding"));
        Assert.Null(response["errors"]);
        var finance = response["data"]!["sweden"]!["studentFinance"]!;
        var funding = finance["academicFunding"]!;
        Assert.Equal(477117, (int)funding["recipients"]!["value"]!);
        Assert.Equal(462557, (int)funding["domestic"]!["value"]!);
        Assert.Equal(22327, (int)funding["abroad"]!["value"]!);
        Assert.Equal(44607.6, (double)funding["paid"]!["value"]!);
        Assert.Equal("SEK million", (string)funding["paid"]!["unit"]!);
        Assert.Equal(13150, (int)finance["academicRetraining"]!["recipients"]!["value"]!);
    }

    [Fact]
    public async Task FamilyFactsPreserveDisclosureAdjustedCountsAndMortalityDenominators()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("FamiliesAndWork"));
        Assert.Null(response["errors"]);
        var sweden = response["data"]!["sweden"]!;
        var demography = sweden["demography"]!;
        var adoptions = demography["adoptions"]!;
        Assert.Equal(785, (int)adoptions["all"]!["value"]!);
        Assert.Equal(312, (int)adoptions["children"]!["value"]!);
        Assert.Equal(472, (int)adoptions["adults"]!["value"]!);
        Assert.Equal("per 1,000 live births", (string)demography["mortality"]!["infants"]!["unit"]!);
        Assert.Equal(27.5, (double)sweden["work"]!["familyHours"]!["women"]!["value"]!);
    }

    [Fact]
    public async Task AircraftRegistrationCountsApplyOnlyAtRetrieval()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("AircraftRegister"));
        Assert.Null(response["errors"]);
        var transport = response["data"]!["sweden"]!["transport"]!;
        Assert.Equal(2876, (int)transport["registrations"]!["listed"]!["value"]!);
        Assert.Equal(5002, (int)transport["registrations"]!["removed"]!["value"]!);
        Assert.Equal("NO_OBSERVATION", (string)transport["previous"]!["listed"]!["status"]!);
    }
}
