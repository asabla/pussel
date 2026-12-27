using HotChocolate.Resolvers;
using HotChocolate.Types;
using HotChocolate.Language;
using ChilliCream.Nitro.App;

namespace Pussel;

public sealed class MunicipalityCodeType() : RegexType("MunicipalityCode", @"\A[0-9]{4}\z",
    "A four-digit Swedish municipality code. Preserve leading zeroes.");

public sealed class CalendarType() : LocalDateType("LocalDate", "An ISO 8601 calendar date without a time or offset.", BindingBehavior.Explicit, false);
public sealed class InstantType() : DateTimeType("DateTime", "An instant with a UTC offset.", BindingBehavior.Explicit, null);
public static class Graph
{
    private static DateOnly On(IResolverContext c) => c.ArgumentValue<DateOnly>("on");
    private static int First(IResolverContext c) => c.ArgumentValue<int>("first");
    private static string? After(IResolverContext c) => c.ArgumentValue<string?>("after");
    private static ReadSession Session(IResolverContext c) => c.Service<ReadSession>();

    // SDL-first input objects are materialised by Hot Chocolate as field dictionaries.
    private static BreakdownFilter[]? ReadFilters(IResolverContext c)
    {
        var entries = (IEnumerable<object>?)c.ArgumentValue<object?>("filters");
        return entries?.Cast<IReadOnlyDictionary<string, object?>>()
            .Select(e => new BreakdownFilter((string)e["dimension"]!, (string)e["value"]!)).ToArray();
    }

