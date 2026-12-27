using Microsoft.AspNetCore.TestHost;
using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task AnnualServicesUseNationalTotalsAndRespectAvailability()
    {
        await using var app = Graph.Build([], store, b => b.UseTestServer());
        await app.StartAsync();
        var client = app.GetTestClient();

        var response = await Send(client, Example("Services"));
        Assert.Null(response["errors"]);

        var country = response["data"]!["sweden"]!;
        Assert.Equal(87.3, (double)country["education"]!["schoolResults"]!["gradeNineMath"]!["value"]!);
        Assert.Equal(5.0131405, (double)country["culture"]!["libraries"]!["loansPerResident"]!["value"]!);
        Assert.Equal(6541206, (int)country["familySupport"]!["leave"]!["sickChildDays"]!["value"]!);
        Assert.Equal(613953, (int)country["incomeSupport"]!["sickness"]!["recipients"]!["value"]!);
        Assert.Equal(4265238, (int)country["health"]!["dentalCare"]!["supportRecipients"]!["value"]!);
        Assert.Equal(117.903807701779, (double)country["energy"]!["grid"]!["interruptionMinutes"]!["value"]!);
        Assert.Equal(14.3, (double)country["nature"]!["protection"]!["protectedLandShare"]!["value"]!);

        var comparison = await Send(client, Example("CompareServices"));
        Assert.Null(comparison["errors"]);

        var table = comparison["data"]!["sweden"]!["compare"]!;
        Assert.Equal(Enumerable.Range(2019, 7), table["commonYears"]!.AsArray().Select(n => (int)n!));
        Assert.Equal(4, table["columns"]!.AsArray().Select(c => (string)c!["series"]!["source"]!["publisher"]!).Distinct().Count());

        var extra = await Send(client, """
            {sweden{
              water{connections(year:2024){publicWater{value} publicSewer{value}}}
              health{services(year:2025){availableBeds{value status}}}
            }}
            """);
        Assert.Null(extra["errors"]);

        var root = extra["data"]!["sweden"]!;
        Assert.Equal(9412182, (int)root["water"]!["connections"]!["publicWater"]!["value"]!);
        Assert.Equal(9347638, (int)root["water"]!["connections"]!["publicSewer"]!["value"]!);

        var gap = root["health"]!["services"]!["availableBeds"]!;
        Assert.Null(gap["value"]);
        Assert.Equal("NO_OBSERVATION", (string)gap["status"]!);
        Assert.Equal(0, fake.Calls);
    }

    [Fact]
    public async Task SchoolResultsGroupPublicationsByMeaning()
    {
        await using var app = Graph.Build([], store, b => b.UseTestServer());
        await app.StartAsync();
        var result = await Send(app.GetTestClient(), """
            { discover(search:"matematik"){edges{node{path seriesCount concept{key}}}}
              sweden{
                education{subjectPassRates{seriesCount}}
                findSeries(selection:{education:{subjectPassRates:{
                    grade:"9",subject:"Mathematics",sector:"Independent",sex:"Women"
                }}}){totalCount edges{node{latest{year value}}}}
              }
            }
            """);
        Assert.Null(result["errors"]);

        var data = result["data"]!;
        var groups = data["discover"]!["edges"]!.AsArray()
            .Select(e => e!["node"]!).ToDictionary(n => (string)n["path"]!);
        foreach (var field in new[] { "subjectGrades", "nationalTestScores" })
        {
            var marks = groups["sweden.education." + field];
            Assert.Equal("gradeOutcomes", (string)marks["concept"]!["key"]!);
            Assert.Equal(18, (int)marks["seriesCount"]!);
        }

        var group = groups["sweden.education.subjectPassRates"];
        Assert.Equal("sweden.education.subjectPassRates", (string)group["path"]!);
        Assert.Equal("schoolPerformance", (string)group["concept"]!["key"]!);
        Assert.Equal(18, (int)group["seriesCount"]!);
        Assert.Equal(342, (int)data["sweden"]!["education"]!["subjectPassRates"]!["seriesCount"]!);

        var selection = data["sweden"]!["findSeries"]!;
        Assert.Equal(1, (int)selection["totalCount"]!);
        Assert.Equal(91.7, (double)selection["edges"]![0]!["node"]!["latest"]!["value"]!);
        Assert.Equal(0, fake.Calls);
    }
}
