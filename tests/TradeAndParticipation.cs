using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task PartnerExportsUseTheSameScaleAsTotalExports()
    {
        var sweden = await QueryWithDiscovery("TradeAndProduction", "merchandise");
        var food = sweden["commerce"]!["foodTrade"]!;
        Assert.Equal(194715553, (int)food["imports"]!["value"]!);
        Assert.Equal(122800451, (int)food["exports"]!["value"]!);
        Assert.Equal("thousand SEK", (string)food["exports"]!["unit"]!);
        var partner = Assert.Single(sweden["norway"]!["edges"]!.AsArray());
        var exports = partner!["node"]!["latest"]!;
        Assert.Equal(2025, (int)exports["year"]!);
        Assert.Equal(13410724, (int)exports["value"]!);
        Assert.Equal("thousand SEK", (string)exports["unit"]!);

        var production = sweden["economy"]!["industryProduction"]!;
        var output = (int)production["output"]!["value"]!;
        var inputs = (int)production["inputs"]!["value"]!;
        Assert.Equal(4514069, output - inputs);
        Assert.Equal(output - inputs, (int)production["valueAdded"]!["value"]!);
        var turnover = sweden["business"]!["publicCompanyTurnover"]!;
        Assert.Equal(367603, (int)turnover["state"]!["value"]!);
        Assert.Equal("million SEK", (string)turnover["state"]!["unit"]!);
    }

    [Fact]
    public async Task SurveyChangesAndMarginsHaveDifferentUnitsFromLevels()
    {
        var sweden = await QueryWithDiscovery("YouthAndRepayments", "youthParticipation");
        var youth = sweden["work"]!["youthExclusion"]!;
        Assert.Equal(60.4, (double)youth["people"]!["value"]!);
        Assert.Equal("thousand persons", (string)youth["people"]!["unit"]!);
        Assert.Equal(5, (int)youth["share"]!["value"]!);
        Assert.Equal("%", (string)youth["share"]!["unit"]!);
        Assert.Equal(-0.5, (double)youth["change"]!["value"]!);
        Assert.Equal("percentage points", (string)youth["change"]!["unit"]!);
        var match = Assert.Single(sweden["margin"]!["edges"]!.AsArray());
        var margin = match!["node"]!["latest"]!;
        Assert.Equal(0.7, (double)margin["value"]!);
        Assert.Equal("percentage points", (string)margin["unit"]!);

        var reduced = sweden["studentDebt"]!["repaymentReductions"]!;
        Assert.Equal(163901, (int)reduced["total"]!["value"]!);
        Assert.Equal(75810, (int)reduced["income"]!["value"]!);
        Assert.Equal(78397, (int)reduced["studies"]!["value"]!);
    }

    [Fact]
    public async Task PrescriptionWindowsAndInfantMortalityRetainTheirDenominators()
    {
        var sweden = await QueryWithDiscovery("HealthIntervals", "prescribing");
        var quarter = sweden["medicineSupply"]!["quarterlyDentalRates"]!;
        Assert.Equal(4.52, (double)quarter["all"]!["value"]!);
        Assert.Equal(0.28, (double)quarter["amoxicillin"]!["value"]!);
        var match = Assert.Single(sweden["december"]!["edges"]!.AsArray());
        var month = match!["node"]!["latest"]!;
        Assert.Equal(2025, (int)month["year"]!);
        Assert.Equal(0.07, (double)month["value"]!);
        Assert.Equal("prescriptions per 1,000 residents", (string)month["unit"]!);

        var infant = sweden["maternalHealth"]!["infantMortalityRates"]!;
        Assert.Equal(0.5, (double)infant["firstDay"]!["value"]!);
        Assert.Equal(1.8, (double)infant["firstYear"]!["value"]!);
        Assert.Equal("deaths per 1,000 live births", (string)infant["firstYear"]!["unit"]!);
    }

    [Fact]
    public async Task EducationSurveysAndLocalListingsExposeTheirOwnDatesAndScope()
    {
        var sweden = await QueryWithDiscovery("EducationEvidence", "languageLearners");
        var learners = Assert.Single(sweden["learners"]!["edges"]!.AsArray());
        var estimate = learners!["node"]!["latest"]!;
        Assert.Equal(2008, (int)estimate["year"]!);
        Assert.Equal(9471, (int)estimate["value"]!);
        var school = Assert.Single(sweden["school"]!["edges"]!.AsArray());
        var enjoyment = school!["node"]!["latest"]!;
        Assert.Equal(2022, (int)enjoyment["year"]!);
        Assert.Equal(29, (int)enjoyment["value"]!);
        Assert.Equal("%", (string)enjoyment["unit"]!);

        var site = Assert.Single(sweden["sites"]!["edges"]!.AsArray())!["node"]!;
        Assert.Equal("Tjörns kommun", (string)site["source"]!["publisher"]!);
        Assert.Equal(12, (int)site["locations"]!["totalCount"]!);
        var first = site["locations"]!["edges"]![0]!["node"]!;
        Assert.InRange((double)first["latitude"]!, 57, 59);
        Assert.InRange((double)first["longitude"]!, 11, 12);
    }
}
