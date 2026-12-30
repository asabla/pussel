using System.Text.Json.Nodes;
using HotChocolate;
using HotChocolate.Language;
using Microsoft.AspNetCore.TestHost;
using Pussel.Domains;
using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task CanonicalFactsWorkAcrossSubjectsAndRespectCoverage()
    {
        await using var app = Graph.Build([], store, b => b.UseTestServer());
        await app.StartAsync();
        var client = app.GetTestClient();

        var result = await Send(client, Example("Pussel"));
        Assert.Null(result["errors"]);

        var country = result["data"]!["sweden"]!;
        Assert.Equal(40419, (int)country["energy"]!["electricity"]!["production"]!["wind"]!["value"]!);
        Assert.Equal(9813.2, (double)country["transport"]!["passengerCars"]!["emissions"]!["value"]!);

        var unemployed = country["labourMarket"]!["unemployment"]!;
        Assert.Equal(23.6, (double)unemployed["rate"]!["value"]!);
        Assert.Equal(78000, (int)unemployed["persons"]!["value"]!);
        Assert.Equal("percentage points", (string)unemployed["rateMarginOfError"]!["unit"]!);

        var multiple = await Send(client, """
            { sweden {
                labourMarket {
                  invalid:unemployment(year:2024,age:{from:17,to:21}){persons{value}}
                  unemployment(year:2024){sex age{from to} rate{value}}
                }
                weather{temperatures(year:2024){stockholm{value status source{title} reason evidence{isSelected}}}}
                counties{code sweden{industry(year:2024){electricityUse{unit value}}}}
              }
            }
            """);
        Assert.Equal("INVALID_AGE_RANGE", (string)multiple["errors"]![0]!["extensions"]!["code"]!);

        var root = multiple["data"]!["sweden"]!;
        Assert.Equal(21, root["counties"]!.AsArray().Count);
        Assert.Equal(45253, (int)root["counties"]![0]!["sweden"]!["industry"]!["electricityUse"]!["value"]!);
        Assert.Equal("ALL", (string)root["labourMarket"]!["unemployment"]!["sex"]!);

        var gap = root["weather"]!["temperatures"]!["stockholm"]!;
        Assert.Equal("NO_OBSERVATION", (string)gap["status"]!);
        Assert.Null(gap["value"]);
        Assert.Null(gap["source"]);
        Assert.Null(gap["reason"]);
        Assert.Empty(gap["evidence"]!.AsArray());
        Assert.Equal(0, fake.Calls);
    }

    [Fact]
    public void DiscoveryAllowsOneMapAndBoundsRepeatedExpansion()
    {
        var discovery = National.Current.Value.Discovery;
        var budget = new NationalBudget();
        budget.Traverse(discovery.Topics);
        foreach (var concept in discovery.Concepts(null, null))
        {
            budget.Traverse(concept.Measures);
            budget.Traverse(concept.Related);
        }

        budget.Traverse(new int[100]);
        var failure = Assert.Throws<GraphQLException>(() => budget.Traverse(discovery.Topics));
        Assert.Equal("PAGE_BUDGET_EXCEEDED", Assert.Single(failure.Errors).Code);
    }

    [Fact]
    public async Task DiscoveryFollowsEveryShortcutAndCanonicalRelationship()
    {
        await using var app = Graph.Build([], store, b => b.UseTestServer());
        await app.StartAsync();
        var client = app.GetTestClient();

        var discovery = National.Current.Value.Discovery;
        var response = await Send(client, Example("Concepts"));
        Assert.Null(response["errors"]);

        var edges = response["data"]!["discover"]!["edges"]!.AsArray();
        Assert.Equal("transportEmissions", (string)edges.Single()!["node"]!["concept"]!["key"]!);

        var cross = await Send(client, """
          {discover(topic:"transport",search:"renewable"){edges{node{series{edges{node{path}}}}}}
           sweden{concepts{key paths related{key} measures{path}}}
           portal(hasData:true,first:5){edges{node{concepts{key}}}}}
          """);
        Assert.True(cross["errors"] is null, cross["errors"]?.ToJsonString());
        Assert.Contains("sweden.transport.renewableShare", cross["data"]!["discover"]!.ToString());

        var concepts = cross["data"]!["sweden"]!["concepts"]!.AsArray();
        Assert.Equal(453, concepts.Count);
        Assert.Equal(3475, concepts.SelectMany(c => c!["measures"]!.AsArray()).Select(m => (string)m!["path"]!).Distinct().Count());
        Assert.All(cross["data"]!["portal"]!["edges"]!.AsArray(), e => Assert.NotEmpty(e!["node"]!["concepts"]!.AsArray()));

        var sdl = Utf8GraphQLParser.Parse(await client.GetStringAsync("/graphql?sdl"));
        var types = sdl.Definitions.OfType<ObjectTypeDefinitionNode>().ToDictionary(t => t.Name.Value);
        foreach (var c in discovery.Concepts(null, null))
        {
            Assert.NotEmpty(c.Related);
            Assert.NotEmpty(c.Paths);
            foreach (var other in c.Related)
            {
                Assert.Contains(other.Related, x => x.Key == c.Key);
            }

            foreach (var path in c.Paths)
            {
                var parent = "Query";
                foreach (var field in path.Split('.'))
                {
                    var def = types[parent].Fields.Single(f => f.Name.Value == field);
                    Assert.DoesNotContain(def.Directives, d => d.Name.Value == "deprecated");
                    parent = def.Type.ToString().Trim('!', '[', ']');
                }
            }
        }

        foreach (var area in discovery.Areas)
        {
            var groups = SubjectMeasures(discovery, area.Subject.Field);
            foreach (var h in area.Headlines.Values)
            {
                Assert.Contains(groups, e => e.Node.Items.Contains(h));
            }
        }
    }

    private static List<MeasureEdge> SubjectMeasures(Discovery discovery, string subject)
    {
        var edges = new List<MeasureEdge>();
        var page = discovery.Find(null, subject, 100, null);
        edges.AddRange(page.Edges);
        while (page.PageInfo.HasNextPage)
        {
            var cursor = page.PageInfo.EndCursor;
            Assert.NotNull(cursor);
            page = discovery.Find(null, subject, 100, cursor);
            Assert.NotEqual(cursor, page.PageInfo.EndCursor);
            edges.AddRange(page.Edges);
        }

        Assert.Equal(page.TotalCount, edges.Count);
        return edges;
    }

    [Fact]
    public void CanonicalOwnersExposeEverySeriesRegardlessOfTheOriginalQueryPath()
    {
        var discovery = National.Current.Value.Discovery;
        foreach (var subject in discovery.Topics)
        {
            var visible = SubjectMeasures(discovery, subject.Field).ToDictionary(edge => edge.Node.Path);
            var owned = discovery.Concepts(null, null).Where(concept => concept.Owner == subject);
            foreach (var measure in owned.SelectMany(concept => concept.Measures))
            {
                Assert.Equal(measure.Items.Length, visible[measure.Path].Node.Items.Length);
            }
        }
    }

    [Fact]
    public async Task DefaultIntrospectionHidesLegacyRoutesAndLargeClassifications()
    {
        await using var app = Graph.Build([], store, b => b.UseTestServer());
        await app.StartAsync();
        var client = app.GetTestClient();

        var data = await Send(client, """
            {root:__type(name:"Query"){fields{name} all:fields(includeDeprecated:true){name isDeprecated deprecationReason}}
             occupation:__type(name:"RelativePayFilter"){inputFields{name}}
             records:__type(name:"PortalRecord"){fields{name}}}
            """);
        Assert.Null(data["errors"]);

        var root = data["data"]!["root"]!;
        foreach (var field in new[] { "indicators", "compare" })
        {
            Assert.DoesNotContain(root["fields"]!.AsArray(), f => (string)f!["name"]! == field);
            var old = root["all"]!.AsArray().Single(f => (string)f!["name"]! == field)!;
            Assert.True((bool)old["isDeprecated"]!);
            Assert.Contains("sweden.", (string)old["deprecationReason"]!);
        }

        Assert.DoesNotContain("sourceIds", data["data"]!["records"]!.ToString());

        var names = data["data"]!["occupation"]!["inputFields"]!.AsArray().Select(f => (string)f!["name"]!);
        Assert.Contains("occupationLabel", names);
        Assert.DoesNotContain("occupation", names);

        var parsed = Utf8GraphQLParser.Parse(await client.GetStringAsync("/graphql?sdl"));
        var large = parsed.Definitions.OfType<EnumTypeDefinitionNode>().Where(e => e.Values.Count > 12 && e.Name.Value.EndsWith("Choice")).Select(e => e.Name.Value).ToHashSet();
        foreach (var input in parsed.Definitions.OfType<InputObjectTypeDefinitionNode>())
        {
            foreach (var field in input.Fields.Where(f => large.Contains(f.Type.ToString())))
            {
                Assert.Contains(field.Directives, d => d.Name.Value == "deprecated");
                Assert.Contains(input.Fields, f => f.Name.Value == field.Name.Value + "Label" && f.Type.ToString() == "String");
            }
        }

        var occupation = await Send(client, Example("Occupation"));
        Assert.Null(occupation["errors"]);
        Assert.Contains("occupationLabel", occupation.ToString());

        var mismatch = await Send(client, """
            {sweden{findSeries(selection:{work:{relativePay:{occupationLabel:"invented"}}}){totalCount}}}
            """);
        Assert.Contains("INVALID_FILTER", mismatch.ToString());
    }

    [Fact]
    public async Task SectorTotalsUseOneDecisionAcrossPaths()
    {
        await using var app = Graph.Build([], store, b => b.UseTestServer());
        await app.StartAsync();
        var client = app.GetTestClient();

        var data = await Send(client, Example("Evidence"));
        Assert.Null(data["errors"]);

        var fact = data["data"]!["sweden"]!["climate"]!["emissions"]!["domesticTransport"]!;
        Assert.Equal("SINGLE_SOURCE", (string)fact["reason"]!);
        Assert.Equal(17008.2, (double)fact["value"]!);

        var evidence = Assert.Single(fact["evidence"]!.AsArray())!;
        Assert.True((bool)evidence["isSelected"]!);
        Assert.Single(evidence["observation"]!["mirrors"]!.AsArray());

        var viaTransport = await Send(client, """
           {sweden{transport{domesticEmissions{fact(year:2025){value reason}} mobility(year:2025){domesticEmissions{value reason}}}}}
           """);
        Assert.Null(viaTransport["errors"]);

        var t = viaTransport["data"]!["sweden"]!["transport"]!;
        Assert.Equal(t["domesticEmissions"]!["fact"]!.ToString(), t["mobility"]!["domesticEmissions"]!.ToString());
        Assert.Equal((double)fact["value"]!, (double)t["domesticEmissions"]!["fact"]!["value"]!);
    }

    [Fact]
    public void MirrorsSharePreferenceWithoutCountingAsIndependentEvidence()
    {
        var original = new StatisticalSource("Publisher", "Title", "Method", "Terms", new(2025, 1, 1), null, []);
        var mirror = original with
        {
            Publisher = "Redistributor"
        };
        var observation = new FactObservation(5, null, null, null, "2025", original, []);
        var primary = new FactCandidate("original", observation);
        var copy = new FactCandidate("original", observation with
        {
            Source = mirror
        }, Preferred: true);
        var other = new FactCandidate("other", observation with
        {
            Value = 6
        });

        var result = FactDecision.Select([primary, copy, copy, other]);

        Assert.Equal("PREFERRED_SOURCE", result.Reason);
        Assert.Equal(2, result.Evidence.Length);
        Assert.Same(original, result.Selected!.Source);
        Assert.Same(mirror, Assert.Single(result.Selected.Mirrors));
    }

    [Fact]
    public void AnnualEvidenceFiltersBeforeChoosingAndNeverInventsAgreement()
    {
        var source = new StatisticalSource("Publisher", "Title", "Method", "Terms", new(2025, 1, 1), null, []);
        FactCandidate Row(string origin, double n, string version = "2025") => new(origin, new(n, null, null, null, version, source, []));
        var zero = Row("original", 0);
        var other = Row("independent", 5);
        var decision = FactDecision.Select([zero, Row("original", 8, "2024"), other with { Permitted = false }, other with { Forecast = true }, other with { Derived = true }]);
        Assert.Equal(0, decision.Selected!.Value);
        Assert.Single(decision.Evidence);

        var conflict = FactDecision.Select([zero, other]);
        Assert.Equal("CONFLICT", conflict.Status);
        Assert.Null(conflict.Selected);
        Assert.Null(conflict.Reason);
        Assert.Equal(2, conflict.Evidence.Length);
        Assert.Equal("AGREEMENT", FactDecision.Select([zero, Row("second", 0)]).Reason);
        Assert.Equal("PREFERRED_SOURCE", FactDecision.Select([zero with { Preferred = true }, other]).Reason);
        Assert.Empty(FactDecision.Select([other with { Permitted = false }]).Evidence);
    }
}
