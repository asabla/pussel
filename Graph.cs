using System.Reflection;
using HotChocolate.Execution.Configuration;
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

    private static MapBounds? Bounds(IResolverContext c)
    {
        var box = (IReadOnlyDictionary<string, object?>?)c.ArgumentValue<object?>("within");
        if (box == null)
        {
            return null;
        }

        return new((double)box["west"]!, (double)box["south"]!, (double)box["east"]!, (double)box["north"]!);
    }

    private static string? Filter(IResolverContext c, string name) => c.ArgumentValue<string?>(name);

    public static WebApplication Build(string[] args, Store store, Action<IWebHostBuilder>? configure = null)
    {
        var builder = WebApplication.CreateBuilder(args);
        configure?.Invoke(builder.WebHost);
        builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.Warning);
        builder.WebHost.ConfigureKestrel(server => server.Limits.MaxRequestBodySize = 128 * 1024);
        if (string.IsNullOrEmpty(builder.Configuration["urls"]))
        {
            builder.WebHost.UseUrls("http://127.0.0.1:3000");
        }

        var geo = new Geography();
        var national = National.Current.Value;
        builder.Services.AddSingleton(store);
        builder.Services.AddScoped<ReadSession>();
        builder.Services.AddScoped<NationalBudget>();

        var sdl = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "schema.graphql"));
        var graph = ConfigureGraph(builder.Services, sdl);
        new ResolverBindings(graph, national, geo, sdl).Register();

        var app = builder.Build();
        MapEndpoints(app);
        return app;
    }

    private static IRequestExecutorBuilder ConfigureGraph(IServiceCollection services, string sdl)
    {
        return services.AddGraphQLServer()
            .AddDocumentFromString(sdl)
            .DisableIntrospection(false) // The public SDL is also available at /graphql?sdl.
            .AddMaxExecutionDepthRule(12)
            .ModifyCostOptions(o =>
            {
                o.MaxFieldCost = 5000;
                o.MaxTypeCost = 1500;
            })
            .ModifyRequestOptions(o => o.ExecutionTimeout = TimeSpan.FromSeconds(10))
            .BindScalarType<MunicipalityCodeType>("MunicipalityCode")
            .BindScalarType<CalendarType>("LocalDate")
            .BindScalarType<InstantType>("DateTime")
            .ModifyOptions(o =>
            {
                o.DefaultQueryDependencyInjectionScope = DependencyInjectionScope.Request;
                o.DefaultIsOfTypeCheck = (t, _, value) => t.Name == value?.GetType().Name;
            });
    }

    private static void MapEndpoints(WebApplication app)
    {
        app.MapGet("/", () => Results.Redirect("/graphql/"));
        app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
        app.MapGraphQL("/graphql").WithOptions((NitroAppOptions o) =>
        {
            o.Title = "Pussel";
            o.Document = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "examples", "LandAndSea.graphql"));
            o.ServeMode = ServeMode.Embedded;
            o.DisableTelemetry = true;
        });
    }

    // Keep field errors from lazy getters visible to Hot Chocolate. Reflection
    // otherwise hides their GraphQL codes inside TargetInvocationException.
    internal static object? ReadProperty(PropertyInfo property, object parent) =>
        property.GetValue(parent, BindingFlags.DoNotWrapExceptions, null, null, null);

    private sealed class ResolverBindings(IRequestExecutorBuilder graph, National national, Geography geo, string sdl)
    {
        private readonly Discovery discovery = national.Discovery;
        // Bind only reviewed properties of the domain projections. The local
        // SDL owns all arguments, defaults, descriptions and wrapper types.
        private readonly Dictionary<string, ObjectTypeDefinitionNode> types = Utf8GraphQLParser.Parse(sdl).Definitions.OfType<ObjectTypeDefinitionNode>()
            .ToDictionary(t => t.Name.Value);

        public void Register()
        {
            RegisterNationalQueries();
            RegisterGeographyQueries();
            RegisterDiscoveryQueries();
            RegisterSubjects();
            RegisterConcepts();
            RegisterDomainQueries();
            RegisterPeriods();
            RegisterFacts();
            RegisterEvidence();
            RegisterMeasures();
            RegisterCatalogue();
            RegisterGeographyFields();
        }

        private void Bind<T>(string name, params string[] properties)
        {
            foreach (string field in properties)
            {
                var property = typeof(T).GetProperty(char.ToUpperInvariant(field[0]) + field[1..])
                    ?? throw new InvalidOperationException($"Missing binding: {name}.{field}");
                if (!types[name].Fields.Any(f => f.Name.Value == field && f.Arguments.Count == 0))
                {
                    throw new InvalidOperationException($"Unapproved binding: {name}.{field}");
                }

                graph.AddResolver(name, field, c => ReadProperty(property, c.Parent<T>()!));
            }
        }

        private void RegisterNationalQueries()
        {
            graph.AddResolver("Query", "coverage", c => national.Coverage)
                .AddResolver("Query", "portalResource", c => national.Find(c.ArgumentValue<string>("uri")))
                .AddResolver("Query", "portal", c => c.Service<NationalBudget>().Reserve().Portal(new PortalFilter(
                    Filter(c, "search"), Filter(c, "kind"), Filter(c, "publisher"), Filter(c, "theme"), Filter(c, "format"),
                    Filter(c, "licence"), Filter(c, "access"), c.ArgumentValue<bool?>("hasService"),
                    c.ArgumentValue<bool?>("hasDownload"), c.ArgumentValue<bool?>("hasData")), First(c), After(c)))
                .AddResolver("Query", "indicators", c => c.Service<NationalBudget>().Reserve().Indicators(new IndicatorFilter(
                    Filter(c, "search"), Filter(c, "topic"), Filter(c, "publisher"), Filter(c, "sourceId"),
                    Filter(c, "portalUri"), c.ArgumentValue<int?>("year"), c.ArgumentValue<string[]?>("selections")), First(c), After(c)))
                .AddResolver("Query", "compare", c => national.Compare(c.ArgumentValue<string[]>("ids"),
                    c.ArgumentValue<int>("fromYear"), c.ArgumentValue<int>("toYear")));
        }

        private void RegisterGeographyQueries()
        {
            graph.AddResolver("Query", "countyByCode", c => geo.ByCountyCode(c.ArgumentValue<string>("code")))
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
        }

        private void RegisterDiscoveryQueries()
        {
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
                .AddResolver("StatisticalSeries", "locations", c =>
                {
                    var series = c.Parent<StatisticalSeries>().Data;
                    if (series.Snapshot.HasValue)
                    {
                        c.Service<NationalBudget>().Reserve();
                    }

                    return Locations.Browse(series, Bounds(c), Filter(c, "search"), First(c), After(c));
                })
                .AddResolver("StatisticalSeries", "at", c => c.Parent<StatisticalSeries>().At(c.ArgumentValue<int>("year")))
                .AddResolver("StatisticalSeries", "observations", c => c.Parent<StatisticalSeries>().Observations(
                    c.ArgumentValue<int?>("fromYear"), c.ArgumentValue<int?>("toYear")));
        }

        private void RegisterSubjects()
        {
            foreach (var area in discovery.Areas)
            {
                graph.AddResolver("Sweden", area.Subject.Field, c => area)
                    .AddResolver("SwedenYear", area.Subject.Field, c => c.Parent<SwedenYear>());
                foreach (var (field, group) in area.Groups)
                {
                    graph.AddResolver(area.Type, field, c => group);
                }

                foreach (var (field, series) in area.Headlines)
                {
                    graph.AddResolver(area.Type, field, c => series)
                        .AddResolver(area.Type + "Year", field, c => series.At(c.Parent<SwedenYear>().Year));
                }
            }
        }

        private void RegisterConcepts()
        {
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
                });
        }

        private void RegisterDomainQueries()
        {
            graph.AddResolver("SwedishEnergy", "electricity", c => discovery)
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
        }

        private void RegisterPeriods()
        {
            graph.AddResolver("SwedishJustice", "courts", c =>
                FactPeriod.At(c.ArgumentValue<int>("year")) with
                {
                    Segment = c.ArgumentValue<string>("level")
                });

            foreach (var parent in new[] { "LabourMarket", "SwedishWork" })
            {
                graph.AddResolver(parent, "salary", c =>
                    FactPeriod.At(c.ArgumentValue<int>("year")) with
                    {
                        Segment = c.ArgumentValue<string>("sex")
                    });
            }

            foreach (var trade in new[] { "goods", "services" })
            {
                graph.AddResolver("SwedishCommerce", trade, c => FactPeriod.At(c.ArgumentValue<int>("year")) with { Segment = trade });
            }

            RegisterAnnualFields("SwedishEducation", "progression");
            RegisterAnnualFields("SwedishImmunisation", "coverage");
            RegisterAnnualFields("SwedishInjuryPrevention", "treatment");
            RegisterAnnualFields("SwedishHousing", "crowding");
            RegisterAnnualFields("SwedishHealthEquity", "incidence", "earlyDeaths");
            RegisterAnnualFields("SwedishLifeExpectancy", "atBirth");
            RegisterAnnualFields("SwedishMaternalHealth", "childbirth", "infancy");
            RegisterAnnualFields("SwedishStudentDebt", "balances", "assessments", "collection");
            RegisterAnnualFields("SwedishCourtPerformance", "districtTimes", "fastTrack");
            RegisterAnnualFields("SwedishElderCare", "serviceCoverage");
            RegisterAnnualFields("SwedishProductSafety", "childSeats");
            RegisterAnnualFields("SwedishPrimaryCare", "survey");
            RegisterAnnualFields("SwedishPublicAdministration", "environmentalCases");
            RegisterAnnualFields("SwedishExternalAccounts", "balances", "position");
            RegisterAnnualFields("SwedishDirectInvestment", "stocks");
            RegisterAnnualFields("SwedishLeadership", "listedBoards", "agencyHeads");
            RegisterAnnualFields("SwedishBusiness", "startups");
            RegisterAnnualFields("SwedishHigherEducation", "doctorates", "professors");
            RegisterAnnualFields("SwedishAdultEducation", "languageCourses", "qualifications", "vocationalCourses");
            RegisterAnnualFields("SwedishEducation", "preschoolStaff");
            RegisterAnnualFields("SwedishHouseholdEconomy", "saving");
            RegisterAnnualFields("SwedishWork", "payDistribution", "weeklyHours");
            RegisterAnnualFields("SwedishPublicOpinion", "polling");
            RegisterAnnualFields("SwedishPersonalAssistance", "coverage", "firstAwards");
            RegisterAnnualFields("SwedishCareAbroad", "reimbursements");
            RegisterAnnualFields("SwedishIncomeSupport", "compensation");
            RegisterAnnualFields("SwedishNonLifeInsurance", "operations");
            RegisterAnnualFields("SwedishCommerce", "partnerTrade");
            RegisterAnnualFields("SwedishPropertyMarket", "homeSales", "farmland");
            RegisterAnnualFields("SwedishHousing", "buildingPrices", "constructionPrices");
            RegisterAnnualFields("SwedishPublicSafety", "eveningSafety");
            RegisterAnnualFields("SwedishDigital", "securityPolicies");
            RegisterAnnualFields("SwedishPublicAdministration", "staffing");
            RegisterAnnualFields("SwedishTransport", "passengerTraffic", "stopAccess");
            RegisterAnnualFields("SwedishWeather", "rainfall");
            RegisterAnnualFields("SwedishEnergy", "biofuelUse", "vehicleFuels");
            RegisterAnnualFields("SwedishNationalWealth", "balance");
            RegisterAnnualFields("SwedishGovernmentAccounts", "fiscalBalance", "spending");
            RegisterAnnualFields("SwedishFinance", "socialBenefits");
            RegisterAnnualFields("SwedishEconomy", "production");
            RegisterAnnualFields("SwedishHousing", "householdCosts");
            RegisterAnnualFields("SwedishHouseholdEconomy", "inequality", "personalIncomes");
            RegisterAnnualFields("SwedishResearchAndDevelopment", "workforce", "expenditure");
            RegisterAnnualFields("SwedishCulture", "services");
            RegisterAnnualFields("SwedishHealth", "dentalProtection");
            RegisterAnnualFields("SwedishIncomeSupport", "annuityOutcomes", "programmeBenefits");
            RegisterAnnualFields("SwedishEducationFinance", "expenditure");
            RegisterAnnualFields("SwedishDisabilityAndWork", "labourForce");
            RegisterAnnualFields("SwedishDigitalInclusion", "homeAccess");
            RegisterAnnualFields("SwedishHealthEquity", "unmetNeeds");
            RegisterAnnualFields("SwedishJustice", "judgments", "hearingWork");
            RegisterAnnualFields("SwedishCourtPerformance", "priority", "youthCases", "pendingCases");
            RegisterAnnualFields("SwedishEnvironment", "networks");
            RegisterAnnualFields("SwedishHealth", "notifications");
            RegisterAnnualFields("SwedishHousing", "occupancy", "expenseItems", "incomeAfterHousing");
            RegisterAnnualFields("SwedishChildhood", "parentsAtWork", "livingSpace");
            RegisterAnnualFields("SwedishCommerce", "invoiceCurrencies");
            RegisterAnnualFields("SwedishWork", "workforce", "healthProblems");
            RegisterAnnualFields("SwedishDigital", "internetUse", "remoteSystems", "greenPurchasing", "webServices");
            RegisterAnnualFields("SwedishStudentFinance", "boarding", "retraining", "studyAbroad", "entrySupport", "schoolPayments");
            RegisterAnnualFields("SwedishEnvironmentalHealth", "homes", "noise", "hearing", "symptoms", "sun", "drinkingWater", "tobacco", "outdoors");
            RegisterAnnualFields("SwedishWeather", "extremes");
            RegisterAnnualFields("SwedishJustice", "appealDecisions");
            RegisterAnnualFields("SwedishCourtPerformance", "pendingAppeals");
            RegisterAnnualFields("SwedishFamilySupport", "sharedDays");
            RegisterAnnualFields("SwedishIncomeSupport", "firstAwards", "employerRelief");
            RegisterAnnualFields("SwedishPersonalAssistance", "paymentsByAge");
            RegisterAnnualFields("SwedishSchoolLife", "schoolwork", "wellbeing", "habits");
            RegisterAnnualFields("SwedishChildhood", "homeExperience", "adoptions", "familyBenefits", "lowIncome");
            RegisterAnnualFields("SwedishCulture", "youthParticipation");
            RegisterAnnualFields("SwedishHousing", "youthHousing");
            RegisterAnnualFields("SwedishEducation", "gradeAverages");
            RegisterAnnualFields("SwedishMigration", "labourMigration");
            RegisterAnnualFields("SwedishBusiness", "innovation");
            RegisterAnnualFields("SwedishDigital", "environmentalTools");
            RegisterAnnualFields("SwedishConsumerProducts", "pouches");
            RegisterAnnualFields("SwedishEnvironment", "collectionNetwork", "packaging", "nitrogenOxides");
            RegisterAnnualFields("SwedishAgriculture", "fertiliser", "nitrogen");
            RegisterAnnualFields("SwedishForestry", "assessments");
            RegisterAnnualFields("SwedishNature", "designations");
            RegisterAnnualFields("SwedishEnergy", "energyWithTransport");
            RegisterAnnualFields("SwedishEnvironmentalEconomy", "regionalOutput");
            RegisterAnnualFields("SwedishEconomy", "investment");
            RegisterAnnualFields("SwedishClimate", "consumptionTotal", "productUse");
            RegisterAnnualFields("SwedishHealthEquity", "mentalWellbeing", "healthByIncome", "medicalAccess", "diabetes");
            RegisterAnnualFields("SwedishLivingHabits", "activityLevels");
            RegisterAnnualFields("SwedishSocialConditions", "trust");
            RegisterAnnualFields("SwedishWork", "developerProfile", "occupationPay", "familyHours", "matching");
            RegisterAnnualFields("SwedishTransport", "registrations");
            RegisterAnnualFields("SwedishDemography", "marriageCalendar", "adoptions", "mortality");
            RegisterAnnualFields("SwedishEnvironmentalHealth", "childHealth", "childOutdoors", "childHousing", "schoolTravel");
            RegisterAnnualFields("SwedishStudentFinance", "schoolYearAid", "academicRetraining", "academicSchool", "academicFunding", "academicEntry");
            RegisterAnnualFields("SwedishCulture", "biographies");
            RegisterAnnualFields("SwedishStudentDebt", "annuityDebt", "schemeAssessments", "recoveryDebt");
            RegisterAnnualFields("SwedishAdultEducation", "programmeAdmissions", "programmeResults", "furtherStudy", "studyAssociations");
            RegisterAnnualFields("SwedishEnergy", "generationMix");
            RegisterAnnualFields("SwedishAgriculture", "historicalWinterWheat", "farmTenure");
            RegisterAnnualFields("SwedishElections", "votingAcrossElections");
            RegisterAnnualFields("SwedishHouseholdEconomy", "povertyIndicators");
            RegisterAnnualFields("SwedishWork", "workingConditions", "joblessness", "youthParticipation");
            RegisterAnnualFields("SwedishMaternalHealth", "antenatalParticipation");
            RegisterAnnualFields("SwedishHealth", "infectionNotifications");
            RegisterAnnualFields("SwedishHealthEquity", "trafficSleep");
            RegisterAnnualFields("SwedishSchoolLife", "breakfast", "pupilConfidence");
            RegisterAnnualFields("SwedishHousing", "winterReference", "apartmentMix", "rentSurvey");
            RegisterAnnualFields("SwedishPropertyMarket", "reassessment");
            RegisterAnnualFields("SwedishForestry", "treeDensity", "siteProductivity", "regeneration");
            RegisterAnnualFields("SwedishForestEcology", "woodHabitat", "vegetationLayers");
            RegisterAnnualFields("SwedishEnvironmentalHealth", "weeklySymptoms", "indoorHeat", "greenAccess");
            RegisterAnnualFields("SwedishClimate", "concernByEducation");
            RegisterAnnualFields("SwedishPublicAdministration", "serviceCosts");
            RegisterAnnualFields("SwedishPublicSafety", "crimeReports");
            RegisterAnnualFields("SwedishTransport", "roadAccess", "carsPerResident");
            RegisterAnnualFields("SwedishRegionalFinance", "operatingResults", "financialPosition", "productionCosts");
            RegisterAnnualFields("SwedishPublicAdministration", "regionalStaffing", "welfareEmployment");
            RegisterAnnualFields("SwedishEducation", "schoolRegister");
            RegisterAnnualFields("SwedishTransport", "specialTransport");
            RegisterAnnualFields("SwedishHealth", "healthFinancing", "cancerDeaths", "respiratorySeasons", "tobaccoHabits");
            RegisterAnnualFields("SwedishHospitalCare", "waitingTimes");
            RegisterAnnualFields("SwedishPrimaryCare", "responseTimes");
            RegisterAnnualFields("SwedishIncomeSupport", "sicknessBurden");
            RegisterAnnualFields("SwedishMaternalHealth", "infantSurvivalRates");
            RegisterAnnualFields("SwedishHealthEquity", "treatmentNeeds");
            RegisterAnnualFields("SwedishHousing", "homeProtection");
            RegisterAnnualFields("SwedishCulture", "leisureHabits");
            RegisterAnnualFields("SwedishCivilSociety", "politicalParticipation");
            RegisterAnnualFields("SwedishWork", "jobConditions");
            RegisterAnnualFields("SwedishPublicSafety", "safetySurvey");
            RegisterAnnualFields("SwedishMedicineSupply", "supplyNotices", "dentalPrescribing");
            RegisterAnnualFields("SwedishDentalCare", "dentalVisits", "childDentalHealth");
            RegisterAnnualFields("SwedishChildcare", "preschoolEnrolment", "afterSchoolEnrolment", "enrolledChildCosts");
            RegisterAnnualFields("SwedishChildhood", "placements");
            RegisterAnnualFields("SwedishElections", "turnoutReference", "womenOnCouncils");
            RegisterAnnualFields("SwedishPublicAdministration", "utilityInvestments");
            RegisterAnnualFields("SwedishTourism", "visitorPressure");
            RegisterAnnualFields("SwedishBusiness", "turnoverScale");
            RegisterAnnualFields("SwedishEnergy", "renewableCapacity", "energyUse");
            RegisterAnnualFields("SwedishNature", "culturalLandscapes");
            RegisterAnnualFields("SwedishArtsEducation", "artsStudents", "artsProgression");
            RegisterAnnualFields("SwedishCulture", "youthActivities");
            RegisterAnnualFields("SwedishDigital", "businessRobots");
            RegisterAnnualFields("SwedishHospitalCare", "clinicalStaffing", "specialistSpending", "specialistAdmissions", "jointReplacement");
            RegisterAnnualFields("SwedishPrimaryCare", "primarySpending");
            RegisterAnnualFields("SwedishConsumerProducts", "alcoholSales", "outletCounts");
            RegisterAnnualFields("SwedishLivingHabits", "recentDrinking", "gamblingProblems");
            RegisterAnnualFields("SwedishHealth", "tickBorneEncephalitis");
            RegisterAnnualFields("SwedishPublicAdministration", "procurementCoverage");
            RegisterAnnualFields("SwedishAdultEducation", "qualificationStatus", "languageStudy", "adultEnrolment", "vocationalTracks");
            RegisterAnnualFields("SwedishEducation", "graduateFollowUp", "adaptedStudents");
            RegisterAnnualFields("SwedishEducationFinance", "adultSpending");
            RegisterAnnualFields("SwedishDemography", "ageingPopulation", "migrationByAge");
            RegisterAnnualFields("SwedishHousing", "householdCounts", "residentialBuildings", "projectScale", "newRents");
            RegisterAnnualFields("SwedishChildhood", "parentCircumstances", "youthWelfareAccounts");
            RegisterAnnualFields("SwedishMigration", "asylumAges", "refugeeArrivals");
            RegisterAnnualFields("SwedishWork", "employmentByOrigin", "pensionerShares", "governmentPay");
            RegisterAnnualFields("SwedishLandUse", "urbanPopulation", "landAreas", "greenSpace", "buildingTotals", "islandPopulation");
            RegisterAnnualFields("SwedishElderCare", "careUserCosts");
            RegisterAnnualFields("SwedishDisabilitySupport", "supportAccounts", "participatingServices", "assistantStaffing");
            RegisterAnnualFields("SwedishSocialWork", "familyServiceFinance", "socialStaffing");
            RegisterAnnualFields("SwedishCulture", "cultureBudgets");
            RegisterAnnualFields("SwedishSocialAssistance", "benefitFamilies", "benefitCosts");
            RegisterAnnualFields("SwedishConsumerProducts", "beerOutlets");
            RegisterAnnualFields("SwedishSchoolLife", "pupilAlcohol");
            RegisterAnnualFields("SwedishLivingHabits", "tobaccoHabits", "drinkingRisk");
            RegisterAnnualFields("SwedishInternationalAwards", "sciencePrizes");
            RegisterAnnualFields("SwedishQualityOfLife", "wellbeingProfile");
            RegisterAnnualFields("SwedishPublicOpinion", "serviceOpinions", "safetyOpinions", "publicTrust");
            RegisterAnnualFields("SwedishEnvironment", "volatileCompounds");
            RegisterAnnualFields("SwedishAgriculture", "organicLand");
            RegisterAnnualFields("SwedishBusiness", "enterpriseBirths");
            RegisterAnnualFields("SwedishIncomeSupport", "annualSupport");
            RegisterAnnualFields("SwedishImmunisation", "childCoverage");
            RegisterAnnualFields("SwedishHouseholdEconomy", "persistentLowIncome");
            RegisterAnnualFields("SwedishHealth", "prescribingRates", "newDiagnoses", "avoidableMortality", "digitalCare");
            RegisterAnnualFields("SwedishElderCare", "surveyParticipants", "antibioticSurvey");
            RegisterAnnualFields("SwedishSocialConditions", "areaProfile");
            RegisterAnnualFields("SwedishEnvironmentalHealth", "airDisturbance", "neighbourhoodNoise");
            RegisterAnnualFields("SwedishLifeExpectancy", "lifeTable");
            RegisterAnnualFields("SwedishDemography", "populationAge", "dependency");
            RegisterAnnualFields("SwedishChildhood", "parentDistance");
            RegisterAnnualFields("SwedishMigration", "arrivalCohorts");
            RegisterAnnualFields("SwedishEducation", "educationEntry", "coordinatedResearch");
            RegisterAnnualFields("SwedishAdultEducation", "languageOutcomes");
            RegisterAnnualFields("SwedishHousing", "rentalVacancy", "constructionInputs", "frameMaterials");
            RegisterAnnualFields("SwedishLandUse", "railFootprint");
            RegisterAnnualFields("SwedishGovernmentAccounts", "consolidatedDebt");
            RegisterAnnualFields("SwedishEconomy", "priceMovements");
            RegisterAnnualFields("SwedishWork", "manualPay", "payParity", "staffShortfall", "labourBySchooling", "jobAttachment");
            RegisterAnnualFields("SwedishResearchAndDevelopment", "inHouseResearch", "externalResearch", "businessIntensity", "businessResearchActivity", "industryResearchers");
            RegisterAnnualFields("SwedishAccreditation", "vehicleRepair", "chemicalAnalysis", "systemCertification");
            RegisterAnnualFields("SwedishEducation", "staffTime", "subjectResults", "gradeDifferences", "programmeRoutes");
            RegisterAnnualFields("SwedishEducationFinance", "pupilCosts");
            RegisterAnnualFields("SwedishChildcare", "preschoolWork");
            RegisterAnnualFields("SwedishDisabilitySupport", "supportParticipation");
            RegisterAnnualFields("SwedishAssistiveTechnology", "wheelchairActivity");
            RegisterAnnualFields("SwedishNature", "coastalIndicators");
            RegisterAnnualFields("SwedishHealth", "cancerRates");
            RegisterAnnualFields("SwedishDentalCare", "toothHealth", "dentalResources");
            RegisterAnnualFields("SwedishSocialWork", "dependencyServices");
            RegisterAnnualFields("SwedishPublicAdministration", "programmeSpending");
            RegisterAnnualFields("SwedishWork", "unionsByContract", "unemploymentSpells", "weeklyCommitment", "remoteWork", "olderParticipation", "studyAndWork");
            RegisterAnnualFields("SwedishLivingHabits", "pupilSubstanceUse", "pupilSmoking");
            RegisterAnnualFields("SwedishHealthEquity", "weightStatus");
            RegisterAnnualFields("SwedishElderCare", "infectionPrevalence");
            RegisterAnnualFields("SwedishCulture", "collectionSizes", "libraryOperations");
            RegisterAnnualFields("SwedishHealth", "specificationCoverage", "alcoholDeaths", "careSpendingProfile");
            RegisterAnnualFields("SwedishDemography", "populationForecast", "ageProfile", "naturalChange");
            RegisterAnnualFields("SwedishFinance", "localAssets");
            RegisterAnnualFields("SwedishEducation", "adultAttainment");
            RegisterAnnualFields("SwedishElections", "turnoutGap");
            RegisterAnnualFields("SwedishEnvironment", "nearbyServices");
            RegisterAnnualFields("SwedishHospitalCare", "bedOccupancy", "strokeOutcomes");
            RegisterAnnualFields("SwedishHouseholdEconomy", "incomeVulnerability");
            RegisterAnnualFields("SwedishDigitalInclusion", "publicServiceUse", "identityUse", "generativeAdoption");
            RegisterAnnualFields("SwedishCommerce", "onlineOrders");
            RegisterAnnualFields("SwedishLivingHabits", "pupilNicotine", "earlyDrinking");
            RegisterAnnualFields("SwedishElderCare", "olderPatientOutcomes", "careWorkExtent");
            RegisterAnnualFields("SwedishAdultEducation", "coursePassRates");
            RegisterAnnualFields("SwedishWork", "graduateMatch");
            RegisterAnnualFields("SwedishRegionalFinance", "regionalEquity");
            RegisterAnnualFields("SwedishChildcare", "openProvision");
            RegisterAnnualFields("SwedishDisabilitySupport", "communitySupport");
            RegisterAnnualFields("SwedishConnectivity", "speedTests");
            RegisterAnnualFields("SwedishSchoolLife", "teacherTrust", "familyTrust");
            RegisterAnnualFields("SwedishPrimaryCare", "healthCentreRatings");
            RegisterAnnualFields("SwedishBusiness", "innovationActivity");
            RegisterAnnualFields("SwedishDigital", "businessApplications", "dataMethods", "digitalMarketing", "staffTechnology");
            RegisterAnnualFields("SwedishResearchAndDevelopment", "patentDocuments");
            RegisterAnnualFields("SwedishSport", "youthParticipation", "clubSports", "clubGrants");
            RegisterAnnualFields("SwedishPublicAdministration", "staffAbsence", "staffHours");
            RegisterAnnualFields("SwedishWork", "employerPay");
            RegisterAnnualFields("SwedishHouseholdEconomy", "incomeByAge");
            RegisterAnnualFields("SwedishTaxation", "localRates");
            RegisterAnnualFields("SwedishIncomeSupport", "compensatedDays");
            RegisterAnnualFields("SwedishFamilySupport", "benefitDays");
            RegisterAnnualFields("SwedishDebtEnforcement", "adultDebt");
            RegisterAnnualFields("SwedishMigration", "establishmentOutcomes", "refugeeParticipation");
            RegisterAnnualFields("SwedishHousing", "housingOutput", "firstRents");
            RegisterAnnualFields("SwedishTransport", "carTravel");
            RegisterAnnualFields("SwedishAgriculture", "grassland");
            RegisterAnnualFields("SwedishElderCare", "careServiceCosts", "medicinesAtHome");
            RegisterAnnualFields("SwedishEnvironment", "collectedWaste", "peatRights");
            RegisterAnnualFields("SwedishBusiness", "businessServiceRatings");
            RegisterAnnualFields("SwedishPublicSafety", "ambulanceAlarms");
            RegisterAnnualFields("SwedishInjuryPrevention", "fallAdmissionRates");
            RegisterAnnualFields("SwedishHealth", "respiratoryDeaths", "unmetNeeds");
            RegisterAnnualFields("SwedishLivingHabits", "weeklyActivity");
            RegisterAnnualFields("SwedishImmunisation", "childhoodDoses");
            RegisterAnnualFields("SwedishEnvironmentalHealth", "summerHeat", "sleepDisruption");
            RegisterAnnualFields("SwedishStudentFinance", "absenceWithdrawals");
            RegisterAnnualFields("SwedishPropertyMarket", "farmAssessments");
            RegisterAnnualFields("SwedishChildhood", "childResourcesSurvey");
            RegisterAnnualFields("SwedishForestry", "treePopulation", "forestBiomass", "timberBalance", "harvestMethods", "thinningNeeds");
            RegisterAnnualFields("SwedishForestEcology", "decayingWood");
            RegisterAnnualFields("SwedishLandUse", "forestLand");
            RegisterAnnualFields("SwedishMarineWildlife", "porpoiseSurvey", "seabedSurvey");
            RegisterAnnualFields("SwedishEnvironment", "batteryFlows", "equipmentFlows", "packagingHistory", "regionalPurchases");
            RegisterAnnualFields("SwedishElections", "firstTimeElectorate", "turnoutSurvey", "parliamentSeats", "parliamentaryCandidates");
            RegisterAnnualFields("SwedishResearchAndDevelopment", "researchBudget");
            RegisterAnnualFields("SwedishBusiness", "innovationSpending");
            RegisterAnnualFields("SwedishEducation", "leaverSurvey", "teachingCredentials", "secondaryRoll", "residentCompletion", "eligibilityTiming", "graduateGrades", "adaptedCapacity", "afterSchool");
            RegisterAnnualFields("SwedishStudentFinance", "apprenticePayments", "schoolGrants", "careerFunding", "studyPayments");
            RegisterAnnualFields("SwedishSchoolLife", "onlineContact", "bullyingFrequency", "schoolSymptoms");
            RegisterAnnualFields("SwedishElderCare", "homeHelpCoverage", "medicineBurden");
            RegisterAnnualFields("SwedishDemography", "olderAgeShares", "birthRates");
            RegisterAnnualFields("SwedishMigration", "receptionPlaces");
            RegisterAnnualFields("SwedishEnergy", "energyPerResident", "powerInterruptions");
            RegisterAnnualFields("SwedishFinance", "localRevenue");
            RegisterAnnualFields("SwedishHealth", "heartAttackRates", "diabetesChecks", "finalWeek");
            RegisterAnnualFields("SwedishHospitalCare", "careAccessSurvey", "colonSurgery", "strokeFollowUp");
            RegisterAnnualFields("SwedishWater", "morrumFlow", "niemiselFlow");
            RegisterAnnualFields("SwedishAgriculture", "farmHoldings", "dairyHerd", "dairyOperations", "dairyFinances");
            RegisterAnnualFields("SwedishEconomy", "grainTrade", "coffeeImports");
            RegisterAnnualFields("SwedishLeadership", "privateManagement", "publicManagement", "boardMembership");
            RegisterAnnualFields("SwedishEducation", "professorships", "adultEducationLevels");
            RegisterAnnualFields("SwedishWork", "unionActivity", "registeredJobseekers");
            RegisterAnnualFields("SwedishElections", "firstElection", "nomineeOrigins", "councilChairs", "partyActivity");
            RegisterAnnualFields("SwedishStudentFinance", "overseasStudy", "domesticAid");
            RegisterAnnualFields("SwedishHealth", "tbeByOrigin", "hepatitisReports", "msMonitoring");
            RegisterAnnualFields("SwedishPublicAdministration", "regionalAge", "technicalWorkforce");
            RegisterAnnualFields("SwedishDemography", "singleLiving");
            RegisterAnnualFields("SwedishHouseholdEconomy", "capitalGains");
            RegisterAnnualFields("SwedishPublicSafety", "reportedHarm");
            RegisterAnnualFields("SwedishHealthEquity", "foregoneCare");
            RegisterAnnualFields("SwedishElderCare", "careEmployment", "homeHelpStaffing");
            RegisterAnnualFields("SwedishDisabilitySupport", "assistanceFlows");
            RegisterAnnualFields("SwedishRegionalFinance", "regionalCosts", "regionTax");
            RegisterAnnualFields("SwedishFinance", "localResilience");
            RegisterAnnualFields("SwedishTransport", "earlierCarTravel");
            RegisterAnnualFields("SwedishHospitalCare", "strokeInterventions", "coronaryCare", "cancerInterventions");
            RegisterAnnualFields("SwedishWater", "finngrundetWaves", "norrbynWater");
            RegisterAnnualFields("SwedishHealth", "summerInfections", "salmonellaOrigins");
            RegisterAnnualFields("SwedishWork", "labourForceProfile", "partTimeWork", "wageGeography");
            RegisterAnnualFields("SwedishFamilySupport", "paidLeave");
            RegisterAnnualFields("SwedishBusiness", "ownersByIndustry");
            RegisterAnnualFields("SwedishHigherEducation", "universityTotals");
            RegisterAnnualFields("SwedishCulture", "youthCulture");
            RegisterAnnualFields("SwedishLifeExpectancy", "lifeAfterRetirement");
            RegisterAnnualFields("SwedishHouseholdEconomy", "adultIncome");
            RegisterAnnualFields("SwedishChildcare", "teacherLicensing", "careCostsPerChild");
            RegisterAnnualFields("SwedishElderCare", "residentialCoverage", "nursingAtHome", "careFeedback");
            RegisterAnnualFields("SwedishHospitalCare", "cancerPathways", "youthAdmissions");
            RegisterAnnualFields("SwedishDentalCare", "dentalCosts");
            RegisterAnnualFields("SwedishTransport", "carFuelOptions");
            RegisterAnnualFields("SwedishHousing", "evictionImpact");
            RegisterAnnualFields("SwedishDisabilitySupport", "individualSupport");
            RegisterAnnualFields("SwedishWeather", "snowObservations", "heavyRain");
            RegisterAnnualFields("SwedishEnergy", "januaryPower", "januaryContracts", "buildingConsumption");
            RegisterAnnualFields("SwedishTransport", "januaryVehicles");
            RegisterAnnualFields("SwedishEconomy", "januaryPrices");
            RegisterAnnualFields("SwedishCommerce", "januaryTrade");
            RegisterAnnualFields("SwedishFinance", "januaryBorrowing");
            RegisterAnnualFields("SwedishWork", "januaryPay");
            RegisterAnnualFields("SwedishIncomeSupport", "labourForceAbsence");
            RegisterAnnualFields("SwedishLifeExpectancy", "activeYears");
            RegisterAnnualFields("SwedishConsumerProducts", "alcoholPurchasing");
            RegisterAnnualFields("SwedishImmunisation", "registerCoverage");
            RegisterAnnualFields("SwedishSchoolLife", "schoolHealth");
            RegisterAnnualFields("SwedishEducation", "gradeNineEligibility", "testComparisons");
            RegisterAnnualFields("SwedishAdultEducation", "languageCourseExits");
            RegisterAnnualFields("SwedishElections", "firstTimeVoters");
            RegisterAnnualFields("SwedishLandUse", "countyFrame");
            RegisterAnnualFields("SwedishDemography", "skaneOutlook", "januaryPopulation");
            RegisterAnnualFields("SwedishEnergy", "supplierChanges", "januaryTransfers", "dieselSupply");
            RegisterAnnualFields("SwedishFinance", "monetaryGrowth", "mortgageTerms", "greenDebt");
            RegisterAnnualFields("SwedishGovernmentAccounts", "decemberDebt");
            RegisterAnnualFields("SwedishPublicOpinion", "mayOpinions");
            RegisterAnnualFields("SwedishEconomy", "januaryInflation");
            RegisterAnnualFields("SwedishPropertyMarket", "januaryHouseSales");
            RegisterAnnualFields("SwedishCommerce", "tradeWindows");
            RegisterAnnualFields("SwedishHouseholdEconomy", "januaryConsumption");
            RegisterAnnualFields("SwedishWork", "januaryPublicPay");
            RegisterAnnualFields("SwedishElderCare", "homeCareIntensity");
            RegisterAnnualFields("SwedishSocialWork", "custodySupport");
            RegisterAnnualFields("SwedishPrimaryCare", "clinicRatings");
            RegisterAnnualFields("SwedishHospitalCare", "psychiatryWaitingTimes", "cancerNursing");
            RegisterAnnualFields("SwedishTransport", "transportOpinions");
            RegisterAnnualFields("SwedishEnvironment", "umeaCollection");
            RegisterAnnualFields("SwedishTransport", "malmoNetwork");
            RegisterAnnualFields("SwedishEconomy", "fourthQuarterGrowth");
            RegisterAnnualFields("SwedishHouseholdEconomy", "fourthQuarterSaving");
            RegisterAnnualFields("SwedishBusiness", "fourthQuarterCapacity");
            RegisterAnnualFields("SwedishHousing", "fourthQuarterPermits");
            RegisterAnnualFields("SwedishPropertyMarket", "fourthQuarterPurchases");
            RegisterAnnualFields("SwedishWork", "secondQuarterVacancies");
            RegisterAnnualFields("SwedishEnergy", "fourthQuarterGas");
            RegisterAnnualFields("SwedishFinance", "fourthQuarterFunds", "fourthQuarterExternalBalance", "fourthQuarterLoanQuality");
            RegisterAnnualFields("SwedishGovernmentAccounts", "fourthQuarterDebt", "fourthQuarterBudget");
            RegisterAnnualFields("SwedishStudentFinance", "boardingByHalf", "retrainingByHalf", "schoolAidByHalf", "studentPayments", "autumnParticipation");
            RegisterAnnualFields("SwedishHealth", "tbeBySex", "infantSurvival", "diabetesRegistration", "mentalDistress");
            RegisterAnnualFields("SwedishLivingHabits", "weeklyExercise");
            RegisterAnnualFields("SwedishFinance", "decemberOwnership");
            RegisterAnnualFields("SwedishWork", "autumnTraining");
            RegisterAnnualFields("SwedishPublicAdministration", "dataOpenness");
            RegisterAnnualFields("SwedishCulture", "centralLibrary", "playgroundMaps");
            RegisterAnnualFields("SwedishHousing", "yearEndBuildingCosts", "fourthQuarterApprovals");
            RegisterAnnualFields("SwedishWork", "fourthQuarterYouth", "quarterlyMatching", "surveyWork");
            RegisterAnnualFields("SwedishCommerce", "fourthQuarterServices");
            RegisterAnnualFields("SwedishNonLifeInsurance", "quarterlyInsurance");
            RegisterAnnualFields("SwedishBusiness", "yearEndCorporateAssets", "fourthQuarterMargins");
            RegisterAnnualFields("SwedishHouseholdEconomy", "incomeComparisons", "hardshipTrends");
            RegisterAnnualFields("SwedishHealth", "dispensingTrends", "seasonalMortality");
            RegisterAnnualFields("SwedishLifeExpectancy", "remainingLife");
            RegisterAnnualFields("SwedishMaternalHealth", "earlyPregnancy");
            RegisterAnnualFields("SwedishElections", "generalElections");
            RegisterAnnualFields("SwedishEnergy", "januaryDemand");
            RegisterAnnualFields("SwedishDemography", "migrationBalance");
            RegisterAnnualFields("SwedishEconomy", "productionPerResident");
            RegisterAnnualFields("SwedishEducationFinance", "schoolFunding");
            RegisterAnnualFields("SwedishWork", "nationalOutlook", "decemberPayroll", "decemberAbsence");
            RegisterAnnualFields("SwedishHousing", "decemberConstruction");
            RegisterAnnualFields("SwedishFinance", "decemberLending");
            RegisterAnnualFields("SwedishEnergy", "decemberVehicleGas");
            RegisterAnnualFields("SwedishCommerce", "decemberTradeVolumes");
            RegisterAnnualFields("SwedishEconomy", "decemberOutput", "decemberInflation");
            RegisterAnnualFields("SwedishFamilySupport", "decemberCare");
            RegisterAnnualFields("SwedishPersonalAssistance", "decemberAssistance");
            RegisterAnnualFields("SwedishPrevention", "schoolPolicies", "retailChecks", "supervisionStaff");
            RegisterAnnualFields("SwedishEnvironmentalHealth", "greenSpaceByArea", "summerHeatByArea");
            RegisterAnnualFields("SwedishFinance", "yearEndFundSaving", "fourthQuarterCurrentAccount", "yearEndPosition", "fourthQuarterPremiums");
            RegisterAnnualFields("SwedishEconomy", "fourthQuarterProductivity", "decemberProducerPrices");
            RegisterAnnualFields("SwedishEnergy", "fourthQuarterEnergy", "fourthQuarterHeat");
            RegisterAnnualFields("SwedishClimate", "householdAirEmissions");
            RegisterAnnualFields("SwedishWork", "springStaffing");
            RegisterAnnualFields("SwedishPublicOpinion", "mayTurnoutPlans");
            RegisterAnnualFields("SwedishStudentFinance", "countyStudyAid");
            RegisterAnnualFields("SwedishStudentDebt", "countyBorrowers");
            RegisterAnnualFields("SwedishSchoolLife", "schoolStressByArea");
            RegisterAnnualFields("SwedishEnvironmentalHealth", "childGreenSpace");
            RegisterAnnualFields("SwedishPublicAdministration", "landskronaInvoices");
            RegisterAnnualFields("SwedishDigital", "workplaceAi", "workplaceCloud");
            RegisterAnnualFields("SwedishEducation", "gradeNineLanguages", "comprehensiveSchoolRoll", "schoolMap");
            RegisterAnnualFields("SwedishTransport", "parkingMap");
            RegisterAnnualFields("SwedishLivingHabits", "countyExercise");
            RegisterAnnualFields("SwedishHealth", "countyStress");
            RegisterAnnualFields("SwedishDentalCare", "countyDentalCosts");
            RegisterAnnualFields("SwedishHealthEquity", "dailyDifficulties");
            RegisterAnnualFields("SwedishHousing", "annualRentMovement", "yearEndConstruction");
            RegisterAnnualFields("SwedishPropertyMarket", "yearEndHousePrices");
            RegisterAnnualFields("SwedishEconomy", "historicPriceLevels");
            RegisterAnnualFields("SwedishHospitalCare", "countyReadmissions");
            RegisterAnnualFields("SwedishPublicAdministration", "localAudit");
            RegisterAnnualFields("SwedishFood", "oatComposition");
            RegisterAnnualFields("SwedishWater", "lakeFish");
            RegisterAnnualFields("SwedishChildhood", "familiesWithChildren");
            RegisterAnnualFields("SwedishLeadership", "agencyBoards");
            RegisterAnnualFields("SwedishGovernmentAccounts", "securityFunds", "protectionBudget");
            RegisterAnnualFields("SwedishEducationFinance", "schoolBudget");
            RegisterAnnualFields("SwedishSocialWork", "treatmentCosts");
            RegisterAnnualFields("SwedishRegionalFinance", "regionalMargins");
            RegisterAnnualFields("SwedishPublicOpinion", "contactExperience");
            RegisterAnnualFields("SwedishCulture", "digitalBorrowing");
            RegisterAnnualFields("SwedishStudentFinance", "overseasAid");
            RegisterAnnualFields("SwedishElderCare", "countyAntibiotics");
            RegisterAnnualFields("SwedishAgriculture", "berryHarvest", "farmOutput");
            RegisterAnnualFields("SwedishBusiness", "incomeShares");
            RegisterAnnualFields("SwedishWork", "jobQuality");
            RegisterAnnualFields("SwedishJustice", "guardianship");
            RegisterAnnualFields("SwedishElections", "voterGroups");
            RegisterAnnualFields("SwedishStudentFinance", "countyTransitionAid");
            RegisterAnnualFields("SwedishElderCare", "countyCareSurvey");
            RegisterAnnualFields("SwedishEnergy", "energySupply", "heatSources");
            RegisterAnnualFields("SwedishAdultEducation", "studyCircles");
            RegisterAnnualFields("SwedishResearchAndDevelopment", "researchFundingShare");
            RegisterAnnualFields("SwedishTourism", "lodging");
            RegisterAnnualFields("SwedishPublicOpinion", "libraryRatings");
            RegisterAnnualFields("SwedishStudentDebt", "repaymentReductions");
            RegisterAnnualFields("SwedishMedicineSupply", "quarterlyDentalRates");
            RegisterAnnualFields("SwedishMaternalHealth", "infantMortalityRates");
            RegisterAnnualFields("SwedishWork", "youthExclusion");
            RegisterAnnualFields("SwedishCommerce", "foodTrade");
            RegisterAnnualFields("SwedishBusiness", "publicCompanyTurnover");
            RegisterAnnualFields("SwedishEconomy", "industryProduction");
            RegisterAnnualFields("SwedishEnergy", "householdPowerCosts");
            RegisterAnnualFields("SwedishFinance", "portfolioHoldings");
            RegisterAnnualFields("SwedishWater", "nutrientRemoval");
            RegisterAnnualFields("SwedishHouseholdEconomy", "povertyRiskByBirthplace");
            RegisterAnnualFields("SwedishEducationFinance", "schoolExpenditure");
            RegisterAnnualFields("SwedishPublicAdministration", "regionalExpenditure");
            RegisterAnnualFields("SwedishHousing", "apartmentProduction");
            RegisterAnnualFields("SwedishStudentDebt", "openingDebtByRegistration");
            RegisterAnnualFields("SwedishStudentFinance", "studyRegistration");
            RegisterAnnualFields("SwedishTransport", "decemberRegistrations");
            RegisterAnnualFields("SwedishPropertyMarket", "holidayHomesSold");
            RegisterAnnualFields("SwedishLandUse", "transportFootprint");
            RegisterAnnualFields("SwedishFinance", "decemberDebtHoldings");
            RegisterAnnualFields("SwedishElections", "europeanParticipation");
            RegisterAnnualFields("SwedishIncomeSupport", "housingReviews", "occupationalAbsence", "decemberAnnuities", "decemberCareAllowance");
            RegisterAnnualFields("SwedishPersonalAssistance", "firstAwardsBySex");
            RegisterAnnualFields("SwedishEnergy", "decemberFuelDeliveries");
            RegisterAnnualFields("SwedishHouseholdEconomy", "disposableIncomeShares");
            RegisterAnnualFields("SwedishEnvironment", "boardProduction");
            RegisterAnnualFields("SwedishMarineWildlife", "sealSamples");
            RegisterAnnualFields("SwedishAdultEducation", "graduateEmployment");
            RegisterAnnualFields("SwedishLandUse", "settlementPopulation");
            RegisterAnnualFields("SwedishDigitalInclusion", "onlineForms");
            RegisterAnnualFields("SwedishBusiness", "serviceMargins");
            RegisterAnnualFields("SwedishAgriculture", "livestockTotals");
            RegisterAnnualFields("SwedishTourism", "hotelSeason");
            RegisterAnnualFields("SwedishChildhood", "childSeparation");
            RegisterAnnualFields("SwedishWork", "householdEmployment");
            RegisterAnnualFields("SwedishMigration", "settlementWork");
            RegisterAnnualFields("SwedishHousing", "dwellingSize");
            RegisterAnnualFields("SwedishHigherEducation", "doctoralWork");
            RegisterAnnualFields("SwedishCommerce", "historicalGoodsTrade");
            RegisterAnnualFields("SwedishMedicineSupply", "safetyLetters");
            RegisterAnnualFields("SwedishHealth", "campylobacterOrigins");
            RegisterAnnualFields("SwedishHouseholdEconomy", "householdBudget");
            RegisterAnnualFields("SwedishTaxation", "personalTaxes");
            RegisterAnnualFields("SwedishGovernmentAccounts", "regionalFinances");
            RegisterAnnualFields("SwedishWork", "nationalPayroll", "publicBasePay", "privatePay");
            RegisterAnnualFields("SwedishEnergy", "reserveEnergy");
            RegisterAnnualFields("SwedishHealth", "dentalAllowance");
            RegisterAnnualFields("SwedishFamilySupport", "childAllowanceChange");
            RegisterAnnualFields("SwedishEconomy", "tradePrices");
            RegisterAnnualFields("SwedishCommerce", "tradeVolume");
            RegisterAnnualFields("SwedishDigital", "onlineTurnoverShare");
            RegisterAnnualFields("SwedishLandUse", "designatedInterests");
            RegisterAnnualFields("SwedishResearchAndDevelopment", "universitySpending", "universityResearchTime");
            RegisterAnnualFields("SwedishHousing", "householdBreakdown", "apartmentMeasurements");
            RegisterAnnualFields("SwedishMigration", "newCitizens");
            RegisterAnnualFields("SwedishCulture", "heritageCoverage", "regionalArt");
            RegisterAnnualFields("SwedishHealth", "careLocations");
            RegisterAnnualFields("SwedishBusiness", "innovationLocations");
            RegisterAnnualFields("SwedishHousing", "flatConstruction");
            RegisterAnnualFields("SwedishFinance", "sectorBalanceSummary");
            RegisterAnnualFields("SwedishEconomy", "priceBaseAmounts");
            RegisterAnnualFields("SwedishPublicAdministration", "innovationPractice");
            RegisterAnnualFields("SwedishDemography", "vitalRates");
            RegisterAnnualFields("SwedishPublicAdministration", "inquiryDocuments");
            RegisterAnnualFields("SwedishTransport", "maritimeCredentials");
            RegisterAnnualFields("SwedishDebtEnforcement", "restructuringDecisions", "attachmentAllowances");
            RegisterAnnualFields("SwedishIncomeSupport", "sicknessAtWork");
            RegisterAnnualFields("SwedishElections", "parliamentarySurvey");
            RegisterAnnualFields("SwedishWork", "quarterlySickness");
            RegisterAnnualFields("SwedishBusiness", "industrialOrderBook");
            RegisterAnnualFields("SwedishTourism", "summerLodging");
            RegisterAnnualFields("SwedishGovernmentAccounts", "socialFundBudget");
            RegisterAnnualFields("SwedishTransport", "registrationEvents");
            RegisterAnnualFields("SwedishDebtEnforcement", "vehicleTaxDebt");
            RegisterAnnualFields("SwedishPublicOpinion", "preferenceParticipation");
            RegisterAnnualFields("SwedishElections", "parliamentComposition");
            RegisterAnnualFields("SwedishAgriculture", "southernPlainsEquipment", "historicalFarmOutput");
            RegisterAnnualFields("SwedishDigital", "dataTransactions");
            RegisterAnnualFields("SwedishFinance", "decemberLoanRates");
            RegisterAnnualFields("SwedishCommerce", "firstQuarterServices");
            RegisterAnnualFields("SwedishWork", "unusedCapacity", "overtimeAtWork", "firstQuarterHiring", "employmentConditions");
            RegisterAnnualFields("SwedishHigherEducation", "professionalDegrees");
            RegisterAnnualFields("SwedishAdultEducation", "graduateSurvey");
            RegisterAnnualFields("SwedishHouseholdEconomy", "weeklyFoodSpending", "incomeTotals");
            RegisterAnnualFields("SwedishDemography", "birthplaceTotals");
            RegisterAnnualFields("SwedishWork", "decemberJobs", "industrySalaries");
            RegisterAnnualFields("SwedishFinance", "decemberCredit", "decemberPortfolios");
            RegisterAnnualFields("SwedishHousing", "housingCostPressure");
            RegisterAnnualFields("SwedishAdultEducation", "folkSchoolTransitions");
            RegisterAnnualFields("SwedishDigital", "technologyPurchases");
            RegisterAnnualFields("SwedishIncomeSupport", "compensationBySex");
            RegisterAnnualFields("SwedishHealthEquity", "weightPrevalence");
            RegisterAnnualFields("SwedishMedicineSupply", "dentalAntibioticYear");
            RegisterAnnualFields("SwedishHealth", "decemberAntibiotics");
            RegisterAnnualFields("SwedishTransport", "newPassengerCars");
            RegisterAnnualFields("SwedishWeather", "dailyMeanThresholds");
            RegisterAnnualFields("SwedishIncomeSupport", "decemberAwardRates");
            RegisterAnnualFields("SwedishFamilySupport", "decemberParentalBenefit");
            RegisterAnnualFields("SwedishLandUse", "shorelinePressure");
            RegisterAnnualFields("SwedishHousing", "apartmentChanges", "newApartmentPrices", "residentsByHousing");
            RegisterAnnualFields("SwedishBusiness", "decemberIndustry");
            RegisterAnnualFields("SwedishEconomy", "producerPriceBenchmarks", "decemberGoodsTrade");
            RegisterAnnualFields("SwedishFinance", "decemberBusinessCredit");
            RegisterAnnualFields("SwedishWork", "centralEmployment", "staffShortageEstimate");
            RegisterAnnualFields("SwedishMigration", "receptionEmployment", "newResidentOutcomes");
            RegisterAnnualFields("SwedishArtsEducation", "artsCourseOutcomes");
            RegisterAnnualFields("SwedishIncomeSupport", "decemberDisabilityPayments", "grossSicknessBySex");
            RegisterAnnualFields("SwedishHealth", "winterReports", "satisfactionScores");
            RegisterAnnualFields("SwedishHouseholdEconomy", "christmasFoodSpending", "twoYearInequality");
            RegisterAnnualFields("SwedishLandUse", "recreationLand");
            RegisterAnnualFields("SwedishWork", "nationalPay", "contractedWeek", "joblessWeeks");
            RegisterAnnualFields("SwedishElections", "parliamentaryTurnover");
            RegisterAnnualFields("SwedishWeather", "annualSunshine");
            RegisterAnnualFields("SwedishDisabilitySupport", "activityPlanning");
            RegisterAnnualFields("SwedishGovernmentAccounts", "purchasedCare");
            RegisterAnnualFields("SwedishEconomy", "decemberPriceChanges", "historicalTradePrices", "producerInvestment");
            RegisterAnnualFields("SwedishHousing", "houseReassessment");
            RegisterAnnualFields("SwedishHouseholdEconomy", "selfSufficiency");
            RegisterAnnualFields("SwedishEducation", "graduateTransitions");
            RegisterAnnualFields("SwedishDemography", "populationAndArea");
            RegisterAnnualFields("SwedishMigration", "asylumByHalf");
            RegisterAnnualFields("SwedishWater", "springDischarge");
            RegisterAnnualFields("SwedishEnvironment", "waterMonitoringNetwork");
            RegisterAnnualFields("SwedishPublicOpinion", "libraryUncertainty");
            RegisterAnnualFields("SwedishWork", "recruitmentResults", "openingsByAvailability", "industryWorkVolume");
            RegisterAnnualFields("SwedishResearchAndDevelopment", "researchWorkBySex", "publicResearchOrders", "historicalResearchByPerformer");
            RegisterAnnualFields("SwedishHousing", "apartmentOperatingCosts");
            RegisterAnnualFields("SwedishEconomy", "productivityContributions");
            RegisterAnnualFields("SwedishElections", "regionalAssignments", "youngMemberTerms");
            RegisterAnnualFields("SwedishWeather", "julyTemperatures");
            RegisterAnnualFields("SwedishBusiness", "foodServiceEntries");
            RegisterAnnualFields("SwedishHousing", "evictionActivity", "rentRevision");
            RegisterAnnualFields("SwedishIncomeSupport", "decemberInjuryRecipients");
            RegisterAnnualFields("SwedishAdultEducation", "courseEntrants", "drivingInstructorOutcomes", "trainingSchedule");
            RegisterAnnualFields("SwedishEducation", "schoolSupport");
            RegisterAnnualFields("SwedishWork", "payByQualification", "studentUnemployment", "availableWorkers", "weeklyAbsence");
            RegisterAnnualFields("SwedishTaxation", "taxCapacity");
            RegisterAnnualFields("SwedishHouseholdEconomy", "householdPurchases");
            RegisterAnnualFields("SwedishEconomy", "housingInvestment", "historicExpenditure");
            RegisterAnnualFields("SwedishDebtEnforcement", "refundSeizures");
            RegisterAnnualFields("SwedishTransport", "localFleet");
            RegisterAnnualFields("SwedishHousing", "localDwellingStock", "buildingPermits");
            RegisterAnnualFields("SwedishAgriculture", "dairyAndEggs");
            RegisterAnnualFields("SwedishEconomy", "historicalOutput");
            RegisterAnnualFields("SwedishResearchAndDevelopment", "researchResources");
            RegisterAnnualFields("SwedishPublicOpinion", "mayResponses");
            RegisterAnnualFields("SwedishWork", "statePay", "historicalPaySpread", "contractMembership", "extraWork", "absenceProfile", "youthExperience", "staffCourseTiming", "graduateJobFit");
            RegisterAnnualFields("SwedishTaxation", "reportedPayroll");
            RegisterAnnualFields("SwedishEducation", "gradeNineSupport");
            RegisterAnnualFields("SwedishAdultEducation", "longCourseFollowUp", "adultStudyMotives");
            RegisterAnnualFields("SwedishHigherEducation", "studentPressures", "courseCredits");
            RegisterAnnualFields("SwedishWater", "motalaLevels");
            RegisterAnnualFields("SwedishEnergy", "winterContracts");
            RegisterAnnualFields("SwedishFamilySupport", "firstYearLeave");
            RegisterAnnualFields("SwedishTaxation", "nordicTravel");
            RegisterAnnualFields("SwedishIncomeSupport", "countySickness");
            RegisterAnnualFields("SwedishDemography", "countyMobility");
            RegisterAnnualFields("SwedishEducation", "countyEligibility");
            RegisterAnnualFields("SwedishLifeExpectancy", "countyLifeAtBirth");
            RegisterAnnualFields("SwedishWork", "countyCommuting", "historicalEarnings", "businessVacancyCounts");
            RegisterAnnualFields("SwedishCivilSociety", "countyAssociations");
            RegisterAnnualFields("SwedishPropertyMarket", "farmLandValues", "countyTitles");
            RegisterAnnualFields("SwedishAgriculture", "cropAreaHistory");
            RegisterAnnualFields("SwedishLandUse", "countyCoasts");
            RegisterAnnualFields("SwedishElections", "countyBallots");
            RegisterAnnualFields("SwedishHouseholdEconomy", "incomeByResidence");
            RegisterAnnualFields("SwedishBusiness", "enterpriseScale");
            RegisterAnnualFields("SwedishHigherEducation", "universityHours");
            RegisterAnnualFields("SwedishIncomeSupport", "noticeProcessing");
            RegisterAnnualFields("SwedishHousing", "housingTransfers");
            RegisterAnnualFields("SwedishTaxation", "taxBaseComparison");
            RegisterAnnualFields("SwedishLandUse", "localityGreenAccess", "uppsalaFloorAreas", "compareLocalityDensity");
            RegisterAnnualFields("SwedishNature", "urbanProtection");
            RegisterAnnualFields("SwedishDemography", "urbanAgeGroups");
            RegisterAnnualFields("SwedishWork", "urbanWorkplaces", "countyActivity", "payAcrossOccupations");
            RegisterAnnualFields("SwedishCommerce", "retailDistricts");
            RegisterAnnualFields("SwedishBusiness", "enterpriseAssets", "enterpriseProduction");
            RegisterAnnualFields("SwedishEnergy", "countyEndUse");
            RegisterAnnualFields("SwedishHouseholdEconomy", "incomeThresholds");
            RegisterAnnualFields("SwedishLifeExpectancy", "laterLife");
            RegisterAnnualFields("SwedishTransport", "assistedJourneys");
            RegisterAnnualFields("SwedishResearchAndDevelopment", "researchWorkforce");
            RegisterAnnualFields("SwedishPropertyMarket", "housePurchases");
            RegisterAnnualFields("SwedishHigherEducation", "graduateFirstYear");
            RegisterAnnualFields("SwedishElections", "councilPreferenceVotes");
            RegisterAnnualFields("SwedishEnergy", "reserveCapacity");
            RegisterAnnualFields("SwedishIncomeSupport", "sicknessStarts", "housingPayments");
            RegisterAnnualFields("SwedishTaxation", "travelAllowances");
            RegisterAnnualFields("SwedishEconomy", "consumerPriceLevels", "foodPrices", "nationalSaving", "regionalGrowth");
            RegisterAnnualFields("SwedishCommerce", "cerealTrade");
            RegisterAnnualFields("SwedishFinance", "financialPositions");
            RegisterAnnualFields("SwedishHouseholdEconomy", "countyIncome", "householdBudgets");
            RegisterAnnualFields("SwedishEnvironmentalEconomy", "transportIndustryEmissions");
            RegisterAnnualFields("SwedishHousing", "apartmentRents");
            RegisterAnnualFields("SwedishMigration", "firstMoves");
            RegisterAnnualFields("SwedishEducation", "afterUpperSecondary");
            RegisterAnnualFields("SwedishAdultEducation", "vocationalDemand");
            RegisterAnnualFields("SwedishWork", "hiringDelays", "trainingDays");
            RegisterAnnualFields("SwedishFood", "foodDeliveries");
            RegisterAnnualFields("SwedishAgriculture", "farmWorkforce");
            RegisterAnnualFields("SwedishEconomy", "meatTrade");
            RegisterAnnualFields("SwedishNationalWealth", "fixedAssetValues");
            RegisterAnnualFields("SwedishCivilSociety", "civilSocietyFlows");
            RegisterAnnualFields("SwedishTaxation", "taxableEarnings", "yearEndBalances");
            RegisterAnnualFields("SwedishIncomeSupport", "sicknessCaseload", "housingAwards");
            RegisterAnnualFields("SwedishElections", "regionalTurnout");
            RegisterAnnualFields("SwedishMigration", "childAsylum");
            RegisterAnnualFields("SwedishWork", "privateSectorPay", "governmentPayByOccupation", "sicknessAbsence", "hiringRates", "labourByOrigin", "retirementExposure");
            RegisterAnnualFields("SwedishSocialConditions", "weeklyHousework");
            RegisterAnnualFields("SwedishDemography", "countyExchange");
            RegisterAnnualFields("SwedishIncomeSupport", "sicknessFrequency");
            RegisterAnnualFields("SwedishTaxation", "contributionSavings", "capitalIncomeTax");
            RegisterAnnualFields("SwedishHouseholdEconomy", "equivalisedIncome");
            RegisterAnnualFields("SwedishPensions", "privateSaving");
            RegisterAnnualFields("SwedishHousing", "historicalRentLevels", "historicDwellingSize");
            RegisterAnnualFields("SwedishTransport", "roadFootprint");
            RegisterAnnualFields("SwedishAgriculture", "farmLandUse");
            RegisterAnnualFields("SwedishCommerce", "monthlyGoods");
            RegisterAnnualFields("SwedishWork", "regionalEmployeePay", "publicStaffing", "manualHourlyEstimate", "youthDisconnection");
            RegisterAnnualFields("SwedishElections", "municipalElectorate");
            RegisterAnnualFields("SwedishHigherEducation", "higherEducationEntry");
            RegisterAnnualFields("SwedishDemography", "populationPeriods");
            RegisterAnnualFields("SwedishHouseholdEconomy", "disposableIncomeSources");
            RegisterAnnualFields("SwedishHousing", "permanentHolidayHomes");
            RegisterAnnualFields("SwedishWork", "maritimeJobs", "longTermJoblessness", "finalLabourRates", "privatePayQuartiles", "statePayroll");
            RegisterAnnualFields("SwedishPublicOpinion", "electionEstimates");
            RegisterAnnualFields("SwedishEnergy", "energyBasket");
            RegisterAnnualFields("SwedishEconomy", "foodBasket", "earlyPriceChanges");
            RegisterAnnualFields("SwedishGovernmentAccounts", "serviceInvestment");
            RegisterAnnualFields("SwedishCommerce", "goodsByChapter");
            RegisterAnnualFields("SwedishHealth", "respiratorySeason", "seasonalCare");
            RegisterAnnualFields("SwedishIncomeSupport", "sicknessCaseloadByAge", "sicknessByCondition", "housingSupplement");
            RegisterAnnualFields("SwedishHouseholdEconomy", "decileMovement");
            RegisterAnnualFields("SwedishTaxation", "taxReturnEarnings");
            RegisterAnnualFields("SwedishLandUse", "islandBuildings");
            RegisterAnnualFields("SwedishDemography", "novemberResidents");
            RegisterAnnualFields("SwedishBusiness", "retailFootprint");
            RegisterAnnualFields("SwedishEducation", "schoolLeaverDestinations");
            RegisterAnnualFields("SwedishAdultEducation", "vocationalPaySpread", "vocationalParticipation", "studyCircleParticipation", "supervisedCourses");
            RegisterAnnualFields("SwedishHousing", "vacantApartments", "crowdingByHousingForm", "houseRevaluation");
            RegisterAnnualFields("SwedishWork", "participationHistory", "permanentEmployment");
            RegisterAnnualFields("SwedishHealth", "intestinalReports", "weeklyTestActivity");
            RegisterAnnualFields("SwedishImmunisation", "autumnVaccination");
            RegisterAnnualFields("SwedishFamilySupport", "decemberMaintenance");
            RegisterAnnualFields("SwedishFinance", "shareFlows");
            RegisterAnnualFields("SwedishWork", "octoberPay", "regionalPay", "businessOwners", "jobSearchDuration", "agreedWorkWeek", "workAndStudyTime", "trainingByFirmSize");
            RegisterAnnualFields("SwedishLandUse", "holidayAreas");
            RegisterAnnualFields("SwedishHouseholdEconomy", "monthlyDisposableIncome", "rankByBirthplace");
            RegisterAnnualFields("SwedishHigherEducation", "graduateIncomeSpread");
            RegisterAnnualFields("SwedishAdultEducation", "supervisedStudentAges", "vocationalFollowUp");
            RegisterAnnualFields("SwedishLifeExpectancy", "lifeAtBirth");
            RegisterAnnualFields("SwedishHealthEquity", "longevityByEducation");
            RegisterAnnualFields("SwedishDemography", "fertilityByAge");
            RegisterAnnualFields("SwedishIncomeSupport", "compensationPayments", "stressCases");
            RegisterAnnualFields("SwedishDentalCare", "dentalSubscriptions", "dentalPrices");
            RegisterAnnualFields("SwedishFamilySupport", "careApplications");
            RegisterAnnualFields("SwedishTaxation", "declaredPay", "incomeTaxCharges");
            RegisterAnnualFields("SwedishEnergy", "localSupply");
            RegisterAnnualFields("SwedishDebtEnforcement", "publicFilings", "auctionResults");
            RegisterAnnualFields("SwedishHousing", "historicalRents", "apartmentSizes");
            RegisterAnnualFields("SwedishHouseholdEconomy", "disposableIncomeLevels");
            RegisterAnnualFields("SwedishDemography", "residentAges");
            RegisterAnnualFields("SwedishEducation", "studyTravel");
            RegisterAnnualFields("SwedishBusiness", "industryBenchmarks");
            RegisterAnnualFields("SwedishWork", "newJobs", "sectorEmployment", "industryHours", "labourByBirth");
            RegisterAnnualFields("SwedishPropertyMarket", "farmLandBenchmarks", "standardPlots", "industrialLand");
            RegisterAnnualFields("SwedishForestry", "forestValuationStock");
            RegisterAnnualFields("SwedishEnergy", "smartNetworks");
            RegisterAnnualFields("SwedishStudentFinance", "schoolAidAbroadBySex");
            RegisterAnnualFields("SwedishStudentDebt", "overseasDebt");
            RegisterAnnualFields("SwedishHigherEducation", "universityStaffing", "clinicalDegrees");
            RegisterAnnualFields("SwedishWork", "mainJobAbsence", "historicalParticipation");
            RegisterAnnualFields("SwedishTaxation", "localTaxHistory");
            RegisterAnnualFields("SwedishGovernmentAccounts", "governmentFlows");
            RegisterAnnualFields("SwedishEconomy", "gdpReleases");
            RegisterAnnualFields("SwedishElections", "councilPartyProfile");
            RegisterAnnualFields("SwedishDemography", "archivedOutlook");
            RegisterAnnualFields("SwedishPropertyMarket", "referenceRents");
            RegisterAnnualFields("SwedishHealth", "bloodCultureResults");
            RegisterAnnualFields("SwedishElections", "turnoutByBallot", "paidOffices");
            RegisterAnnualFields("SwedishHousing", "housingDefects");
            RegisterAnnualFields("SwedishHouseholdEconomy", "residencePeriodIncome", "incomeAtAge");
            RegisterAnnualFields("SwedishWork", "payBySector", "monthlyPaySpread", "payByEducation", "employeesByBirth", "actualWeek", "agreedWeek", "parentalHours", "absenceHours");
            RegisterAnnualFields("SwedishDemography", "foreignResidents");
            RegisterAnnualFields("SwedishHigherEducation", "karolinskaNursingAtTwentyThree");
            RegisterAnnualFields("SwedishWork", "matchedEmployment", "salariedPay", "jobSearchByEducation", "preschoolEngagement");
            RegisterAnnualFields("SwedishHouseholdEconomy", "fiveYearMobility");
            RegisterAnnualFields("SwedishSport", "footballPitches");
            RegisterAnnualFields("SwedishArtsEducation", "danceClasses");
            RegisterAnnualFields("SwedishConnectivity", "gigabitAccess");
            RegisterAnnualFields("SwedishHousing", "tenureMix");
            RegisterAnnualFields("SwedishPropertyMarket", "propertyTransfers");
            RegisterAnnualFields("SwedishAssistiveTechnology", "mobilityAids", "sensoryAids");
            RegisterAnnualFields("SwedishWater", "sectorUsePerResident");
            RegisterAnnualFields("SwedishNature", "surfaceProtection");
            RegisterAnnualFields("SwedishResearchAndDevelopment", "researchIntensity");
            RegisterAnnualFields("SwedishEnvironment", "airReleases");
            RegisterAnnualFields("SwedishClimate", "sectorFootprint");
            RegisterAnnualFields("SwedishHouseholdEconomy", "neighbourhoodIncome");
            RegisterAnnualFields("SwedishHealthEquity", "earlyMortality");
            RegisterAnnualFields("SwedishEducation", "areaProgression");
            RegisterAnnualFields("SwedishLifeExpectancy", "areaLongevity");
            RegisterAnnualFields("SwedishDigitalInclusion", "internetReach", "digitalSkills", "privacyChoices", "homeDevices");
            RegisterAnnualFields("SwedishCommerce", "shoppingHabits");
            RegisterAnnualFields("SwedishConnectivity", "broadband", "mobile");
            RegisterAnnualFields("SwedishDigitalInclusion", "participation");
            RegisterAnnualFields("SwedishHealthEquity", "incomeGradient", "wellbeing");
            RegisterAnnualFields("SwedishLivingHabits", "diet", "activity", "nicotine");
            RegisterAnnualFields("SwedishSocialConditions", "security", "support");
            RegisterAnnualFields("SwedishMigration", "flows", "reasons");
            RegisterAnnualFields("SwedishEnvironment", "wasteEmissions");
            RegisterAnnualFields("SwedishMarineWildlife", "examinations");
            RegisterAnnualFields("SwedishForestEcology", "berries", "defoliation");
            RegisterAnnualFields("SwedishForestry", "ownership");
            RegisterAnnualFields("SwedishClimate", "domesticFootprint", "attitudes");
            RegisterAnnualFields("SwedishWater", "resources", "groundwater");
            RegisterAnnualFields("SwedishEnvironmentalEconomy", "sector", "industryTotals");
            RegisterAnnualFields("SwedishEnergy", "industry");
            RegisterAnnualFields("SwedishNature", "protectedShares", "management");
            RegisterAnnualFields("SwedishEducation", "assessment");
            RegisterAnnualFields("SwedishHospitalCare", "inpatient", "staffing", "experience", "treatment", "costs");
            RegisterAnnualFields("SwedishHouseholdEconomy", "income", "consumption");
            RegisterAnnualFields("SwedishChildhood", "livingConditions");
            RegisterAnnualFields("SwedishPensions", "entitlements", "insurance");
            RegisterAnnualFields("SwedishRecreationalFishing", "activity", "catchTotals");
            RegisterAnnualFields("SwedishAgriculture", "resources", "pressures");
            RegisterAnnualFields("SwedishResearchFunding", "decisions", "allocations", "opportunities");
            RegisterAnnualFields("SwedishPublicAdministration", "purchasing");
            RegisterAnnualFields("SwedishEnergy", "prices", "gasSwitching");
            RegisterAnnualFields("SwedishPublicSafety", "safety", "response");
            RegisterAnnualFields("SwedishTransport", "transit");
            RegisterAnnualFields("SwedishElderCare", "support");
            RegisterAnnualFields("SwedishSocialAssistance", "support");
            RegisterAnnualFields("SwedishHealth", "risks");
            RegisterAnnualFields("SwedishWork", "jobs");
            RegisterAnnualFields("SwedishEducation", "graduation");
            RegisterAnnualFields("SwedishBusiness", "enterprises");
            RegisterAnnualFields("SwedishCivilSociety", "organisations");
            RegisterAnnualFields("SwedishDigital", "workplace");
            RegisterAnnualFields("SwedishTaxation", "income", "allowances", "vat", "taxBases");
            RegisterAnnualFields("SwedishEnvironment", "buildings");
            RegisterAnnualFields("SwedishWater", "coast");
            RegisterAnnualFields("SwedishEducation", "schoolResults");
            RegisterAnnualFields("SwedishCulture", "libraries");
            RegisterAnnualFields("SwedishFamilySupport", "leave", "care");
            RegisterAnnualFields("SwedishIncomeSupport", "sickness");
            RegisterAnnualFields("SwedishHealth", "dentalCare", "services");
            RegisterAnnualFields("SwedishNature", "protection");
            RegisterAnnualFields("SwedishWater", "connections");
            RegisterAnnualFields("SwedishIncomeSupport", "insurance");
            RegisterAnnualFields("LabourMarket", "insurance");
            RegisterAnnualFields("SwedishDebtEnforcement", "collection");
            RegisterAnnualFields("SwedishTransport", "driving");
            RegisterAnnualFields("SwedishElections", "participation");
            RegisterAnnualFields("SwedishDemography", "population", "families");
            RegisterAnnualFields("SwedishHousing", "construction", "market");
            RegisterAnnualFields("SwedishJustice", "bankruptcies", "criminal");
            RegisterAnnualFields("SwedishForestry", "inventory", "balance");
            RegisterAnnualFields("SwedishDigital", "adoption");
            RegisterAnnualFields("SwedishEnergy", "grid", "districtEnergy");
            RegisterAnnualFields("Sweden", "industry");
            RegisterAnnualFields("Electricity", "production", "consumption");
            RegisterAnnualFields("SwedishEnergy", "transition");
            RegisterAnnualFields("SwedishTransport", "passengerCars", "mobility");
            RegisterAnnualFields("SwedishClimate", "emissions");
            RegisterAnnualFields("SwedishEnvironment", "environmentalQuality");
            RegisterAnnualFields("SwedishEconomy", "output");
            RegisterAnnualFields("SwedishFinance", "monetaryConditions");
            RegisterAnnualFields("SwedishHealth", "outcomes");
            RegisterAnnualFields("SwedishWork", "participation");
            RegisterAnnualFields("LabourMarket", "participation");
            RegisterAnnualFields("SwedishEducation", "learning");
            RegisterAnnualFields("SwedishAgriculture", "farming");
            RegisterAnnualFields("SwedishWeather", "temperatures");
            RegisterAnnualFields("SwedishTourism", "accommodation");
            RegisterAnnualFields("SwedishStudentFinance", "support");
        }

        private void RegisterAnnualFields(string parent, params string[] fields)
        {
            foreach (var field in fields)
            {
                graph.AddResolver(parent, field, context => FactPeriod.At(context.ArgumentValue<int>("year")));
            }
        }

        private void RegisterFacts()
        {
            var labourFields = new[] { "rate", "persons", "rateMarginOfError", "personsMarginOfError" };
            foreach (var field in labourFields)
            {
                graph.AddResolver("Unemployment", field, c => discovery.LabourFact(c.Parent<LabourSlice>(), field));
            }

            var factCoordinates = types.Values.SelectMany(t => t.Fields.Where(f => f.Type.ToString() == "AnnualFact!")
                .Select(f => t.Name.Value + "." + f.Name.Value)).ToHashSet();
            if (!factCoordinates.SetEquals(discovery.FactFields.Concat(labourFields.Select(f => "Unemployment." + f))))
            {
                throw new InvalidDataException("Review missing or unapproved fact bindings.");
            }

            foreach (var coordinate in discovery.FactFields)
            {
                var parts = coordinate.Split('.');
                graph.AddResolver(parts[0], parts[1], c => discovery.Resolve(coordinate, c.Parent<FactPeriod>()));
            }
        }

        private void RegisterEvidence()
        {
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
        }

        private void RegisterMeasures()
        {
            graph.AddResolver("Sweden", "topics", c => c.Service<NationalBudget>().Traverse(discovery.Topics));
            Bind<SwedenYear>("SwedenYear", "year");
            Bind<Subject>("Subject", "name", "field", "description", "measureCount", "seriesCount");
            Bind<MeasureConnection>("MeasureConnection", "totalCount", "edges", "pageInfo");
            Bind<MeasureEdge>("MeasureEdge", "cursor", "node");
            Bind<Measure>("Measure", "name", "description", "topic", "path", "units", "firstYear", "lastYear", "seriesCount", "breakdowns");
            Bind<Breakdown>("Breakdown", "dimension", "options");
            Bind<Category>("Category", "dimension", "value");
            Bind<MappedSite>("MappedSite", "id", "name", "longitude", "latitude");
            Bind<SiteEdge>("SiteEdge", "cursor", "node");
            Bind<SitePage>("SitePage", "snapshot", "totalCount", "edges", "pageInfo");
            Bind<StatisticalSeriesConnection>("StatisticalSeriesConnection", "totalCount", "edges", "pageInfo", "breakdowns");
            Bind<StatisticalSeriesEdge>("StatisticalSeriesEdge", "cursor", "node");
            Bind<StatisticalSeries>("StatisticalSeries", "topic", "measure", "selector", "name", "description", "unit", "categories", "path", "firstYear", "lastYear", "observationCount", "source", "latest");
            Bind<StatisticalSource>("StatisticalSource", "publisher", "title", "method", "licence", "retrieved", "updated", "notes", "portalUri", "url");
            Bind<Reading>("Reading", "year", "value", "unit", "status", "note", "flag", "samples", "source");
        }

        private void RegisterCatalogue()
        {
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
        }

        private void RegisterGeographyFields()
        {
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
        }

    }
}
