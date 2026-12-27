using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using HotChocolate.Language;
using Microsoft.AspNetCore.TestHost;
using Npgsql;
using Pussel.Domains;
using Pussel.Providers;
using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot : IDisposable
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Current = DateTimeOffset.Parse("2026-12-28T10:00:00Z");
        public override DateTimeOffset GetUtcNow() => Current;
    }
    private sealed class Fake : HttpMessageHandler
    {
        public int Calls;
        public HttpStatusCode Code = HttpStatusCode.OK;
        public string Body = "<RESPONSE><RESULT><TrainAnnouncement><AdvertisedTimeAtLocation>2026-12-28T13:05:00Z</AdvertisedTimeAtLocation><Canceled>false</Canceled></TrainAnnouncement></RESULT></RESPONSE>";
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Interlocked.Increment(ref Calls);
            return Task.FromResult(new HttpResponseMessage(Code) { Content = new StringContent(Body) });
        }
    }

    private readonly Clock clock = new();
    private readonly Fake fake = new();
    private readonly string name = "pilot_" + Guid.NewGuid().ToString("N");
    private readonly NpgsqlConnection admin;
    private readonly Store store;
    private readonly Imports imports;
    private readonly string files = Path.Combine(AppContext.BaseDirectory, "Data");
    public Pilot()
    {
        var config = new NpgsqlConnectionStringBuilder
        {
            Host = "127.0.0.1",
            Port = 55432,
            Database = "pussel",
            Username = "pussel",
            Password = Environment.GetEnvironmentVariable("PUSSEL_DB_PASSWORD") ?? "pussel-local"
        };
        admin = new(config.ToString());
        admin.Open();
        using var create = new NpgsqlCommand("CREATE DATABASE " + name, admin);
        create.ExecuteNonQuery();
        config.Database = name;
        config.Pooling = false;
        store = new Store(config.ToString(), clock);
        store.Migrate();
        imports = new(store, new HttpClient(fake));
    }
    public void Dispose()
    {
        using var drop = new NpgsqlCommand("DROP DATABASE " + name, admin);
        drop.ExecuteNonQuery();
        admin.Dispose();
    }

    static async Task<JsonNode> Send(HttpClient client, string query, object? variables = null)
    {
        using var response = await client.PostAsJsonAsync("/graphql", new { query, variables });
        return JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
    }

    static string Example(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "examples", name + ".graphql"));

    [Fact]
    public async Task PublishedOperationsRunWithoutAccountsOrExternalCalls()
    {
        imports.Seed(files);
        await using var app = Graph.Build([], store, b => b.UseTestServer());
        await app.StartAsync();
        var client = app.GetTestClient();
        var json = await Send(client, Example("ComparePopulation"), new { code = "0180", from = "2024-12-31", to = "2025-12-31" });
        Assert.True(json["errors"] == null, json.ToString());
        var m = json["data"]!["municipalityByCode"]!;
        Assert.Equal(995574, (int)m["previous"]!["count"]!);
        Assert.Equal(999239, (int)m["latest"]!["count"]!);
        var evidence = await Send(client, Example("InspectPopulation"), new { id = (string)m["id"]!, on = "2025-12-31" });
        Assert.True(evidence["errors"] == null, evidence.ToString());
        var edge = evidence["data"]!["node"]!["population"]!["observations"]!["edges"]![0]!;
        Assert.True((bool)edge["isSelected"]!);
        Assert.Equal(999239, (int)edge["node"]!["count"]!);
        var dataset = await Send(client, "{node(id:\"" + edge["node"]!["source"]!["id"] + "\"){... on Dataset{uri}}}");
        Assert.Contains("TAB6776", dataset.ToString());
        var county = (string)m["profile"]!["county"]!["id"]!;
        var page = await Send(client, Example("CountyMembers"), new { id = county, on = "2025-12-31" });
        Assert.True(page["errors"] == null, page.ToString());
        var connection = page["data"]!["node"]!["municipalities"]!;
        Assert.Equal(20, connection["edges"]!.AsArray().Count);
        var cursor = (string)connection["pageInfo"]!["endCursor"]!;
        var more = await Send(client, Example("CountyMembers"), new { id = county, on = "2025-12-31", after = cursor });
        Assert.Equal(6, more["data"]!["node"]!["municipalities"]!["edges"]!.AsArray().Count);
        var invalid = await Send(client, Example("CountyMembers"), new { id = county, on = "2024-12-31", after = cursor });
        Assert.Contains("INVALID_CURSOR", invalid.ToString());
        var ages = await Send(client, """
            {municipalityByCode(code:"0180", validOn:"2026-01-01"){
              children:population(on:"2025-12-31",group:AGE_0_17){count}
              working:population(on:"2025-12-31",group:AGE_18_64){count}
              older:population(on:"2025-12-31",group:AGE_65_PLUS){count}
              missing:population(on:"2025-12-30"){status count}
              historical:population(on:"2024-12-31",group:AGE_0_17){status count method}
            }}
            """);
        var groups = ages["data"]!["municipalityByCode"]!;
        Assert.Equal(999234, new[] { "children", "working", "older" }.Sum(key => (int)groups[key]!["count"]!));
        Assert.Contains("NO_OBSERVATION", ages.ToString());
        Assert.Equal(188314, (int)groups["historical"]!["count"]!);
        Assert.Equal("SUM_OF_SINGLE_AGES", (string)groups["historical"]!["method"]!);
        Assert.Equal(0, fake.Calls);
    }

    [Fact]
    public async Task PendingAndInvalidRequestsAreIsolated()
    {
        await using var app = Graph.Build([], store, b => b.UseTestServer());
        await app.StartAsync();
        var client = app.GetTestClient();
        var result = await Send(client, Example("Stockholm"));
        Assert.Contains("DATA_PENDING", result.ToString());
        Assert.NotNull(result["data"]!["municipalityByCode"]!["id"]);
        // Publish only the geography slice to simulate staggered imports.
        Scb.Geography.Seed(imports, files);
        result = await Send(client, """
            {municipalityByCode(code:"0180",validOn:"2026-01-01"){
                profile(on:"2026-01-01"){code}
                early:population(on:"2012-12-31"){count}
            }}
            """);
        Assert.Equal("early", (string)result["errors"]![0]!["path"]![1]!);
        Assert.Contains("0180", result.ToString());
        foreach (var q in new[]{
            "{municipalities(on:\"2024-12-31\",first:101){edges{cursor}}}",
            "{municipalities(on:\"2024-12-31\",first:-1){edges{cursor}}}",
            "{municipalities(on:\"2025-02-29\"){edges{cursor}}}",
            "{municipalityByCode(code:\"٠١٨٠\",validOn:\"2025-01-01\"){id}}",
            "{municipalityByCode(code:\"180\",validOn:\"2025-01-01\"){id}}"})
            Assert.NotNull((await Send(client, q))["errors"]);
        Assert.Equal(0, fake.Calls);
    }

    // Ignore order and runtime directives. Preserve all type wrappers, defaults,
    // descriptions, enum values, argument signatures and implemented interfaces.
    static string[] Contract(string source)
    {
        var lines = new List<string>();
        foreach (var d in Utf8GraphQLParser.Parse(source).Definitions)
        {
            if (d is ObjectTypeDefinitionNode o)
                lines.AddRange(o.Interfaces.Select(i => $"{o.Name} implements {i.Name}"));
            if (d is ComplexTypeDefinitionNodeBase t)
            {
                lines.Add($"{t.Kind} {t.Name} {((d as ObjectTypeDefinitionNode)?.Description ?? (d as InterfaceTypeDefinitionNode)?.Description)?.Value}");
                foreach (var f in t.Fields)
                    lines.Add($"{t.Name}.{f.Name}({string.Join(',', f.Arguments.Select(a => a.ToString()).Order())}):{f.Type} {f.Description?.Value}");
            }
            if (d is InputObjectTypeDefinitionNode input)
                lines.AddRange(input.Fields.Select(f => $"input {input.Name}.{f.Name} {f.Type}"));
            // NamedSeries is an input. Additional named choices preserve every previous query.
            // Compare each choice independently while keeping output enums closed.
            if (d is EnumTypeDefinitionNode named && named.Name.Value == "NamedSeries")
            {
                lines.Add($"enum {named.Name} {named.Description?.Value}");
                lines.AddRange(named.Values.Select(v => $"{named.Name}.{v.Name} {v.Description?.Value}"));
            }
            else if (d is EnumTypeDefinitionNode e)
                lines.Add($"{e.Name} {e.Description?.Value} {string.Join(',', e.Values.Select(v => v.Name.Value).Order())}");
            if (d is ScalarTypeDefinitionNode s) lines.Add($"scalar {s.Name} {s.Description?.Value}");
        }
        return lines.Order().ToArray();
    }
    [Fact]
    public async Task EffectiveSchemaMatchesApprovedContract()
    {
        await using var app = Graph.Build([], store, b => b.UseTestServer());
        await app.StartAsync();
        var approved = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "schema.graphql")).ReplaceLineEndings("\n");
        var legacy = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "approved-v3.graphql")).ReplaceLineEndings("\n");
        var checksum = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(legacy));
        Assert.Equal("7d6733363f2edd5ee8833878a7875ffd02c87c5009b5aff884b456993d1a6990", Convert.ToHexStringLower(checksum));
        var extended = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "approved-extended.graphql")).ReplaceLineEndings("\n");
        Assert.Equal("1aff05ea1072c871ef207b2aaa8f11274339b58d8c7fd1623ef55aab3a83afa0",
            Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(extended))));
        var national = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "approved-national.graphql")).ReplaceLineEndings("\n");
        Assert.Equal("4c7c606f45ff0b1678d41ff381a04d5ed1542ff7b4161b6c97ba5bd8e5bfceff",
            Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(national))));
        var discovery = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "approved-discovery.graphql")).ReplaceLineEndings("\n");
        Assert.Equal("158c81df955234b3f28a291518724be79acfb41823a17f9bd0263d4cffba8504",
            Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(discovery))));
        var comparison = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "approved-comparison.graphql")).ReplaceLineEndings("\n");
        Assert.Equal("7a5d632aab842b08b880ebf0a53471ac94df7eb2661d2a856c6af146ceb7a050",
            Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(comparison))));
        var domain = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "approved-domain.graphql")).ReplaceLineEndings("\n");
        Assert.Equal("4c70512aa72a2df78f94433c362d77f57dc07ae853a03d118f8965638e505d9d",
            Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(domain))));
        var expansion = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "approved-expansion.graphql")).ReplaceLineEndings("\n");
        Assert.Equal("f1e45c9f25a02be83baa83a3fe2a670090e51185766311032cdb4145147e218b",
            Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(expansion))));
        var society = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "approved-society.graphql")).ReplaceLineEndings("\n");
        Assert.Equal("606c2df04e4fce7c3bf88f0a750e75a12f09932299d876440c48a1a0c2fb6b8d",
            Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(society))));
        var wide = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "approved-wide.graphql")).ReplaceLineEndings("\n");
        Assert.Equal("aaf46ece49ce54d0b331b108e814e63e08229ce0d3245c7cd753ebc5cad925e8",
            Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(wide))));
        var atlas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "approved-atlas.graphql")).ReplaceLineEndings("\n");
        Assert.Equal("bb6d1857825f4058790f7aca188ebdb800f91e8cb72707113ce4ad822bdfa88f",
            Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(atlas))));
        var fjord = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "approved-fjord.graphql")).ReplaceLineEndings("\n");
        Assert.Equal("0723541feec44e3804af7c758b508eba06d9b94cff7289db98ad91132b63529c",
            Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(fjord))));
        var boreal = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "approved-boreal.graphql")).ReplaceLineEndings("\n");
        Assert.Equal("c5f6ca155441526b09ab9bd4c14e88fa0dc105f8cace737bbab304009b97a7b1",
            Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(boreal))));
        Assert.Equal("9bd43fd105ee57c95f205b125a234113c018f2389d92c21164badc88d64d2c93",
            Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(approved))));
        var expected = Contract(approved);
        Assert.Empty(Contract(boreal).Except(expected));
        Assert.Empty(Contract(fjord).Except(expected));
        Assert.Empty(Contract(atlas).Except(expected));
        Assert.Empty(Contract(wide).Except(expected));
        Assert.Empty(Contract(society).Except(expected));
        Assert.Empty(Contract(expansion).Except(expected));
        Assert.Empty(Contract(domain).Except(expected));
        Assert.Empty(Contract(comparison).Except(expected));
        Assert.Empty(Contract(discovery).Except(expected));
        Assert.Empty(Contract(national).Except(expected));
        Assert.Empty(Contract(extended).Except(expected));
        Assert.Empty(Contract(legacy).Except(expected));
        var actual = Contract(await app.GetTestClient().GetStringAsync("/graphql?sdl"));
        Assert.Equal(expected, actual);
    }

    [Fact]
    public async Task RestartOutageRollbackExpiryAndSharedQuota()
    {
        imports.Seed(files);
        store.Migrate();
        imports.Seed(files);
        Assert.True(await imports.RefreshDefaults(false, default));
        Assert.Equal(0, fake.Calls);
        var before = store.Read<Totals>(Scb.Recent.Id, Scb.MaxAge)!;
        Assert.False(await imports.Refresh(Scb.Recent, true, default));
        Assert.False(await imports.Refresh(Scb.Geography, true, default));
        Assert.Equal("degraded", store.Status(Scb.Geography.Id, Scb.MaxAge).State);
        Assert.Equal(before.Retrieved, store.Read<Totals>(Scb.Recent.Id, Scb.MaxAge)!.Retrieved);
        clock.Current = clock.Current.AddDays(10);
        fake.Code = HttpStatusCode.ServiceUnavailable;
        Assert.False(await imports.RefreshDefaults(false, default));
        var place = new Geography().Lookup("0180", new(2025, 12, 31))!;
        var value = new ReadSession(store).Population(place, new(2025, 12, 31), "TOTAL");
        Assert.True(value.IsStale);
        Assert.Equal(999239, value.Count);
        clock.Current = clock.Current.AddDays(366);
        imports.Seed(files);
        Assert.Null(store.Read<Totals>(Scb.Recent.Id, Scb.MaxAge));
        Assert.Throws<HotChocolate.GraphQLException>(() => new ReadSession(store).Population(place, new(2025, 12, 31), "TOTAL"));
        var slots = await Task.WhenAll(Enumerable.Range(0, 30).Select(_ => Task.Run(store.ReservePxCall)));
        Assert.Equal(20, slots.Count(v => v));
        clock.Current = clock.Current.AddSeconds(11);
        Assert.True(store.ReservePxCall());
    }

    [Fact]
    public async Task ProviderRequiresFlagAndKeyAndFailsClosed()
    {
        var dir = Directory.CreateTempSubdirectory("pussel-");
        try
        {
            var traffic = new Trafikverket(store, new HttpClient(fake), dir.FullName);
            dir.CreateSubdirectory("secrets/traffic");
            string key = Path.Combine(dir.FullName, "secrets/traffic/reader");
            string config = Path.Combine(dir.FullName, "providers.local.json");
            File.WriteAllText(key, "synthetic");
            await traffic.Tick(default);
            Assert.Equal(0, fake.Calls);
            File.WriteAllText(config, """{"providers":{"trafikverketTraffic":{"enabled":true,"credentialRef":"secrets/traffic/reader"}}}""");
            await traffic.Tick(default);
            Assert.Equal(1, fake.Calls);
            Assert.Single(store.Read<Departure[]>(Trafikverket.Id, Trafikverket.MaxAge)!.Data);
            clock.Current = clock.Current.AddMinutes(1);
            fake.Code = HttpStatusCode.Unauthorized;
            await traffic.Tick(default);
            Assert.Null(store.Read<Departure[]>(Trafikverket.Id, Trafikverket.MaxAge));
            File.Delete(key);
            await traffic.Tick(default);
            File.Delete(config);
            await traffic.Tick(default);
            Assert.Equal(2, fake.Calls);
            Assert.Equal("disabled", store.Status(Trafikverket.Id, Trafikverket.MaxAge).State);
        }
        finally { dir.Delete(true); }
    }

    [Fact]
    public void CatalogueStaysPrivateAndRejectsBrokenRefreshes()
    {
        var dir = Directory.CreateTempSubdirectory("pussel-");
        try
        {
            string path = Path.Combine(dir.FullName, "example.rdf");
            const string sample = """
                <rdf:RDF xmlns:rdf="http://www.w3.org/1999/02/22-rdf-syntax-ns#"
                    xmlns:dcat="http://www.w3.org/ns/dcat#" xmlns:dct="http://purl.org/dc/terms/">
                  <dcat:Dataset rdf:about="urn:sample">
                    <dct:title xml:lang="sv">Exempel</dct:title>
                    <dct:publisher rdf:resource="urn:example"/>
                    <dcat:distribution rdf:resource="urn:distribution"/>
                  </dcat:Dataset>
                  <dcat:Distribution rdf:about="urn:distribution">
                    <dcat:accessService rdf:resource="urn:service"/>
                  </dcat:Distribution>
                  <dcat:DataService rdf:about="urn:service">
                    <dcat:servesDataset rdf:resource="urn:sample"/>
                    <dcat:endpointURL rdf:resource="https://invalid.example/"/>
                  </dcat:DataService>
                </rdf:RDF>
                """;
            File.WriteAllText(path, sample);
            var baseline = Inventory.Import(store, path, dir.FullName);
            Assert.Equal(3, baseline.Resources.Length);
            Assert.Equal(baseline.Checksum, Inventory.Import(store, path, dir.FullName).Checksum);
            Assert.Null(Catalogue.Node("urn:sample"));
            File.WriteAllText(path, sample.Replace("urn:example", "urn:changed"));
            Assert.Throws<InvalidDataException>(() => Inventory.Import(store, path, dir.FullName));
            File.WriteAllText(path, sample.Replace("rdf:resource=\"urn:service", "rdf:resource=\"urn:broken"));
            Assert.Throws<InvalidDataException>(() => Inventory.Import(store, path, dir.FullName));
            File.WriteAllText(path, "<!DOCTYPE test>" + sample);
            Assert.Throws<System.Xml.XmlException>(() => Inventory.Import(store, path, dir.FullName));
            Assert.Equal(baseline.Checksum, store.Read<Inventory>(Inventory.Id, TimeSpan.FromDays(7))!.Data.Checksum);
            Assert.Equal(0, fake.Calls);
        }
        finally { dir.Delete(true); }
    }

    [Fact]
    public async Task WholePageUsesLocalDataAndStableIds()
    {
        imports.Seed(files);
        await using var app = Graph.Build([], store, b => b.UseTestServer());
        await app.StartAsync();
        var client = app.GetTestClient();
        var result = await Send(client, """
            { municipalities(on:"2025-12-31",first:100){
                edges{ node{ id profile(on:"2025-12-31"){code} population(on:"2025-12-31"){count} } }
                pageInfo{hasNextPage}
              }
            }
            """);
        Assert.True(result["errors"] == null, result.ToString());
        var edges = result["data"]!["municipalities"]!["edges"]!.AsArray();
        Assert.Equal(100, edges.Count);
        Assert.Equal("0114", (string)edges[0]!["node"]!["profile"]!["code"]!);
        Assert.Equal(0, fake.Calls);
    }
}
