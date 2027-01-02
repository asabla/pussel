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
    private readonly string database;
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
        database = config.ToString();
        store = new Store(database, clock);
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
        using var response = await client.PostAsJsonAsync("/graphql", new
        {
            query,
            variables
        });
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

        var json = await Send(client, Example("ComparePopulation"), new
        {
            code = "0180",
            from = "2024-12-31",
            to = "2025-12-31"
        });
        Assert.True(json["errors"] == null, json.ToString());

        var m = json["data"]!["municipalityByCode"]!;
        Assert.Equal(995574, (int)m["previous"]!["count"]!);
        Assert.Equal(999239, (int)m["latest"]!["count"]!);

        var evidence = await Send(client, Example("InspectPopulation"), new
        {
            id = (string)m["id"]!,
            on = "2025-12-31"
        });
        Assert.True(evidence["errors"] == null, evidence.ToString());

        var edge = evidence["data"]!["node"]!["population"]!["observations"]!["edges"]![0]!;
        Assert.True((bool)edge["isSelected"]!);
        Assert.Equal(999239, (int)edge["node"]!["count"]!);

        var dataset = await Send(client, "{node(id:\"" + edge["node"]!["source"]!["id"] + "\"){... on Dataset{uri}}}");
        Assert.Contains("TAB6776", dataset.ToString());

        var county = (string)m["profile"]!["county"]!["id"]!;
        var page = await Send(client, Example("CountyMembers"), new
        {
            id = county,
            on = "2025-12-31"
        });
        Assert.True(page["errors"] == null, page.ToString());

        var connection = page["data"]!["node"]!["municipalities"]!;
        Assert.Equal(20, connection["edges"]!.AsArray().Count);

        var cursor = (string)connection["pageInfo"]!["endCursor"]!;
        var more = await Send(client, Example("CountyMembers"), new
        {
            id = county,
            on = "2025-12-31",
            after = cursor
        });
        Assert.Equal(6, more["data"]!["node"]!["municipalities"]!["edges"]!.AsArray().Count);

        var invalid = await Send(client, Example("CountyMembers"), new
        {
            id = county,
            on = "2024-12-31",
            after = cursor
        });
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

        string[] invalidQueries =
        [
            "{municipalities(on:\"2024-12-31\",first:101){edges{cursor}}}",
            "{municipalities(on:\"2024-12-31\",first:-1){edges{cursor}}}",
            "{municipalities(on:\"2025-02-29\"){edges{cursor}}}",
            "{municipalityByCode(code:\"٠١٨٠\",validOn:\"2025-01-01\"){id}}",
            "{municipalityByCode(code:\"180\",validOn:\"2025-01-01\"){id}}"
        ];
        foreach (var query in invalidQueries)
        {
            Assert.NotNull((await Send(client, query))["errors"]);
        }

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
            {
                lines.AddRange(o.Interfaces.Select(i => $"{o.Name} implements {i.Name}"));
            }

            if (d is ComplexTypeDefinitionNodeBase t)
            {
                AddFields(lines, t);
            }

            if (d is InputObjectTypeDefinitionNode input)
            {
                lines.AddRange(input.Fields.Select(f => $"input {input.Name}.{f.Name} {f.Type}"));
            }

            // NamedSeries is an input. Additional named choices preserve every previous query.
            // Compare each choice independently while keeping output enums closed.
            if (d is EnumTypeDefinitionNode named && named.Name.Value == "NamedSeries")
            {
                lines.Add($"enum {named.Name} {named.Description?.Value}");
                lines.AddRange(named.Values.Select(v => $"{named.Name}.{v.Name} {v.Description?.Value}"));
            }
            else if (d is EnumTypeDefinitionNode e)
            {
                lines.Add($"{e.Name} {e.Description?.Value} {string.Join(',', e.Values.Select(v => v.Name.Value).Order())}");
            }

            if (d is ScalarTypeDefinitionNode s)
            {
                lines.Add($"scalar {s.Name} {s.Description?.Value}");
            }
        }

        return lines.Order().ToArray();
    }

    private static void AddFields(List<string> lines, ComplexTypeDefinitionNodeBase type)
    {
        var description = (type as ObjectTypeDefinitionNode)?.Description ?? (type as InterfaceTypeDefinitionNode)?.Description;
        lines.Add($"{type.Kind} {type.Name} {description?.Value}");

        foreach (var field in type.Fields)
        {
            var arguments = field.Arguments.Select(argument => argument.ToString()).Order();
            lines.Add($"{type.Name}.{field.Name}({string.Join(',', arguments)}):{field.Type} {field.Description?.Value}");
        }
    }

    private static string[] ReadContract(string filename, string expectedHash)
    {
        var source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, filename)).ReplaceLineEndings("\n");
        var checksum = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(source));
        Assert.Equal(expectedHash, Convert.ToHexStringLower(checksum));

        return Contract(source);
    }

    private static string UpdateServiceDescription(string line)
    {
        const string previousMarine = "Monitoring of animals recovered in Swedish waters. Sample composition depends on which animals are examined.";
        const string currentMarine = "Surveys of marine life and examinations of recovered mammals. Coverage depends on sampling effort.";
        const string previousPrimaryCare = "Participation in patient surveys at primary care clinics.";
        const string currentPrimaryCare = "Primary care response times and clinic participation in patient surveys.";
        const string previousPublicAdministration = "Purchasing, orders and invoicing by responding public authorities.";
        const string currentPublicAdministration = "Public service finances, staffing, welfare provision and government procurement.";
        const string previousHospitalCare = "Hospital use, treatment, staffing, costs and patient experience in Sweden.";
        const string currentHospitalCare = "Hospital use, specialist waiting times, treatment, staffing, costs and patient experience.";
        const string previousCivilSociety = "Organisations, jobs, funding and financial results in civil society.";
        const string currentCivilSociety = "Organisations, membership, political participation, jobs and funding in civil society.";
        const string previousCulture = "Public library access, collections and borrowing, and spending on arts, sport and leisure.";
        const string currentCulture = "Public libraries, reading, holiday travel and spending on arts, sport and leisure.";
        const string previousEducation = "Educational attainment and research funding.";
        const string currentEducation = "School units, enrolment, school results, educational attainment and research funding.";

        return line switch
        {
            "Sweden.marineWildlife():SwedishMarineWildlife! " + previousMarine =>
                "Sweden.marineWildlife():SwedishMarineWildlife! " + currentMarine,
            "SwedenYear.marineWildlife():SwedishMarineWildlifeYear! " + previousMarine =>
                "SwedenYear.marineWildlife():SwedishMarineWildlifeYear! " + currentMarine,
            "Sweden.primaryCare():SwedishPrimaryCare! " + previousPrimaryCare =>
                "Sweden.primaryCare():SwedishPrimaryCare! " + currentPrimaryCare,
            "SwedenYear.primaryCare():SwedishPrimaryCareYear! " + previousPrimaryCare =>
                "SwedenYear.primaryCare():SwedishPrimaryCareYear! " + currentPrimaryCare,
            "Sweden.publicAdministration():SwedishPublicAdministration! " + previousPublicAdministration =>
                "Sweden.publicAdministration():SwedishPublicAdministration! " + currentPublicAdministration,
            "SwedenYear.publicAdministration():SwedishPublicAdministrationYear! " + previousPublicAdministration =>
                "SwedenYear.publicAdministration():SwedishPublicAdministrationYear! " + currentPublicAdministration,
            "Sweden.hospitalCare():SwedishHospitalCare! " + previousHospitalCare =>
                "Sweden.hospitalCare():SwedishHospitalCare! " + currentHospitalCare,
            "SwedenYear.hospitalCare():SwedishHospitalCareYear! " + previousHospitalCare =>
                "SwedenYear.hospitalCare():SwedishHospitalCareYear! " + currentHospitalCare,
            "Sweden.civilSociety():SwedishCivilSociety! " + previousCivilSociety =>
                "Sweden.civilSociety():SwedishCivilSociety! " + currentCivilSociety,
            "SwedenYear.civilSociety():SwedishCivilSocietyYear! " + previousCivilSociety =>
                "SwedenYear.civilSociety():SwedishCivilSocietyYear! " + currentCivilSociety,
            "Sweden.culture():SwedishCulture! " + previousCulture =>
                "Sweden.culture():SwedishCulture! " + currentCulture,
            "SwedenYear.culture():SwedishCultureYear! " + previousCulture =>
                "SwedenYear.culture():SwedishCultureYear! " + currentCulture,
            "Sweden.education():SwedishEducation! " + previousEducation =>
                "Sweden.education():SwedishEducation! " + currentEducation,
            "SwedenYear.education():SwedishEducationYear! " + previousEducation =>
                "SwedenYear.education():SwedishEducationYear! " + currentEducation,
            _ => line,
        };
    }

    private static string UpdateCoverageDescription(string line)
    {
        // Only these descriptions have changed. A different field or return type still fails the contract check.
        const string previousOpinion = "Reported party preferences and survey coverage by publication year.";
        const string currentOpinion = "Party preferences, trust, perceived safety and residents’ views of local services.";
        const string previousDigitalInclusion = "Access to devices, assistance and use of online services in surveys of older people.";
        const string currentDigitalInclusion = "Internet access and use, digital skills, privacy, connected devices and support with digital services.";
        const string educationLocations = "SwedishEducation.educationLocations():Measure! ";
        const string dogParks = "SwedishCulture.dogParks():Measure! ";
        const string travelFacilities = "SwedishTransport.travelFacilities():Measure! ";
        const string listingCoverage = " Local listings on the retrieval date with latitude and longitude. Coverage varies by place. Counts exclude entries without coordinates.";
        const string previousTransport = "Vehicles, ownership and road safety. Domestic transport emissions are also available under Climate.";
        const string currentTransport = "Vehicle fleets, charging points, roads, cycleways, public transport and road safety.";
        const string previousCommerce = "International trade in goods and services and domestic retail sales.";
        const string currentCommerce = "Online shopping by individuals, domestic retail sales and international trade in goods and services.";
        const string previousWater = "Drinking water supply, sewage disposal, sludge and discharges from treatment plants.";
        const string currentWater = "Water use, water body status, groundwater chemistry, drinking water supply, sewage disposal, sludge and treatment plant discharges.";
        const string adults = "Environmental health survey of adults aged 18–84. Choose age, sex and statistic for percentages, confidence limits or response counts. Survey waves and eligible respondents vary by question.";
        const string families = "Environmental health surveys of children and adults. Choose the population, breakdown and statistic. Survey waves and eligible respondents vary by question.";

        return line switch
        {
            "Sweden.publicOpinion():SwedishPublicOpinion! " + previousOpinion =>
                "Sweden.publicOpinion():SwedishPublicOpinion! " + currentOpinion,
            "SwedenYear.publicOpinion():SwedishPublicOpinionYear! " + previousOpinion =>
                "SwedenYear.publicOpinion():SwedishPublicOpinionYear! " + currentOpinion,
            "Sweden.digitalInclusion():SwedishDigitalInclusion! " + previousDigitalInclusion =>
                "Sweden.digitalInclusion():SwedishDigitalInclusion! " + currentDigitalInclusion,
            "SwedenYear.digitalInclusion():SwedishDigitalInclusionYear! " + previousDigitalInclusion =>
                "SwedenYear.digitalInclusion():SwedishDigitalInclusionYear! " + currentDigitalInclusion,
            educationLocations + "Malmö education sites and Skövde municipal schools have different coverage. Mapped listings on the retrieval date." =>
                educationLocations + "School and education directories have different coverage by area. Mapped listings on the retrieval date.",
            dogParks + "Fenced off-leash areas. Mapped listings on the retrieval date." =>
                dogParks + "Dog exercise areas. Local fencing rules vary. Mapped listings on the retrieval date.",
            travelFacilities + "Charging stations and bicycle pumps." + listingCoverage =>
                travelFacilities + "Charging stations, bicycle parking and pumps." + listingCoverage,
            "Sweden.transport():SwedishTransport! " + previousTransport =>
                "Sweden.transport():SwedishTransport! " + currentTransport,
            "SwedenYear.transport():SwedishTransportYear! " + previousTransport =>
                "SwedenYear.transport():SwedishTransportYear! " + currentTransport,
            "Sweden.commerce():SwedishCommerce! " + previousCommerce =>
                "Sweden.commerce():SwedishCommerce! " + currentCommerce,
            "SwedenYear.commerce():SwedishCommerceYear! " + previousCommerce =>
                "SwedenYear.commerce():SwedishCommerceYear! " + currentCommerce,
            "Sweden.water():SwedishWater! " + previousWater =>
                "Sweden.water():SwedishWater! " + currentWater,
            "SwedenYear.water():SwedishWaterYear! " + previousWater =>
                "SwedenYear.water():SwedishWaterYear! " + currentWater,
            "Sweden.environmentalHealth():SwedishEnvironmentalHealth! " + adults =>
                "Sweden.environmentalHealth():SwedishEnvironmentalHealth! " + families,
            "SwedenYear.environmentalHealth():SwedishEnvironmentalHealthYear! " + adults =>
                "SwedenYear.environmentalHealth():SwedishEnvironmentalHealthYear! " + families,
            _ => line.Replace("1950 through 2025", "1950 through 2026", StringComparison.Ordinal),
        };
    }

    [Fact]
    public async Task EffectiveSchemaMatchesApprovedContract()
    {
        await using var app = Graph.Build([], store, b => b.UseTestServer());
        await app.StartAsync();

        var expected = ReadContract("schema.graphql", "e77d2817e81c49a7128b63c07fa8920603e051be6f6de594a45b55efc2c8776b");
        (string Filename, string Hash)[] previous =
        [
            ("approved-v3.graphql", "7d6733363f2edd5ee8833878a7875ffd02c87c5009b5aff884b456993d1a6990"),
            ("approved-extended.graphql", "1aff05ea1072c871ef207b2aaa8f11274339b58d8c7fd1623ef55aab3a83afa0"),
            ("approved-national.graphql", "4c7c606f45ff0b1678d41ff381a04d5ed1542ff7b4161b6c97ba5bd8e5bfceff"),
            ("approved-discovery.graphql", "158c81df955234b3f28a291518724be79acfb41823a17f9bd0263d4cffba8504"),
            ("approved-comparison.graphql", "7a5d632aab842b08b880ebf0a53471ac94df7eb2661d2a856c6af146ceb7a050"),
            ("approved-domain.graphql", "4c70512aa72a2df78f94433c362d77f57dc07ae853a03d118f8965638e505d9d"),
            ("approved-expansion.graphql", "f1e45c9f25a02be83baa83a3fe2a670090e51185766311032cdb4145147e218b"),
            ("approved-society.graphql", "606c2df04e4fce7c3bf88f0a750e75a12f09932299d876440c48a1a0c2fb6b8d"),
            ("approved-wide.graphql", "aaf46ece49ce54d0b331b108e814e63e08229ce0d3245c7cd753ebc5cad925e8"),
            ("approved-atlas.graphql", "bb6d1857825f4058790f7aca188ebdb800f91e8cb72707113ce4ad822bdfa88f"),
            ("approved-fjord.graphql", "0723541feec44e3804af7c758b508eba06d9b94cff7289db98ad91132b63529c"),
            ("approved-boreal.graphql", "c5f6ca155441526b09ab9bd4c14e88fa0dc105f8cace737bbab304009b97a7b1"),
            ("approved-outcomes.graphql", "b048b510766dd90e2f9292866ba2907ab0434ce636380e75fc2ddcd7555a8c1d"),
            ("approved-iris.graphql", "c6adcd575e003be75c38b4a525b72d99984360bfb89850cfd4652f64a2d39b77"),
            ("approved-juniper.graphql", "0578bae0e222a34808f679174063afc5fbd0adc147a115d43bfbb96bc2523c9e"),
            ("approved-kite.graphql", "86db2684a0385236bf140021555cb9eb0dc2dc2ef9285427202b6143e3c2c434"),
            ("approved-pay-income.graphql", "a951881a156375b02e0d240cf7eb2aa19ad01f7a540e9cade6ec2fc949b2635f"),
            ("approved-projections.graphql", "99f558f14141e15fa3e3e6fe729340346a4cfe7b8b6f273e4b84e8822d354407"),
            ("approved-grid-income.graphql", "e51f83c090dba18539b5e7a1728a8e52072e4c3981295add7903ca93e7dec56e"),
            ("approved-tax-trading.graphql", "6ba08cdd854688666bcfc9f55b7a6ef82a19a19f7c887de20b9f95cbfa590278"),
            ("approved-jade.graphql", "e7f3899fd976ef8c20b206f1d0ff8ba704cd3bf70dc90a9b34de73f9898e94a9"),
            ("approved-indigo.graphql", "68c00d62664a1b56bccd2c086b65499f2946e99c28e42401aeefc4413ee23ccf"),
            ("approved-hazel.graphql", "a6e151a4a0886584355e2cc25507defd1f0693a958e1aed648672b199c343693"),
            ("approved-ginkgo.graphql", "94ce2c87f205410e99e79f58a6aa39b26aa01f4660b4b21afba1a8cb515d60cb"),
            ("approved-fir.graphql", "a54276ffe3f3169b2c368cc7678701929458939b44ceca3eaa95db0a556b4028"),
            ("approved-elm.graphql", "2f58a6b97f73fc9460ad388fa78c6168bbc050edb2e50cfe262137a1558ea07a"),
            ("approved-dogwood.graphql", "cf8fea6372c2f4e8172c65b3638f1f5d754cea9faabe2595bdfeec9fab689337"),
            ("approved-cedar.graphql", "f770f341f0a74ff9455fb843e4bd364026c9b13976530492c053b848f28a62b6"),
            ("approved-birch.graphql", "d565246323cb54f53f5d94a11f98b1b48ee0b57618263c872c6fd919870e3820"),
            ("approved-amber.graphql", "d7f2eaf4190702f53ead42d97a52229bb99a6675da81a3ed1d61c9ff19183190"),
            ("approved-zinnia.graphql", "2f9551d7393ac6f6afbd1a2a3627a38a829f5fab196bbbaa1b3d151036df07e8"),
            ("approved-yarrow.graphql", "d3a28cfee4ee78cf27ec0b225207910e7afcd5645f474929fa5d6269f43dd8b8"),
            ("approved-willow.graphql", "b4a637e092c51f5d4298a11b1744ba731b0387434a83ae7bfa5274a24a0fe0ae"),
            ("approved-violet.graphql", "08b76c0feb771cf42914de69a9f217293af24bc9b62688aa28c59c4ef74547d6"),
            ("approved-umber.graphql", "7453103c3c004b146065c6a54aefb4207ad2e1c6d152f85cb1e3b0f7d4128dbd"),
            ("approved-thistle.graphql", "d5726d0013184abe4514f8938a07c3ef0c5a9dd18a6539a6d64d04b2ee5aea1c"),
            ("approved-sprig.graphql", "f1110ea3afafbc6cabdc4db818fab86f3b6f0254608fa940308befebc4bb848a"),
            ("approved-rowan.graphql", "a7c396d56633e6c7c10d655d5be9e5342c79bbbd44f7b0f09ad36795cf935ba4"),
            ("approved-quince.graphql", "5e760f2f563992f5a387f24aa298be864e5054818c40417fce07bf37140a666f"),
            ("approved-poplar.graphql", "ae42d17f587bffd1f66be66ede05719fea52066d5a2feedb78f05a833b9ab426"),
            ("approved-oak.graphql", "599d901a599dbde7184e0928398fd1d0131c7a1922e76709f7cddf749aa6b816"),
            ("approved-nutmeg.graphql", "409803b944633441a55d8ad96e16c1d4020757a13332b4af00a32439f308d1c5"),
            ("approved-maple.graphql", "2abb7e8598a3124959299d1a348ceb2c097982093f315a073d39461e8780bd68"),
            ("approved-larch.graphql", "a236cfd1cb729d9f23513a8ec7109485bcc06494bdd151b110c0fe8b37f73df4"),
            ("approved-harbor.graphql", "63f7ae3700b4e8185acc4017863d4ae29a206c3465f81cbda737c74c3c82be24"),
            ("approved-glade.graphql", "c8b52ae1b578a8a2c847817d4fbcd41c58dbd60d997f8904ddaa480c1c91507c"),
            ("approved-meadow.graphql", "2154c24b93b5f1a42b65c83b83b80ab9bbdf472968dac4edf25ef32daa64883f"),
            ("approved-spruce.graphql", "4891c0154795591c43bde46a11308686cf08c9ff7c5b53f7fbc7e3186f32a4aa"),
            ("approved-north.graphql", "29ca59d9658abc46c89c999a739bbce4830cce2902915518bbfce600d6a01eb3"),
            ("approved-halfyear.graphql", "ff37df72dd2465659917ced5f880a679eaa46d02c2a52ce48d7f003fe87049eb"),
            ("approved-quarterly.graphql", "c95e392f219bcc02a5622276254391cc0b97fd758038a90d96c6ec6daaff83bf"),
            ("approved-regions.graphql", "c307a0af1362d771aefdd7afa5a788835d7cdf19aad0c13840185da75789d903"),
            ("approved-monthly.graphql", "8b98c75d6860254ddb0b42075ddfeddd84a1ddb2c6a5ee8058768773cf264463"),
            ("approved-sea-conditions.graphql", "48f0d3bcd6f8795a698e8f26e896d719cb4d73313701f6472e4518802b758b6c"),
            ("approved-river-flow.graphql", "50d4c603617a5b7e9acad3b9449bcf000fdd09de37d56d4d4f41f795595f138b"),
            ("approved-marine-surveys.graphql", "0197708e729b1ca18b6dbdd70066f8be40fcb350e2d4adb8fa72e204157e0a38"),
            ("approved-publication.graphql", "84dfd6a2ac82c86c0b20040f7cf03a47767e4f80fb6a72c21f043614466a69d0"),
            ("approved-digital-surveys.graphql", "dfbd1f8a74a2c7b81ada0515d3fa3d88eb09e596cdcb89482b8ddad1f2012686"),
            ("approved-participation.graphql", "119abd34f55aa33e5849b8bd2c67b38bf238534b01d1d78f83bda581f6b882d3"),
            ("approved-awards.graphql", "78da6d21485850c2105eec548b5b3681ceb73560edb04e619d016d9dd857cff4"),
            ("approved-registers.graphql", "e75ae98a88fd03984464e30626d90dad60aef8f9d4aabccf4e2148368d2677ec"),
            ("approved-supply.graphql", "abe0ced3da3d72f5187e3e108634796925b692058fd02c90ef1dc56b53a46bbc"),
            ("approved-services.graphql", "b63b39a4aadd0933aa9eb098313fdb9f5379819b4c7b14c77b08c723f7b1c4b0"),
            ("approved-access.graphql", "1a7666712e2258107fc55ede132dcf4e3fae9bd8b84a3d7aad7a351b68f1a7f4"),
            ("approved-habitats.graphql", "859715a274c6ec41875912a96748eca2f257428fe6b7f3c5fc2a749c8917a9e4"),
            ("approved-pathways.graphql", "b0dc9dd99259e8e6bfaa581b91527325403e95768b5249ecfc03e6e204d4a9c7"),
            ("approved-occupations.graphql", "6c2aa9748ac6491731b851b118f4f1c0f1689c47cbc92c43d223d746580dbeba"),
            ("approved-harvest.graphql", "ca2815a00f2ee0c34c470af351adaba3b677939eb8e4f603920cb53a861a2d5e"),
            ("approved-crossings.graphql", "6eb242160e397e617ca1a982f097eef9a91591f9942a3fc80fcecdd99b01de8a"),
            ("approved-horizons.graphql", "4fd74fbd96f0d128b4bf6686423a8ab8d86280754bdc88a58687c2677f0fe83e"),
            ("approved-places.graphql", "0bbda4c82123420579180d5fa46cdb55e668aa8abf6a4ec7f70fd5bd13b7da09"),
            ("approved-living.graphql", "21249764dd640d37a9625d2816e647ed724879774310328234927c11c17b1790"),
            ("approved-activity.graphql", "b2a11a8f8720f0a80e1cfbac9c89d85120eac27f1e1b53eb85412850d402ac94"),
            ("approved-society-trade.graphql", "c740074b5f9a06728641586b562121e0e0fefb40fc94bbfc0c3a9d1e8cbff27c"),
            ("approved-markets.graphql", "ae23a093d7d79770a508222d834d6f9cc7f3096b640fd564d621242c3ffafcb0"),
            ("approved-land-and-sea.graphql", "9bd43fd105ee57c95f205b125a234113c018f2389d92c21164badc88d64d2c93"),
        ];
        foreach (var (filename, hash) in previous)
        {
            var prior = ReadContract(filename, hash).Select(UpdateCoverageDescription).Select(UpdateServiceDescription);
            Assert.Empty(prior.Except(expected));
        }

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
        finally
        {
            dir.Delete(true);
        }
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
        finally
        {
            dir.Delete(true);
        }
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
