using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task AnnualDischargeRequiresAnApprovedReadingForEveryDay()
    {
        var sweden = await QueryWithDiscovery("RiverFlow", "streamflow");
        var flow = sweden["water"]!["morrumFlow"]!;
        Assert.Equal("m³/s", (string)flow["mean"]!["unit"]!);
        Assert.Equal("CC BY 4.0", (string)flow["mean"]!["source"]!["licence"]!);
        Assert.Equal(5.7, (double)flow["low"]!["value"]!);
        Assert.Equal(38.1, (double)flow["high"]!["value"]!);

        var rows = sweden["compare"]!["rows"]!;
        Assert.Equal(27.670137, (double)rows[0]!["readings"]![0]!["value"]!, 6);
        Assert.Equal(13.578384, (double)rows[1]!["readings"]![0]!["value"]!, 6);
        Assert.Equal("AVAILABLE", (string)rows[0]!["readings"]![2]!["status"]!);
        Assert.Equal("NO_OBSERVATION", (string)rows[1]!["readings"]![2]!["status"]!);
    }

    [Fact]
    public async Task DairyMarginsAndEstimatesUseTheSameFarmClass()
    {
        var sweden = await QueryWithDiscovery("DairyFarms", "farmAccounts");
        var herd = sweden["agriculture"]!["dairyHerd"]!;
        Assert.Equal(170, (int)herd["cows"]!["value"]!);
        Assert.Equal(27, (int)herd["margin"]!["value"]!);
        Assert.Equal("animals per farm", (string)herd["margin"]!["unit"]!);

        var accounts = sweden["agriculture"]!["dairyFinances"]!;
        Assert.Equal(10002690, (int)accounts["revenue"]!["value"]!);
        Assert.Equal(6210436, (int)accounts["costs"]!["value"]!);
        Assert.Equal("SEK per farm", (string)accounts["debt"]!["unit"]!);
    }

    [Fact]
    public async Task ManagementSharesKeepSectorDenominatorsSeparate()
    {
        var sweden = await QueryWithDiscovery("ManagementShares", "corporateLeadership");
        var leaders = sweden["leadership"]!;
        Assert.Equal(94800, (int)leaders["privateManagement"]!["women"]!["value"]!);
        Assert.Equal(50180, (int)leaders["publicManagement"]!["women"]!["value"]!);

        var latest = sweden["compare"]!["rows"]!.AsArray().Last()!;
        Assert.Equal(2025, (int)latest["year"]!);
        Assert.Equal(36, (int)latest["readings"]![0]!["value"]!);
        Assert.Equal(66, (int)latest["readings"]![1]!["value"]!);
    }

    [Fact]
    public async Task ReportedCasesCanHaveAnUnknownPlaceOfInfection()
    {
        var sweden = await QueryWithDiscovery("ReportedTbe", "notifiedInfections");
        var cases = sweden["health"]!["tbeByOrigin"]!;
        Assert.Equal(503, (int)cases["cases"]!["value"]!);
        Assert.Equal(497, (int)cases["domestic"]!["value"]!);
        Assert.Equal(4.7, (double)cases["rate"]!["value"]!);

        var previous = sweden["compare"]!["rows"]![1]!["readings"]!;
        Assert.Equal(372, (int)previous[0]!["value"]!);
        Assert.Equal(10, (int)previous[1]!["value"]!);
        Assert.Equal(2, (int)previous[2]!["value"]!);
        Assert.Equal(384, (int)previous[3]!["value"]!);
    }

    [Fact]
    public async Task StudyAbroadSeparatesExchangeStudentsFromAllRecipients()
    {
        var sweden = await QueryWithDiscovery("StudyAbroad", "studySupport");
        var study = sweden["studentFinance"]!["overseasStudy"]!;
        Assert.Equal(26273, (int)study["recipients"]!["value"]!);
        Assert.Equal(2787.3, (double)study["payments"]!["value"]!);
        Assert.Equal("SEK million", (string)study["payments"]!["unit"]!);

        var destinations = sweden["compare"]!["rows"]![2]!["readings"]!;
        Assert.Equal(380, (int)destinations[0]!["value"]!);
        Assert.Equal(806, (int)destinations[1]!["value"]!);
    }

    [Fact]
    public async Task StrokeCareIndicatorsRetainTheirOwnPercentages()
    {
        var sweden = await QueryWithDiscovery("StrokeCare", "treatmentQuality");
        var care = sweden["hospitalCare"]!["strokeInterventions"]!;
        Assert.Equal(96, (int)care["unit"]!["value"]!);
        Assert.Equal(88, (int)care["swallowing"]!["value"]!);
        Assert.Equal("%", (string)care["swallowing"]!["unit"]!);
    }
}
