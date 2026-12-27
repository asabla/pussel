using Microsoft.AspNetCore.TestHost;
using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task AnnualComparisonsRespectSurveyGapsAndSamplingCoverage()
    {
        await using var app = Graph.Build([], store, b => b.UseTestServer());
        await app.StartAsync();
        var client = app.GetTestClient();

        var starter = await Send(client, Example("Fjord"));
        Assert.Null(starter["errors"]);

        var comparison = await Send(client, Example("CompareFjord"));
        Assert.Null(comparison["errors"]);

        var years = comparison["data"]!["sweden"]!["compare"]!["commonYears"]!.AsArray();
        Assert.Equal(new[] { 2022, 2023, 2024 }, years.Select(y => (int)y!).ToArray());

        var result = await Send(client, """
            { funding:discover(search:"forskningsbidrag"){edges{node{path concept{key}}}}
              poverty:discover(search:"barnfattigdom"){edges{node{path}}}
              invoices:discover(search:"e-faktura"){edges{node{path}}}
              sweden {
                publicAdministration {
                  gap:purchasing(year:2023){respondents{value}}
                  purchasing(year:2025){respondents{value} electronicOrders{value}}
                }
                researchFunding { decisions(year:2025){approved{value} declined{value} approvalRate{value}} }
                energy { prices(year:2025){northCoverage{value unit}} }
              } }
            """);
        Assert.Null(result["errors"]);

        var data = result["data"]!;
        Assert.Contains("grantSelection", data["funding"]!.ToString());
        Assert.Contains("sweden.childhood.childIncomeByFamily", data["poverty"]!.ToString());
        Assert.Contains("sweden.publicAdministration.electronicPurchasing", data["invoices"]!.ToString());

        var sweden = data["sweden"]!;
        var agencies = sweden["publicAdministration"]!;
        Assert.Null(agencies["gap"]!["respondents"]!["value"]);
        Assert.Equal(154, (int)agencies["purchasing"]!["respondents"]!["value"]!);
        Assert.Equal(1175605, (int)agencies["purchasing"]!["electronicOrders"]!["value"]!);

        var funding = sweden["researchFunding"]!["decisions"]!;
        Assert.Equal(418, (int)funding["approved"]!["value"]!);
        Assert.Equal(2371, (int)funding["declined"]!["value"]!);
        Assert.Equal(100d * 418 / 2789, (double)funding["approvalRate"]!["value"]!, 6);

        var coverage = sweden["energy"]!["prices"]!["northCoverage"]!;
        Assert.Equal("%", (string)coverage["unit"]!);
        Assert.Equal(96.461187, (double)coverage["value"]!);
    }
}
