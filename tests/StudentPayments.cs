using Microsoft.AspNetCore.TestHost;
using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task AnnualLoanChargesAreDistinctFromAllReceiptsAndWriteOffs()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("StudentPayments"));
        Assert.Null(response["errors"]);
        var sweden = response["data"]!["sweden"]!;
        var payments = sweden["studentDebt"]!["collection"]!;
        Assert.Equal(17319.4, (double)payments["receipts"]!["value"]!);
        Assert.Equal(15973, (int)payments["charged"]!["value"]!);
        Assert.Equal(14765.5, (double)payments["paid"]!["value"]!);
        Assert.Equal(92.4, (double)payments["share"]!["value"]!);
        Assert.Equal("%", (string)payments["share"]!["unit"]!);
        Assert.Equal(711.4, (double)payments["writtenOff"]!["value"]!);
        Assert.Equal("SEK million", (string)payments["writtenOff"]!["unit"]!);

        var courses = sweden["adultEducation"]!["vocationalCourses"]!;
        Assert.Equal(36259, (int)courses["applicants"]!["value"]!);
        Assert.Equal(27031, (int)courses["eligible"]!["value"]!);
        Assert.Equal(25733, (int)courses["starts"]!["value"]!);
    }

    [Fact]
    public async Task WorkSurveyUncertaintyAndIncomeUseDifferentUnits()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("WorkAndIncome"));
        Assert.Null(response["errors"]);
        var sweden = response["data"]!["sweden"]!;
        var problems = sweden["work"]!["healthProblems"]!;
        Assert.Equal(25, (int)problems["share"]!["value"]!);
        Assert.Equal("%", (string)problems["share"]!["unit"]!);
        Assert.Equal(1, (int)problems["uncertainty"]!["value"]!);
        Assert.Equal("percentage points", (string)problems["uncertainty"]!["unit"]!);

        var income = sweden["householdEconomy"]!["personalIncomes"]!;
        Assert.Equal(311, (int)income["median"]!["value"]!);
        Assert.Equal("SEK thousand", (string)income["median"]!["unit"]!);
    }
}
