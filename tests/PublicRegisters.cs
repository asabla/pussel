using Microsoft.AspNetCore.TestHost;
using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task FrameworkSearchDistinguishesAgreementsFromSupplierOrganisations()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("PublicProcurement"));
        Assert.Null(response["errors"]);
        var data = response["data"]!;
        Assert.Contains(data["discover"]!["edges"]!.AsArray(), hit =>
            (string)hit!["node"]!["concept"]!["key"]! == "frameworkAgreements");

        var sweden = data["sweden"]!;
        var administration = sweden["publicAdministration"]!;
        var coverage = administration["procurementCoverage"]!;
        Assert.Equal(2344, (int)coverage["agreements"]!["value"]!);
        Assert.Equal(789, (int)coverage["suppliers"]!["value"]!);
        Assert.Equal("CC0 1.0", (string)coverage["agreements"]!["source"]!["licence"]!);
        Assert.Equal("NO_OBSERVATION", (string)administration["previous"]!["agreements"]!["status"]!);

        var counts = sweden["compare"]!["rows"]![0]!["readings"]!.AsArray();
        Assert.Equal([2344, 1337, 327], counts.Select(row => (int)row!["value"]!).ToArray());
    }

    [Fact]
    public async Task EmptyQualificationLevelDiffersFromAnUnobservedYear()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("QualificationLevels"));
        Assert.Null(response["errors"]);
        var data = response["data"]!;
        Assert.Contains(data["discover"]!["edges"]!.AsArray(), hit =>
            (string)hit!["node"]!["concept"]!["key"]! == "qualificationFramework");

        var sweden = data["sweden"]!;
        var status = sweden["adultEducation"]!["qualificationStatus"]!;
        Assert.Equal(2265, (int)status["active"]!["value"]!);
        Assert.Equal(2426, (int)status["expired"]!["value"]!);
        Assert.Equal("CC BY 4.0", (string)status["active"]!["source"]!["licence"]!);

        var rows = sweden["compare"]!["rows"]!;
        Assert.Equal("NO_OBSERVATION", (string)rows[0]!["readings"]![2]!["status"]!);
        var counts = rows[1]!["readings"]!;
        Assert.Equal(1936, (int)counts[1]!["value"]!);
        Assert.Equal("AVAILABLE", (string)counts[2]!["status"]!);
        Assert.Equal(0, (int)counts[2]!["value"]!);
    }

    [Fact]
    public async Task OccupationsWithTheSameSourceTranslationKeepDistinctSalarySeries()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("GovernmentPay"));
        Assert.Null(response["errors"]);
        var sweden = response["data"]!["sweden"]!;
        var salaries = sweden["work"]!["governmentPay"]!;
        Assert.Equal(43300, (int)salaries["central"]!["value"]!);
        Assert.Equal(41200, (int)salaries["regional"]!["value"]!);
        Assert.Equal(35700, (int)salaries["local"]!["value"]!);

        var occupations = sweden["compare"]!["rows"]![2]!["readings"]!;
        Assert.Equal(50300, (int)occupations[0]!["value"]!);
        Assert.Equal(44800, (int)occupations[1]!["value"]!);
    }

    [Fact]
    public async Task SettlementSurveysKeepGapsWhenComparedWithAnnualHouseholdCounts()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("SettlementPatterns"));
        Assert.Null(response["errors"]);
        var sweden = response["data"]!["sweden"]!;
        var green = sweden["landUse"]!["greenSpace"]!;
        Assert.Equal(267372, (int)green["accessible"]!["value"]!);
        Assert.Equal(428370, (int)green["total"]!["value"]!);

        var comparison = sweden["compare"]!;
        var years = comparison["commonYears"]!.AsArray();
        Assert.Equal([2023, 2025], years.Select(year => (int)year!).ToArray());
        var latest = comparison["rows"]![2]!["readings"]!;
        Assert.Equal(9016604, (int)latest[0]!["value"]!);
        Assert.Equal(5002559, (int)latest[1]!["value"]!);
        Assert.Equal(88, (int)latest[2]!["value"]!);
    }
}
