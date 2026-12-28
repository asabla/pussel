using Microsoft.AspNetCore.TestHost;
using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task RentExpensesKeepSurveyMarginsAndIncomeScalesSeparate()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("HouseholdResources"));
        Assert.Null(response["errors"]);
        var housing = response["data"]!["sweden"]!["housing"]!;
        Assert.Equal(5002559, (int)housing["occupancy"]!["households"]!["value"]!);
        Assert.Equal(94430, (int)housing["expenseItems"]!["rent"]!["value"]!);
        Assert.Equal(2034, (int)housing["expenseItems"]!["rentMargin"]!["value"]!);
        Assert.Equal("SEK", (string)housing["expenseItems"]!["rentMargin"]!["unit"]!);
        Assert.Equal("SEK thousand", (string)housing["incomeAfterHousing"]!["residual"]!["unit"]!);
        Assert.Equal(85, (int)response["data"]!["sweden"]!["childhood"]!["parentsAtWork"]!["mother"]!["value"]!);
    }

    [Fact]
    public async Task CareerTransitionRecipientsAreDistinctFromAmountsPaid()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("StudentSupport"));
        Assert.Null(response["errors"]);
        var study = response["data"]!["sweden"]!["studentFinance"]!;
        Assert.Equal(20920, (int)study["retraining"]!["students"]!["value"]!);
        Assert.Equal(2252.5, (double)study["retraining"]!["paid"]!["value"]!);
        Assert.Equal("SEK million", (string)study["retraining"]!["paid"]!["unit"]!);
        Assert.Equal(25430, (int)study["studyAbroad"]!["students"]!["value"]!);
    }

    [Fact]
    public async Task NotificationsDistinguishCasesFromPopulationRates()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("InfectionReports"));
        Assert.Null(response["errors"]);
        var reporting = response["data"]!["sweden"]!["health"]!["notifications"]!;
        Assert.Equal(1431, (int)reporting["salmonella"]!["value"]!);
        Assert.Equal("cases", (string)reporting["salmonella"]!["unit"]!);
        Assert.Equal(13.5, (double)reporting["rate"]!["value"]!);
        Assert.Equal("cases per 100,000 residents", (string)reporting["rate"]!["unit"]!);
    }

    [Fact]
    public async Task BusinessTechnologyRetainsEmployeeAndEnterprisePopulations()
    {
        await using var app = Graph.Build([], store, builder => builder.UseTestServer());
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await Send(client, Example("EnterpriseTechnology"));
        Assert.Null(response["errors"]);
        var sweden = response["data"]!["sweden"]!;
        Assert.Equal(23083, (int)sweden["work"]!["workforce"]!["women"]!["value"]!);
        var access = sweden["digital"]!["internetUse"]!;
        Assert.Equal(90, (int)access["adequate"]!["value"]!);
        Assert.Equal("percentage points", (string)access["margin"]!["unit"]!);
        Assert.Equal(14, (int)sweden["commerce"]!["invoiceCurrencies"]!["exports"]!["value"]!);
    }
}