    public static WebApplication Build(string[] args, Store store, Action<IWebHostBuilder>? configure = null)
    {
        var builder = WebApplication.CreateBuilder(args);
        configure?.Invoke(builder.WebHost);
        builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.Warning);
        builder.WebHost.ConfigureKestrel(server => server.Limits.MaxRequestBodySize = 128 * 1024);
        if (string.IsNullOrEmpty(builder.Configuration["urls"])) builder.WebHost.UseUrls("http://127.0.0.1:3000");
        var geo = new Geography();
        var national = National.Current.Value;
        static string? Filter(IResolverContext c, string name) => c.ArgumentValue<string?>(name);
        builder.Services.AddSingleton(store);
        builder.Services.AddScoped<ReadSession>();
        builder.Services.AddScoped<NationalBudget>();
        var sdl = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "schema.graphql"));
        var graph = builder.Services.AddGraphQLServer()
            .AddDocumentFromString(sdl)
            .DisableIntrospection(false) // The public SDL is also available at /graphql?sdl.
            .AddMaxExecutionDepthRule(12)
            .ModifyCostOptions(o => { o.MaxFieldCost = 5000; o.MaxTypeCost = 1500; })
            .ModifyRequestOptions(o => o.ExecutionTimeout = TimeSpan.FromSeconds(10))
            .BindScalarType<MunicipalityCodeType>("MunicipalityCode")
            .BindScalarType<CalendarType>("LocalDate")
            .BindScalarType<InstantType>("DateTime")
            .ModifyOptions(o =>
            {
                o.DefaultQueryDependencyInjectionScope = DependencyInjectionScope.Request;
                o.DefaultIsOfTypeCheck = (t, _, value) => t.Name == value?.GetType().Name;
            })
            .AddResolver("Query", "coverage", c => national.Coverage)
            .AddResolver("Query", "portalResource", c => national.Find(c.ArgumentValue<string>("uri")))
            .AddResolver("Query", "portal", c => c.Service<NationalBudget>().Reserve().Portal(new PortalFilter(
                Filter(c, "search"), Filter(c, "kind"), Filter(c, "publisher"), Filter(c, "theme"), Filter(c, "format"),
                Filter(c, "licence"), Filter(c, "access"), c.ArgumentValue<bool?>("hasService"),
                c.ArgumentValue<bool?>("hasDownload"), c.ArgumentValue<bool?>("hasData")), First(c), After(c)))
            .AddResolver("Query", "indicators", c => c.Service<NationalBudget>().Reserve().Indicators(new IndicatorFilter(
                Filter(c, "search"), Filter(c, "topic"), Filter(c, "publisher"), Filter(c, "sourceId"),
                Filter(c, "portalUri"), c.ArgumentValue<int?>("year"), c.ArgumentValue<string[]?>("selections")), First(c), After(c)))
            .AddResolver("Query", "compare", c => national.Compare(c.ArgumentValue<string[]>("ids"),
                c.ArgumentValue<int>("fromYear"), c.ArgumentValue<int>("toYear")))
            .AddResolver("Query", "countyByCode", c => geo.ByCountyCode(c.ArgumentValue<string>("code")))
            .AddResolver("Query", "datasets", c => Catalogue.Search(c.ArgumentValue<string?>("search"), First(c), After(c)))
            .AddResolver("County", "code", c => c.Parent<County>().RegistryKey)
            .AddResolver("County", "population", c => Session(c).Population(c.Parent<County>(), On(c), c.ArgumentValue<string>("group")))
            .AddResolver("County", "populationChange", c => Session(c).Change(c.Parent<County>(), c.ArgumentValue<int>("year")))
            .AddResolver("Municipality", "populationChange", c => Session(c).Change(c.Parent<Municipality>(), c.ArgumentValue<int>("year")))
            .AddResolver("Municipality", "taxRates", c => Session(c).Tax(c.Parent<Municipality>(), c.ArgumentValue<int>("year")))
            .AddResolver("Municipality", "annualStatistics", c => Session(c).Series(c.Parent<Municipality>(),
                c.ArgumentValue<int>("fromYear"), c.ArgumentValue<int>("toYear")))
            .AddResolver("AnnualStatistics", "population", c =>
            {
                var row = c.Parent<AnnualStatistics>();
                return Session(c).Population(row.Place, new DateOnly(row.Year, 12, 31), c.ArgumentValue<string>("group"));
            })
            .AddResolver("AnnualStatistics", "populationChange", c =>
            {
                var row = c.Parent<AnnualStatistics>();
                return Session(c).Change(row.Place, row.Year);
            })
            .AddResolver("AnnualStatistics", "taxRates", c =>
            {
                var row = c.Parent<AnnualStatistics>();
                return Session(c).Tax(row.Place, row.Year);
            })
            .AddResolver("Query", "node", c =>
            {
                var id = c.ArgumentValue<string>("id");
                return geo.Node(id) ?? Catalogue.Node(id);
            })
            .AddResolver("Query", "municipalityByCode", c => geo.Lookup(c.ArgumentValue<string>("code"),
                c.ArgumentValue<DateOnly>("validOn")))
            .AddResolver("Query", "municipalities", c => Session(c).Members(geo, null, On(c), First(c), After(c)))
            .AddResolver("Municipality", "profile", c => geo.Profile(c.Parent<Municipality>(), On(c), Session(c).Codes))
            .AddResolver("Municipality", "population", c => Session(c).Population(c.Parent<Municipality>(),
                On(c), c.ArgumentValue<string>("group")))
            .AddResolver("County", "name", c => geo.Name(c.Parent<County>(), On(c), Session(c).Codes))
            .AddResolver("County", "municipalities", c => Session(c).Members(geo, c.Parent<County>(), On(c), First(c), After(c)))
            .AddResolver("Population", "observations", c => c.Parent<Population>().Observations(First(c), After(c)));

        // Bind only reviewed properties of the domain projections. The local
        // SDL owns all arguments, defaults, descriptions and wrapper types.
        var types = Utf8GraphQLParser.Parse(sdl).Definitions.OfType<ObjectTypeDefinitionNode>()
            .ToDictionary(t => t.Name.Value);
        void Bind<T>(string name, params string[] properties)
        {
            foreach (string field in properties)
            {
                var property = typeof(T).GetProperty(char.ToUpperInvariant(field[0]) + field[1..])
                    ?? throw new InvalidOperationException($"Missing binding: {name}.{field}");
                if (!types[name].Fields.Any(f => f.Name.Value == field && f.Arguments.Count == 0))
                    throw new InvalidOperationException($"Unapproved binding: {name}.{field}");
                graph.AddResolver(name, field, c => property.GetValue(c.Parent<T>()));
            }
        }
        var discovery = national.Discovery;
        graph.AddResolver("Query", "sweden", c => discovery)
            .AddResolver("Query", "discover", c => c.Service<NationalBudget>().Reserve().Discovery.Find(
                Filter(c, "search"), Filter(c, "topic"), First(c), After(c)))
            .AddResolver("PortalRecord", "measures", c => discovery.Linked(c.Parent<PortalRecord>()))
            .AddResolver("Sweden", "findSeries", c =>
            {
                var budget = c.Service<NationalBudget>();
                budget.ReserveSeries(First(c));
                return budget.Reserve().Discovery.FindSeries(Filter(c, "search"),
                    (IReadOnlyDictionary<string, object?>?)c.ArgumentValue<object?>("selection"),
                    c.ArgumentValue<int?>("year"), First(c), After(c));
            })
            .AddResolver("Sweden", "compare", c => c.Service<NationalBudget>().Reserve().Discovery.Compare(
                (IEnumerable<object>)c.ArgumentValue<object>("series"), c.ArgumentValue<int>("fromYear"), c.ArgumentValue<int>("toYear")))
            .AddResolver("StatisticalSeries", "change", c => SeriesChange.Between(c.Parent<StatisticalSeries>().Observations(
                c.ArgumentValue<int>("fromYear"), c.ArgumentValue<int>("toYear"))))
            .AddResolver("Sweden", "annual", c => SwedenYear.Range(c.ArgumentValue<int>("fromYear"), c.ArgumentValue<int>("toYear"))
                .Select(y => new SwedenYear(y)).ToArray())
            .AddResolver("Measure", "series", c =>
            {
                c.Service<NationalBudget>().ReserveSeries(First(c));
                return c.Parent<Measure>().Series(Filter(c, "search"), ReadFilters(c),
                    c.ArgumentValue<int?>("year"), First(c), After(c));
            })
            .AddResolver("StatisticalSeries", "at", c => c.Parent<StatisticalSeries>().At(c.ArgumentValue<int>("year")))
            .AddResolver("StatisticalSeries", "observations", c => c.Parent<StatisticalSeries>().Observations(
                c.ArgumentValue<int?>("fromYear"), c.ArgumentValue<int?>("toYear")));
        foreach (var area in discovery.Areas)
        {
            graph.AddResolver("Sweden", area.Subject.Field, c => area)
                .AddResolver("SwedenYear", area.Subject.Field, c => c.Parent<SwedenYear>());
            foreach (var (field, group) in area.Groups)
                graph.AddResolver(area.Type, field, c => group);
            foreach (var (field, series) in area.Headlines)
                graph.AddResolver(area.Type, field, c => series)
                    .AddResolver(area.Type + "Year", field, c => series.At(c.Parent<SwedenYear>().Year));
        }
        graph.AddResolver("Sweden", "counties", c => c.Service<NationalBudget>().Traverse(geo.Counties))
            .AddResolver("County", "sweden", c => discovery)
            .AddResolver("Municipality", "sweden", c => discovery)
            .AddResolver("Sweden", "concepts", c => c.Service<NationalBudget>().Reserve().Discovery.Concepts(Filter(c, "topic"), Filter(c, "search")))
            .AddResolver("Sweden", "concept", c => discovery.ByKey(c.ArgumentValue<string>("key")))
            .AddResolver("Subject", "concepts", c => c.Service<NationalBudget>().Traverse(discovery.For(c.Parent<Subject>())))
            .AddResolver("PortalRecord", "concepts", c => c.Service<NationalBudget>().Traverse(discovery.For(c.Parent<PortalRecord>())))
            .AddResolver("Measure", "concept", c => discovery.For(c.Parent<Measure>()))
            .AddResolver("StatisticalSeries", "concept", c => discovery.For(c.Parent<StatisticalSeries>()))
            .AddResolver("StatisticalSeries", "fact", c => discovery.Fact(c.Parent<StatisticalSeries>(), c.ArgumentValue<int>("year")))
            .AddResolver("Measure", "classifications", c =>
            {
                c.Service<NationalBudget>().ReserveSeries(First(c));
                return Discovery.Classifications(c.Parent<Measure>(), Filter(c, "dimension"), Filter(c, "search"), First(c), After(c));
            })
            .AddResolver("SwedishEnergy", "electricity", c => discovery)
            .AddResolver("Sweden", "labourMarket", c => discovery)
            .AddResolver("LabourMarket", "relativePay", c => discovery.Pay)
            .AddResolver("LabourMarket", "ageGroups", c => discovery.AgeGroups)
            .AddResolver("LabourMarket", "unemployment", c =>
            {
                var age = (IReadOnlyDictionary<string, object?>?)c.ArgumentValue<object?>("age");
                return discovery.Unemployment(c.ArgumentValue<int>("year"),
                    age == null ? null : new AgeInterval((int)age["from"]!, (int)age["to"]!), c.ArgumentValue<string>("sex"));
            })
            .AddResolver("Learning", "studentSupport", c => c.Parent<FactPeriod>())
            .AddResolver("Mobility", "cars", c => c.Parent<FactPeriod>());
        graph.AddResolver("SwedishJustice", "courts", c => FactPeriod.At(c.ArgumentValue<int>("year")) with { Segment = c.ArgumentValue<string>("level") });
        foreach (var parent in new[] { "LabourMarket", "SwedishWork" })
            graph.AddResolver(parent, "salary", c => FactPeriod.At(c.ArgumentValue<int>("year")) with { Segment = c.ArgumentValue<string>("sex") });
        foreach (var trade in new[] { "goods", "services" })
            graph.AddResolver("SwedishCommerce", trade, c => FactPeriod.At(c.ArgumentValue<int>("year")) with { Segment = trade });
        foreach (var coordinate in new[]{"SwedishConnectivity.broadband","SwedishConnectivity.mobile","SwedishDigitalInclusion.participation",
            "SwedishHealthEquity.incomeGradient","SwedishHealthEquity.wellbeing","SwedishLivingHabits.diet",
            "SwedishLivingHabits.activity","SwedishLivingHabits.nicotine","SwedishSocialConditions.security",
            "SwedishSocialConditions.support","SwedishMigration.flows","SwedishMigration.reasons",
            "SwedishEnvironment.wasteEmissions",
            "SwedishMarineWildlife.examinations",
            "SwedishForestEcology.berries", "SwedishForestEcology.defoliation",
            "SwedishForestry.ownership", "SwedishClimate.domesticFootprint", "SwedishWater.resources",
            "SwedishEnvironmentalEconomy.sector", "SwedishEnergy.industry", "SwedishNature.protectedShares",
            "SwedishEducation.assessment","SwedishHospitalCare.inpatient","SwedishHospitalCare.staffing",
            "SwedishHospitalCare.experience","SwedishHospitalCare.treatment","SwedishHospitalCare.costs",
            "SwedishHouseholdEconomy.income","SwedishHouseholdEconomy.consumption","SwedishChildhood.livingConditions",
            "SwedishPensions.entitlements","SwedishPensions.insurance","SwedishRecreationalFishing.activity",
            "SwedishRecreationalFishing.catchTotals","SwedishAgriculture.resources","SwedishAgriculture.pressures",
            "SwedishResearchFunding.decisions","SwedishResearchFunding.allocations","SwedishResearchFunding.opportunities",
            "SwedishPublicAdministration.purchasing","SwedishEnergy.prices",
            "SwedishPublicSafety.safety","SwedishPublicSafety.response","SwedishTransport.transit",
            "SwedishElderCare.support","SwedishSocialAssistance.support","SwedishHealth.risks",
            "SwedishWork.jobs","SwedishEducation.graduation","SwedishBusiness.enterprises",
            "SwedishCivilSociety.organisations","SwedishDigital.workplace","SwedishTaxation.income",
            "SwedishTaxation.allowances","SwedishTaxation.vat","SwedishEnvironment.buildings",
            "SwedishWater.coast",
            "SwedishEducation.schoolResults","SwedishCulture.libraries","SwedishFamilySupport.leave",
            "SwedishFamilySupport.care","SwedishIncomeSupport.sickness","SwedishHealth.dentalCare",
            "SwedishHealth.services","SwedishNature.protection","SwedishWater.connections",
            "SwedishIncomeSupport.insurance","LabourMarket.insurance",
            "SwedishDebtEnforcement.collection","SwedishTransport.driving","SwedishElections.participation",
            "SwedishDemography.population","SwedishDemography.families","SwedishHousing.construction","SwedishHousing.market","SwedishJustice.bankruptcies",
            "SwedishJustice.criminal","SwedishForestry.inventory","SwedishForestry.balance","SwedishDigital.adoption",
            "SwedishEnergy.grid","SwedishEnergy.districtEnergy","Sweden.industry","Electricity.production","Electricity.consumption","SwedishEnergy.transition",
            "SwedishTransport.passengerCars","SwedishTransport.mobility","SwedishClimate.emissions","SwedishEnvironment.environmentalQuality",
            "SwedishEconomy.output","SwedishFinance.monetaryConditions","SwedishHealth.outcomes","SwedishWork.participation",
            "LabourMarket.participation","SwedishEducation.learning","SwedishAgriculture.farming","SwedishWeather.temperatures",
            "SwedishTourism.accommodation","SwedishStudentFinance.support"})
        {
            var parts = coordinate.Split('.');
            graph.AddResolver(parts[0], parts[1], c => FactPeriod.At(c.ArgumentValue<int>("year")));
        }
        var labourFields = new[] { "rate", "persons", "rateMarginOfError", "personsMarginOfError" };
        foreach (var field in labourFields)
            graph.AddResolver("Unemployment", field, c => discovery.LabourFact(c.Parent<LabourSlice>(), field));
        var factCoordinates = types.Values.SelectMany(t => t.Fields.Where(f => f.Type.ToString() == "AnnualFact!")
            .Select(f => t.Name.Value + "." + f.Name.Value)).ToHashSet();
        if (!factCoordinates.SetEquals(discovery.FactFields.Concat(labourFields.Select(f => "Unemployment." + f))))
            throw new InvalidDataException("Review missing or unapproved fact bindings.");
        foreach (var coordinate in discovery.FactFields)
        {
            var parts = coordinate.Split('.');
            graph.AddResolver(parts[0], parts[1], c => discovery.Resolve(coordinate, c.Parent<FactPeriod>()));
        }
        Bind<LabourSlice>("Unemployment", "sex", "age");
        Bind<AgeInterval>("AgeInterval", "from", "to");
        Bind<AnnualFact>("AnnualFact", "year", "name", "description", "unit", "value", "status", "source", "reason", "ruleVersion", "evidence", "series");
        Bind<FactEvidence>("FactEvidence", "isSelected", "observation");
        Bind<FactObservation>("FactObservation", "value", "source", "revision", "mirrors", "note", "flag", "samples");
        Bind<ClassificationConnection>("ClassificationConnection", "totalCount", "edges", "pageInfo");
        Bind<ClassificationEdge>("ClassificationEdge", "node", "cursor");
        Bind<Concept>("Concept", "key", "name", "description", "owner", "paths");
        graph.AddResolver("Concept", "related", c => c.Service<NationalBudget>().Traverse(c.Parent<Concept>().Related))
            .AddResolver("Concept", "measures", c => c.Service<NationalBudget>().Traverse(c.Parent<Concept>().Measures));
        Bind<Comparison>("Comparison", "columns", "rows", "commonYears", "latestCommonYear");
        Bind<ComparisonColumn>("ComparisonColumn", "series", "change", "missingYears", "flaggedYears");
        Bind<ComparisonYear>("ComparisonYear", "year", "readings");
        Bind<SeriesChange>("SeriesChange", "start", "end", "status", "difference", "unit", "percentChange", "note");
        graph.AddResolver("Sweden", "topics", c => c.Service<NationalBudget>().Traverse(discovery.Topics));
        Bind<SwedenYear>("SwedenYear", "year");
        Bind<Subject>("Subject", "name", "field", "description", "measureCount", "seriesCount");
        Bind<MeasureConnection>("MeasureConnection", "totalCount", "edges", "pageInfo");
        Bind<MeasureEdge>("MeasureEdge", "cursor", "node");
        Bind<Measure>("Measure", "name", "description", "topic", "path", "units", "firstYear", "lastYear", "seriesCount", "breakdowns");
        Bind<Breakdown>("Breakdown", "dimension", "options");
        Bind<Category>("Category", "dimension", "value");
        Bind<StatisticalSeriesConnection>("StatisticalSeriesConnection", "totalCount", "edges", "pageInfo", "breakdowns");
        Bind<StatisticalSeriesEdge>("StatisticalSeriesEdge", "cursor", "node");
        Bind<StatisticalSeries>("StatisticalSeries", "topic", "measure", "selector", "name", "description", "unit", "categories", "path", "firstYear", "lastYear", "observationCount", "source", "latest");
        Bind<StatisticalSource>("StatisticalSource", "publisher", "title", "method", "licence", "retrieved", "updated", "notes", "portalUri", "url");
        Bind<Reading>("Reading", "year", "value", "unit", "status", "note", "flag", "samples", "source");
        Bind<Coverage>("Coverage", "retrieved", "source", "sha256", "records", "datasets", "datasetSeries",
            "services", "distributions", "serviceDistributions", "serviceEndpoints", "serviceAccessUrls",
            "datasetsWithService", "missingDistributions", "linkedRecords", "series", "observations", "topics",
            "sources");
        Bind<Facet>("Facet", "value", "count");
        Bind<PortalPage>("PortalPage", "subjects", "totalCount", "publishers", "themes", "formats", "edges", "pageInfo");
        Bind<PortalEdge>("PortalEdge", "cursor", "node");
        Bind<PortalRecord>("PortalRecord", "subjects", "hasData", "uri", "kind", "title", "titles", "publisher", "modified", "keywords",
            "themes", "rights", "landingPages", "documentation", "endpoints", "services", "hasService",
            "hasDownload", "formats", "licences", "distributions", "sourceIds");
        Bind<PortalDistribution>("PortalDistribution", "uri", "title", "service", "services", "formats", "licences",
            "accessUrls", "downloads", "endpoints");
        Bind<AnnualSource>("AnnualSource", "id", "title", "topic", "publisher", "provider", "portalUri", "url",
            "sha256", "updated", "licence", "method", "notes", "seriesCount");
        Bind<IndicatorPage>("IndicatorPage", "totalCount", "topics", "publishers", "edges", "pageInfo");
        Bind<IndicatorEdge>("IndicatorEdge", "cursor", "node");
        Bind<AxisValue>("AxisValue", "dimension", "code", "label");
        Bind<Indicator>("Indicator", "axes", "id", "label", "unit", "firstYear", "lastYear", "observationCount", "source",
            "points");
        Bind<AnnualValue>("AnnualValue", "year", "value", "flag", "samples", "attribution");
        Bind<AnnualPanel>("AnnualPanel", "columns", "rows");
        Bind<PanelRow>("PanelRow", "year", "values", "flags", "samples");
        Bind<Municipality>("Municipality", "id");
        Bind<County>("County", "id");
        Bind<MunicipalityProfile>("MunicipalityProfile", "code", "name", "county");
        Bind<DatasetEdge>("DatasetEdge", "cursor", "node");
        Bind<Connection<DatasetEdge>>("DatasetConnection", "edges", "pageInfo");
        Bind<AnnualStatistics>("AnnualStatistics", "year");
        Bind<PopulationChange>("PopulationChange", "year", "growth", "births", "deaths", "naturalChange", "inMigration",
            "outMigration", "immigration", "emigration", "netMigration", "netInternationalMigration", "adjustment",
            "source", "revision", "retrievedAt", "isStale");
        Bind<TaxRates>("TaxRates", "year", "total", "municipal", "regional", "sources", "attribution", "retrievedAt", "isStale");
        Bind<Dataset>("Dataset", "firstYear", "lastYear", "attribution", "description", "id", "title", "publisherName", "uri", "licence");
        Bind<Population>("Population", "method", "referenceDate", "group", "status", "count", "source", "selectionReason", "ruleVersion", "isStale");
        Bind<Observation>("PopulationObservation", "count", "source", "revision", "retrievedAt");
        Bind<Connection<MunicipalityEdge>>("MunicipalityConnection", "edges", "pageInfo");
        Bind<Connection<ObservationEdge>>("PopulationObservationConnection", "edges", "pageInfo");
        Bind<MunicipalityEdge>("MunicipalityEdge", "cursor", "node");
        Bind<ObservationEdge>("PopulationObservationEdge", "cursor", "node", "isSelected");
        Bind<PageInfo>("PageInfo", "hasNextPage", "hasPreviousPage", "startCursor", "endCursor");
        var app = builder.Build();
        app.MapGet("/", () => Results.Redirect("/graphql/"));
        app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
        app.MapGraphQL("/graphql").WithOptions((NitroAppOptions o) =>
        {
            o.Title = "Pussel";
            o.Document = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "examples", "LandAndSea.graphql"));
            o.ServeMode = ServeMode.Embedded;
            o.DisableTelemetry = true;
        });
        return app;
    }
}
