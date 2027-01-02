namespace Pussel.Domains;

public record FactObservation(double Value, string? Flag, string? Note, int? Samples, string Revision,
    StatisticalSource Source, StatisticalSource[] Mirrors);

public record FactEvidence(bool IsSelected, FactObservation Observation);

public record FactCandidate(string Origin, FactObservation Observation, bool Preferred = false,
    bool Permitted = true, bool Forecast = false, bool Derived = false);

public record FactDecision(string Status, string? Reason, FactEvidence[] Evidence)
{
    public FactObservation? Selected => Evidence.SingleOrDefault(e => e.IsSelected)?.Observation;

    // Candidates must be mapped to the same definition, unit, reference year and population.
    // Origin identifies the original publication, not the table used to retrieve it.
    public static FactDecision Select(IEnumerable<FactCandidate> input)
    {
        var publications = input.Where(candidate => candidate.Permitted && !candidate.Forecast && !candidate.Derived)
            .GroupBy(candidate => candidate.Origin, StringComparer.Ordinal)
            .OrderBy(group => group.Key, StringComparer.Ordinal);
        var eligible = publications.SelectMany(LatestObservations).ToArray();
        if (eligible.Length == 0)
        {
            return new("NO_OBSERVATION", null, []);
        }

        var best = eligible.Where(c => c.Preferred).ToArray();
        if (best.Length == 0)
        {
            best = eligible;
        }

        bool conflict = best.Any(c => c.Observation.Value != best[0].Observation.Value);
        var evidence = eligible.Select(c => new FactEvidence(!conflict && ReferenceEquals(c, best[0]), c.Observation)).ToArray();
        if (conflict)
        {
            return new("CONFLICT", null, evidence);
        }

        return new("AVAILABLE", eligible.Length == 1 ? "SINGLE_SOURCE" :
            best.Length < eligible.Length ? "PREFERRED_SOURCE" : "AGREEMENT", evidence);
    }

    private static IEnumerable<FactCandidate> LatestObservations(IGrouping<string, FactCandidate> publication)
    {
        var revision = publication.Select(candidate => candidate.Observation.Revision)
            .OrderDescending(StringComparer.Ordinal).First();

        return publication.Where(candidate => candidate.Observation.Revision == revision)
            .GroupBy(candidate => candidate.Observation.Value)
            .Select(MergeMirrors);
    }

    private static FactCandidate MergeMirrors(IGrouping<double, FactCandidate> copies)
    {
        var first = copies.First();
        var mirrors = copies.Skip(1).Select(copy => copy.Observation.Source).Distinct().ToArray();
        return first with
        {
            Preferred = copies.Any(copy => copy.Preferred),
            Observation = first.Observation with
            {
                Mirrors = mirrors
            }
        };
    }
}

public record AnnualFact(int Year, StatisticalSeries Series, string Unit, FactDecision Decision)
{
    public string Name => Series.Name;
    public string Description => Series.Description;
    public double? Value => Decision.Selected?.Value;
    public StatisticalSource? Source => Decision.Selected?.Source;
    public string RuleVersion => "annual-published-v1";
    public string Status => Decision.Status;
    public string? Reason => Decision.Reason;
    public FactEvidence[] Evidence => Decision.Evidence;
}

public record AgeInterval(int From, int To);

public record LabourSlice(int Year, AgeInterval Age, string Sex);

public record FactPeriod(int Year, string? Segment = null)
{
    public static FactPeriod At(int year)
    {
        SwedenYear.Range(year, year);
        return new(year);
    }
}

public sealed partial class Discovery
{
    // One mapping per approved schema coordinate. No provider identifiers are needed here.
    private readonly Dictionary<string, Func<FactPeriod, StatisticalSeries>> fields = [];

    public IEnumerable<string> FactFields => fields.Keys;

    private record Publication(StatisticalSeries Series, string Origin, bool Preferred = false);

    private readonly Dictionary<string, Publication[]> comparable = [];
    private readonly Dictionary<(AgeInterval, string, string), StatisticalSeries> labour = [];

    public AgeInterval[] AgeGroups { get; } = [new(15, 24), new(15, 74), new(16, 64), new(16, 65), new(16, 66), new(20, 64), new(20, 65), new(20, 66)];
    public Measure Pay => measures["relativePay"];

    private record Equivalent(string Series, string Origin, bool Preferred, string Policy);

    private record EvidenceRule(string Target, string Origin, string Unit, string Basis, Equivalent[] Alternatives);

    private void BindEvidence(EvidenceRule[] rules, Dictionary<string, StatisticalSeries> typed,
        Dictionary<string, Indicator> all, Dictionary<string, StatisticalSource> sources)
    {
        foreach (var rule in rules)
        {
            var primary = shortcuts[rule.Target];
            if (primary.Unit != rule.Unit || string.IsNullOrWhiteSpace(rule.Basis))
            {
                throw new InvalidDataException("Review evidence definition.");
            }

            var rows = new List<Publication> { new(primary, rule.Origin) };
            foreach (var alternative in rule.Alternatives)
            {
                if (alternative.Policy != "public-observed")
                {
                    throw new InvalidDataException("Unapproved evidence policy.");
                }

                if (!typed.TryGetValue(alternative.Series, out var series))
                {
                    // Independent evidence adds no duplicate measure, selector or schema coordinate.
                    var raw = all[alternative.Series];
                    series = primary with
                    {
                        Data = raw,
                        Source = sources[raw.SourceId]
                    };
                    typed.Add(raw.Id, series);
                    var group = bySource[primary.Data.SourceId];
                    if (!bySource.TryAdd(raw.SourceId, group) && bySource[raw.SourceId].Path != group.Path)
                    {
                        throw new InvalidDataException("Ambiguous materialized source group.");
                    }
                }

                if (series.Unit != primary.Unit)
                {
                    throw new InvalidDataException("Incompatible evidence units.");
                }

                rows.Add(new(series, alternative.Origin, alternative.Preferred));
            }

            var candidates = rows.ToArray();
            foreach (var row in rows)
            {
                comparable.Add(row.Series.Data.Id, candidates);
            }
        }
    }

    private void BindFacts()
    {
        BindLivingConditionsAndPrevention();
        BindHealthOutcomes();
        BindStudentLoansAndCourts();
        BindProductTesting();
        BindPrimaryCare();
        BindCountyAdministration();
        BindInternationalFinance();
        BindLeadership();
        BindBusinessFormation();
        BindEducationAndTraining();
        BindHouseholdSaving();
        BindPayAndHours();
        BindPartyPolling();
        BindPersonalAssistance();
        BindInternationalCare();
        BindCompensationDecisions();
        BindGeneralInsurance();
        BindServicePartners();
        BindPropertyTransactions();
        BindHouseProduction();
        BindSafetyPerceptions();
        BindInformationSecurity();
        BindStaffing();
        BindAirAndTransit();
        BindPrecipitation();
        BindTransportFuels();
        BindWealth();
        BindGovernmentAccounts();
        BindSocialProtection();
        BindProductionInputs();
        BindHousingExpenses();
        BindIncomeDistribution();
        BindResearchActivity();
        BindLibraryServices();
        BindDentalProtection();
        BindProgrammeBenefits();
        BindSchoolFinance();
        BindEmploymentGaps();
        BindInternetAccess();
        BindCareNeeds();
        BindCourtDecisions();
        BindCourtPriorities();
        BindMonitoringNetworks();
        BindNotifications();
        BindHousingResources();
        BindChildCircumstances();
        BindTradeCurrencies();
        BindSoftwareJobs();
        BindEnterpriseWeb();
        BindStudentGrants();
        BindEnvironmentalHealth();
        BindClimateAttitudes();
        BindGroundwaterChemistry();
        BindSchoolAid();
        BindStudentLoanCollection();
        BindGasSupplierChanges();
        BindReserveManagement();
        BindEnvironmentalSector();
        BindConstructionPrices();
        BindPersonalIncomes();
        BindTaxComponents();
        BindVocationalCourses();
        BindOccupationalHealth();
        BindTemperatureExtremes();
        BindCriminalAppealDecisions();
        BindPendingCriminalAppeals();
        BindParentalLeaveSharing();
        BindFirstCompensationAwards();
        BindEmployerSickPayRelief();
        BindAssistancePaymentsByAge();
        BindSchoolworkSurvey();
        BindPupilWellbeingSurvey();
        BindPupilHabitsSurvey();
        BindHomeExperienceSurvey();
        BindYouthLeisureSurvey();
        BindAdoptionFigures();
        BindChildFamilyBenefits();
        BindYouthLowIncome();
        BindYouthHousingConditions();
        BindYearNineMerit();
        BindLabourMigrationFamilies();
        BindEnvironmentalInnovation();
        BindDigitalEnvironmentalTools();
        BindNicotinePouchListings();
        BindCollectionNetwork();
        BindPackagingFlows();
        BindNitrogenOxideSources();
        BindMineralFertiliserSales();
        BindCropNitrogenInputs();
        BindForestLandAssessments();
        BindNatureReserveDecisions();
        BindIndustrialEnergyWithTransport();
        BindRegionalEnvironmentalOutput();
        BindFixedInvestment();
        BindNationalConsumptionFootprint();
        BindProductUseFootprint();
        BindAdultMentalWellbeing();
        BindHealthByIncome();
        BindAdultActivityLevels();
        BindAdultTrust();
        BindForgoneMedicalCare();
        BindRegisteredDiabetes();
        BindSoftwareOccupationLinks();
        BindOccupationPayFacts();
        BindFamilyWorkingHours();
        BindEducationMatchFacts();
        BindAircraftRegistrationFacts();
        BindSummerMarriages();
        BindAdoptionFacts();
        BindPopulationMortalityRates();
        BindChildSurveyHealth();
        BindChildGreenSpace();
        BindChildHousingConditions();
        BindSchoolTravelFacts();
        BindSchoolYearSupplements();
        BindAcademicRetrainingFacts();
        BindAcademicSchoolFacts();
        BindAcademicFinanceFacts();
        BindAcademicEntryFacts();
        BindBiographicalCoverageFacts();
        BindAnnuityDebtFacts();
        BindSchemeAssessmentFacts();
        BindRecoveryDebtFacts();
        BindProgrammeAdmissionFacts();
        BindProgrammeResultFacts();
        BindFurtherStudyFacts();
        BindStudyAssociationFacts();
        BindGenerationMixFacts();
        BindWinterWheatFacts();
        BindFarmTenureFacts();
        BindElectionParticipationFacts();
        BindIncomePovertyFacts();
        BindWorkEnvironmentFacts();
        BindJoblessnessFacts();
        BindYouthParticipationFacts();
        BindAntenatalParticipationFacts();
        BindNotificationFacts();
        BindTrafficSleepFacts();
        BindBreakfastFacts();
        BindPupilConfidenceFacts();
        BindWinterDesignFacts();
        BindApartmentLayoutFacts();
        BindRentalSurveyFacts();
        BindReassessmentFacts();
        BindTreeDensityFacts();
        BindSiteProductivityFacts();
        BindSeedlingStandFacts();
        BindWoodHabitatFacts();
        BindVegetationLayerFacts();
        BindWeeklySymptomFacts();
        BindIndoorHeatFacts();
        BindGreenAccessFacts();
        BindClimateConcernFacts();
        BindServiceCostsFacts();
        BindCrimeReportsFacts();
        BindRoadTransportFacts();
        BindGigabitAccessFacts();
        BindTenureMixFacts();
        BindPropertyTransfersFacts();
        BindDeviceProvision();
        BindWaterDemandFacts();
        BindProtectedSharesFacts();
        BindResearchIntensityFacts();
        BindAirReleasesFacts();
        BindSectorFootprintFacts();
        BindNeighbourhoodIncomeFacts();
        BindEarlyMortalityFacts();
        BindAreaProgressionFacts();
        BindAreaLongevityFacts();
        BindDigitalParticipationFacts();
        BindShoppingHabitsFacts();
        BindRegionalAccounts();
        BindPublicServiceStaffing();
        BindSchoolRegisterFacts();
        BindSpecialTransportFacts();
        BindHealthAndIllness();
        BindSpecialistWaitingFacts();
        BindPrimaryResponseFacts();
        BindSicknessBurdenFacts();
        BindInfantSurvivalFacts();
        BindTreatmentNeedsFacts();
        BindHousingSurveyFacts();
        BindLeisureHabitsFacts();
        BindPoliticalParticipationFacts();
        BindJobConditionsFacts();
        BindSafetySurveyFacts();
        BindMedicineSupply();
        BindDentalServices();
        BindChildcare();
        BindYouthPlacementFacts();
        BindParticipationInElections();
        BindUtilityInvestmentFacts();
        BindVisitorPressureFacts();
        BindTurnoverScaleFacts();
        BindEnergyUse();
        BindCulturalLandscapeFacts();
        BindArtsProgrammes();
        BindYouthActivityFacts();
        BindBusinessRobotFacts();
        BindSpecialistServices();
        BindPrimarySpendingFacts();
        BindRegulatedSales();
        BindDrinkingAndGambling();
        BindTickBorneFacts();
        BindProcurementCoverageFacts();
        BindAdultSkills();
        BindAdaptedEducationAndGraduation();
        BindAdultSpendingFacts();
        BindAgeAndMovement();
        BindHousingAndConstruction();
        BindParentAndYouthServices();
        BindRefugeeReception();
        BindEmploymentAndPay();
        BindLandAndBuildings();
        BindCareUserCostFacts();
        BindDisabilitySupport();
        BindSocialWork();
        BindCultureBudgetFacts();
        BindAssistanceHouseholds();
        BindBeerOutletFacts();
        BindPupilAlcoholFacts();
        BindTobaccoAndAlcohol();
        BindSciencePrizeReadings();
        BindWellbeingProfileReadings();
        BindResidentSurvey();
        BindVolatileCompoundReadings();
        BindOrganicLandReadings();
        BindEnterpriseBirthReadings();
        BindSupportVolumeReadings();
        BindChildCoverageReadings();
        BindPersistentIncomeReadings();
        BindPopulationHealth();
        BindResidentialCare();
        BindAreaProfileReadings();
        BindNeighbourhoodExposure();
        BindHouseholdLifeReadings();
        BindPopulationStructure();
        BindParentDistanceReadings();
        BindReceptionCohortReadings();
        BindEducationAndResearch();
        BindLanguageOutcomeReadings();
        BindHousingMaterials();
        BindRailFootprintReadings();
        BindConsolidatedDebtReadings();
        BindBasketPriceReadings();
        BindEmploymentAndEarnings();
        BindResearchExpenditureAndStaff();
        BindAccreditationComparisons();
        BindEducationComparisons();
        BindEducationFinanceComparisons();
        BindChildcareComparisons();
        BindDisabilitySupportComparisons();
        BindAssistiveTechnologyComparisons();
        BindNatureComparisons();
        BindHealthComparisons();
        BindDentalCareComparisons();
        BindSocialWorkComparisons();
        BindPublicAdministrationComparisons();
        BindWorkComparisons();
        BindLivingHabitsComparisons();
        BindHealthEquityComparisons();
        BindElderCareComparisons();
        BindCultureIndicators();
        BindHealthIndicators();
        BindDemographyIndicators();
        BindFinanceIndicators();
        BindEducationIndicators();
        BindElectionsIndicators();
        BindEnvironmentIndicators();
        BindHospitalCareIndicators();
        BindHouseholdEconomyIndicators();
        BindDigitalInclusionIndicators();
        BindCommerceIndicators();
        BindLivingHabitsIndicators();
        BindElderCareIndicators();
        BindAdultEducationIndicators();
        BindWorkIndicators();
        BindRegionalFinanceIndicators();
        BindChildcareIndicators();
        BindDisabilitySupportIndicators();
        BindConnectivityIndicators();
        BindSchoolLifeIndicators();
        BindPrimaryCareIndicators();
        BindBusinessIndicators();
        BindDigitalIndicators();
        BindResearchAndDevelopmentStatistics();
        BindSportStatistics();
        BindPublicAdministrationStatistics();
        BindWorkStatistics();
        BindHouseholdEconomyStatistics();
        BindTaxationStatistics();
        BindIncomeSupportStatistics();
        BindFamilySupportStatistics();
        BindDebtEnforcementStatistics();
        BindMigrationStatistics();
        BindHousingStatistics();
        BindTransportStatistics();
        BindAgricultureStatistics();
        BindElderCareStatistics();
        BindEnvironmentStatistics();
        BindBusinessStatistics();
        BindPublicSafetyStatistics();
        BindInjuryPreventionStatistics();
        BindHealthStatistics();
        BindLivingHabitsStatistics();
        BindImmunisationStatistics();
        BindEnvironmentalHealthStatistics();
        BindStudentFinanceStatistics();
        BindPropertyMarketStatistics();
        BindChildhoodStatistics();
        BindForestryStatistics();
        BindForestEcologyStatistics();
        BindLandUseStatistics();
        BindMarineSurveys();
        BindProductFlowsAndRecycling();
        BindVotersAndCandidates();
        BindDefenceResearch();
        BindInnovationSurveys();
        BindSecondaryOutcomes();
        BindStudentFunding();
        BindPupilReports();
        BindHomeAndResidentialCare();
        BindAgeAndFertility();
        BindAsylumHousing();
        BindEnergyAndInterruptions();
        BindLocalRevenues();
        BindClinicalFollowUp();
        BindHospitalOutcomes();
        BindRiverFlows();
        BindFarmAccounts();
        BindCommodityTrade();
        BindManagementRoles();
        BindQualificationsAndFaculty();
        BindJobseekersAndUnions();
        BindParticipationAndOffice();
        BindDomesticAndOverseasAid();
        BindNotificationsAndMonitoring();
        BindStaffingLevels();
        BindLivingArrangements();
        BindAssetGains();
        BindExperienceOfHarm();
        BindForegoneCare();
        BindCareEmployment();
        BindAssistanceFlows();
        BindRegionalCostsAndTaxes();
        BindLiquidityAndEquity();
        BindHistoricalCarTravel();
        BindClinicalInterventions();
        BindSeaConditions();
        BindMonthlyInfections();
        BindParticipationAndHours();
        BindParentBenefitDays();
        BindEnterpriseOwners();
        BindUniversityStudy();
        BindYouthVisits();
        BindRemainingLife();
        BindAdultNetIncome();
        BindLicensingAndCosts();
        BindCareSettings();
        BindPathwaysAndAdmissions();
        BindDentalServiceCosts();
        BindVehicleCompatibility();
        BindEvictionRates();
        BindIndividualPlans();
        BindSnowAndRain();
        BindPowerAndHeat();
        BindJanuaryRegistrations();
        BindJanuaryPrices();
        BindJanuaryTrade();
        BindJanuaryLending();
        BindJanuaryEarnings();
        BindCompensatedSickness();
        BindActiveYears();
        BindAlcoholAffordability();
        BindRegisterCoverage();
        BindPupilHealth();
        BindGradeNineOutcomes();
        BindLanguageExits();
        BindFirstTimeVoters();
        BindCountyFrame();
        BindPopulationOutlook();
        BindFuelSupply();
        BindCreditTerms();
        BindTreasury();
        BindInternationalOpinions();
        BindPriceMeasures();
        BindHousePurchase();
        BindTradePeriods();
        BindHouseholdSpending();
        BindPublicPay();
        BindCareHours();
        BindFamilyCounselling();
        BindClinicExperience();
        BindHospitalAccess();
        BindPassengerExperience();
        BindRegionalWaste();
        BindTransitNetwork();
        BindQuarterlyGrowth();
        BindQuarterlySaving();
        BindIndustryCapacity();
        BindQuarterlyPermits();
        BindQuarterlyPurchases();
        BindQuarterlyVacancies();
        BindQuarterlyGas();
        BindQuarterlyMarkets();
        BindQuarterlyAccounts();
        BindStudentPayments();
        BindHealthWindows();
        BindWeeklyExercise();
        BindEquityOwnership();
        BindEmployeeTraining();
        BindOpenData();
        BindCommunityFacilities();
        BindConstructionApprovals();
        BindLabourMatching();
        BindTradeInServices();
        BindTrafficInsurance();
        BindCorporateAccounts();
        BindIncomeComparisons();
        BindDispensingAndMortality();
        BindLifeExpectancyByAge();
        BindEarlyPregnancy();
        BindGeneralElections();
        BindJanuaryDemand();
        BindMigrationBalance();
        BindGrossRegionalProduct();
        BindSchoolFunding();
        BindNationalOutlook();
        BindDecemberConstruction();
        BindDecemberPayroll();
        BindDecemberAbsence();
        BindDecemberLending();
        BindDecemberVehicleGas();
        BindDecemberTradeVolumes();
        BindDecemberOutput();
        BindDecemberInflation();
        BindDecemberCare();
        BindDecemberAssistance();
        BindSchoolPolicies();
        BindRetailChecks();
        BindSupervisionStaff();
        BindGreenSpaceByArea();
        BindSummerHeatByArea();
        BindYearEndFundSaving();
        BindFourthQuarterCurrentAccount();
        BindYearEndPosition();
        BindFourthQuarterPremiums();
        BindFourthQuarterProductivity();
        BindDecemberProducerPrices();
        BindFourthQuarterEnergy();
        BindFourthQuarterHeat();
        BindHouseholdAirEmissions();
        BindSpringStaffing();
        BindMayTurnoutPlans();
        BindCountyStudyAid();
        BindCountyBorrowers();
        BindSchoolStressByArea();
        BindChildGreenSpaceByCounty();
        BindLandskronaInvoices();
        BindWorkplaceAi();
        BindWorkplaceCloud();
        BindGradeNineLanguages();
        BindComprehensiveSchoolRoll();
        BindSchoolMap();
        BindParkingMap();
        BindCountyExercise();
        BindCountyStress();
        BindCountyDentalCosts();
        BindDailyDifficulties();
        BindAnnualRentMovement();
        BindYearEndConstruction();
        BindYearEndHousePrices();
        BindHistoricPriceLevels();
        BindCountyReadmissions();
        BindLocalAudit();
        BindOatComposition();
        BindLakeFish();
        BindFamiliesWithChildren();
        BindAgencyBoards();
        BindSecurityFunds();
        BindProtectionBudget();
        BindSchoolBudget();
        BindTreatmentCosts();
        BindRegionalMargins();
        BindContactExperience();
        BindDigitalBorrowing();
        BindOverseasAid();
        BindCountyAntibiotics();
        BindBerryHarvest();
        BindFarmOutput();
        BindIncomeShares();
        BindJobQuality();
        BindGuardianship();
        BindVoterGroups();
        BindCountyTransitionAid();
        BindCountyCareSurvey();
        BindHistoricalEnergySupply();
        BindHeatSources();
        BindStudyCircles();
        BindResearchFundingShare();
        BindLodging();
        BindLibraryRatings();
        BindRepaymentReductions();
        BindQuarterlyDentalRates();
        BindInfantMortalityRates();
        BindYouthExclusion();
        BindFoodTrade();
        BindPublicCompanyTurnover();
        BindIndustryProduction();
        BindHouseholdPowerCosts();
        BindPortfolioHoldings();
        BindNutrientRemoval();
        BindPovertyRiskByBirthplace();
        BindSchoolExpenditure();
        BindRegionalExpenditure();
        BindApartmentProduction();
        BindOpeningDebtByRegistration();
        BindStudyRegistration();
        BindDecemberRegistrations();
        BindHolidayHomesSold();
        BindTransportFootprint();
        BindDecemberDebtHoldings();
        BindEuropeanParticipation();
        BindHousingReviews();
        BindOccupationalAbsence();
        BindDecemberAnnuities();
        BindFirstAwardsBySex();
        BindDecemberCareAllowance();
        BindDecemberFuelDeliveries();
        BindDisposableIncomeShares();
        BindBoardProduction();
        BindSealSamples();
        BindGraduateEmployment();
        BindSettlementPopulation();
        BindOnlineForms();
        BindServiceMargins();
        BindLivestockTotals();
        BindHotelSeason();
        BindChildSeparation();
        BindHouseholdEmployment();
        BindSettlementWork();
        BindDwellingSize();
        BindDoctoralWork();
        BindHistoricalGoodsTrade();
        BindSafetyLetters();
        BindCampylobacterOrigins();
        BindHouseholdBudget();
        BindPersonalTaxes();
        BindRegionalFinances();
        BindNationalPayroll();
        BindPublicBasePay();
        BindPrivatePay();
        BindReserveEnergy();
        BindDentalAllowance();
        BindChildAllowanceChange();
        BindTradePrices();
        BindTradeVolume();
        BindOnlineTurnoverShare();
        BindDesignatedInterests();
        BindUniversitySpending();
        BindUniversityResearchTime();
        BindHouseholdBreakdown();
        BindApartmentMeasurements();
        BindNewCitizens();
        BindHeritageCoverage();
        BindRegionalArt();
        BindCareLocations();
        BindInnovationLocations();
        BindFlatConstruction();
        BindSectorBalanceSummary();
        BindPriceBaseAmounts();
        BindInnovationPractice();
        BindVitalRates();
        BindInquiryDocuments();
        BindMaritimeCredentials();
        BindRestructuringDecisions();
        BindAttachmentAllowances();
        BindSicknessAtWork();
        BindParliamentarySurvey();
        BindQuarterlySickness();
        BindIndustrialOrderBook();
        BindSummerLodging();
        BindSocialFundBudget();
        BindRegistrationEvents();
        BindVehicleTaxDebt();
        BindPreferenceParticipation();
        BindParliamentComposition();
        BindSouthernPlainsEquipment();
        BindHistoricalFarmOutput();
        BindDataTransactions();
        BindDecemberLoanRates();
        BindFirstQuarterServices();
        BindUnusedCapacity();
        BindOvertimeAtWork();
        BindFirstQuarterHiring();
        BindProfessionalDegrees();
        BindGraduateSurvey();
        BindEmploymentConditions();
        BindWeeklyFoodSpending();
        BindIncomeTotals();
        BindBirthplaceTotals();
        BindDecemberJobs();
        BindIndustrySalaries();
        BindDecemberCredit();
        BindDecemberPortfolios();
        BindHousingCostPressure();
        BindFolkSchoolTransitions();
        BindTechnologyPurchases();
        BindCompensationBySex();
        BindWeightPrevalence();
        BindDentalAntibioticYear();
        BindDecemberAntibiotics();
        BindNewPassengerCars();
        BindDailyMeanThresholds();
        BindDecemberAwardRates();
        BindDecemberParentalBenefit();
        BindShorelinePressure();
        BindApartmentChanges();
        BindNewApartmentPrices();
        BindResidentsByHousing();
        BindDecemberIndustry();
        BindProducerPriceBenchmarks();
        BindDecemberGoodsTrade();
        BindDecemberBusinessCredit();
        BindCentralEmployment();
        BindStaffShortageEstimate();
        BindReceptionEmployment();
        BindNewResidentOutcomes();
        BindArtsCourseOutcomes();
        BindDecemberDisabilityPayments();
        BindGrossSicknessBySex();
        BindWinterReports();
        BindChristmasFoodSpending();
        BindTwoYearInequality();
        BindRecreationLand();
        BindSatisfactionScores();
        BindNationalPay();
        BindParliamentaryTurnover();
        BindContractedWeek();
        BindJoblessWeeks();
        BindAnnualSunshine();
        BindActivityPlanning();
        BindPurchasedCare();
        BindDecemberPriceChanges();
        BindHistoricalTradePrices();
        BindProducerInvestment();
        BindHouseReassessment();
        BindSelfSufficiency();
        BindGraduateTransitions();
        BindPopulationAndArea();
        BindAsylumByHalf();
        BindSpringDischarge();
        BindWaterMonitoringNetwork();
        BindLibraryUncertainty();
        BindRecruitmentResults();
        BindOpeningsByAvailability();
        BindResearchWorkBySex();
        BindPublicResearchOrders();
        BindHistoricalResearchByPerformer();
        BindApartmentOperatingCosts();
        BindProductivityContributions();
        BindIndustryWorkVolume();
        BindRegionalAssignments();
        BindYoungMemberTerms();
        BindJulyTemperatures();
        BindFoodServiceEntries();
        BindEvictionActivity();
        BindDecemberInjuryRecipients();
        BindCourseEntrants();
        BindDrivingInstructorOutcomes();
        BindSchoolSupport();
        BindTrainingSchedule();
        BindPayByQualification();
        BindTaxCapacity();
        BindRentRevision();
        BindHouseholdPurchases();
        BindHousingInvestment();
        BindHistoricExpenditure();
        BindStudentUnemployment();
        BindAvailableWorkers();
        BindWeeklyAbsence();
        BindRefundSeizures();
        BindLocalFleet();
        BindLocalDwellingStock();
        BindBuildingPermits();
        BindDairyAndEggs();
        BindHistoricalOutput();
        BindResearchResources();
        BindMayResponses();
        BindStatePay();
        BindHistoricalPaySpread();
        BindContractMembership();
        BindExtraWork();
        BindAbsenceProfile();
        BindYouthExperience();
        BindReportedPayroll();
        BindGradeNineSupport();
        BindStaffCourseTiming();
        BindLongCourseFollowUp();
        BindAdultStudyMotives();
        BindGraduateJobFit();
        BindStudentPressures();
        BindCourseCredits();
        BindMotalaLevels();
        BindWinterContracts();
        BindFirstYearLeave();
        BindNordicTravel();
        BindCountySickness();
        BindCountyMobility();
        BindCountyEligibility();
        BindCountyLifeAtBirth();
        BindCountyCommuting();
        BindCountyAssociations();
        BindFarmLandValues();
        BindCropAreaHistory();
        BindCountyTitles();
        BindCountyCoasts();
        BindCountyBallots();
        BindIncomeByResidence();
        BindHistoricalEarnings();
        BindEnterpriseScale();
        BindBusinessVacancyCounts();
        BindUniversityHours();
        BindNoticeProcessing();
        BindHousingTransfers();
        BindTaxBaseComparison();
        BindLocalityGreenAccess();
        BindUrbanProtection();
        BindUppsalaFloorAreas();
        BindCompareLocalityDensity();
        BindUrbanAgeGroups();
        BindUrbanWorkplaces();
        BindRetailDistricts();
        BindEnterpriseAssets();
        BindEnterpriseProduction();
        BindCountyEndUse();
        BindCountyActivity();
        BindIncomeThresholds();
        BindLaterLife();
        BindAssistedJourneys();
        BindResearchWorkforce();
        BindHousePurchases();
        BindPayAcrossOccupations();
        BindGraduateFirstYear();
        BindCouncilPreferenceVotes();
        BindReserveCapacity();
        BindSicknessStarts();
        BindHousingPayments();
        BindTravelAllowances();
        BindConsumerPriceLevels();
        BindFoodPrices();
        BindCerealTrade();
        BindFinancialPositions();
        BindNationalSaving();
        BindRegionalGrowth();
        BindCountyIncome();
        BindTransportIndustryEmissions();
        BindHouseholdBudgets();
        BindApartmentRents();
        BindFirstMoves();
        BindAfterUpperSecondary();
        BindVocationalDemand();
        BindHiringDelays();
        BindTrainingDays();
        BindFoodDeliveries();
        BindFarmWorkforce();
        BindMeatTrade();
        BindFixedAssetValues();
        BindCivilSocietyFlows();
        BindTaxableEarnings();
        BindYearEndBalances();
        BindSicknessCaseload();
        BindHousingAwards();
        BindRegionalTurnout();
        BindChildAsylum();
        BindPrivateSectorPay();
        BindGovernmentPayByOccupation();
        BindSicknessAbsence();
        BindHiringRates();
        BindLabourByOrigin();
        BindRetirementExposure();
        BindWeeklyHousework();
        BindCountyExchange();
        BindSicknessFrequency();
        BindContributionSavings();
        BindCapitalIncomeTax();
        BindEquivalisedIncome();
        BindPrivateSaving();
        BindHistoricalRentLevels();
        BindHistoricDwellingSize();
        BindRoadFootprint();
        BindFarmLandUse();
        BindMonthlyGoods();
        BindRegionalEmployeePay();
        BindPublicStaffing();
        BindManualHourlyEstimate();
        BindYouthDisconnection();
        BindMunicipalElectorate();
        BindHigherEducationEntry();
        BindPopulationPeriods();
        BindDisposableIncomeSources();
        BindPermanentHolidayHomes();
        BindMaritimeJobs();
        BindLongTermJoblessness();
        BindFinalLabourRates();
        BindPrivatePayQuartiles();
        BindStatePayroll();
        BindElectionEstimates();
        BindEnergyBasket();
        BindFoodBasket();
        BindEarlyPriceChanges();
        BindServiceInvestment();
        BindGoodsByChapter();
        BindRespiratorySeason();
        BindSeasonalCare();
        BindSicknessCaseloadByAge();
        BindSicknessByCondition();
        BindHousingSupplement();
        BindDecileMovement();
        BindTaxReturnEarnings();
        BindIslandBuildings();
        BindNovemberResidents();
        BindRetailFootprint();
        BindSchoolLeaverDestinations();
        BindVocationalPaySpread();
        BindVocationalParticipation();
        BindStudyCircleParticipation();
        BindSupervisedCourses();
        BindVacantApartments();
        BindCrowdingByHousingForm();
        BindHouseRevaluation();
        BindParticipationHistory();
        BindPermanentEmployment();
        BindIntestinalReports();
        BindWeeklyTestActivity();
        BindAutumnVaccination();
        BindDecemberMaintenance();
        BindShareFlows();
        BindOctoberPay();
        BindRegionalPay();
        BindHolidayAreas();
        BindMonthlyDisposableIncome();
        BindRankByBirthplace();
        BindGraduateIncomeSpread();
        BindSupervisedStudentAges();
        BindVocationalFollowUp();
        BindLifeAtBirth();
        BindLongevityByEducation();
        BindFertilityByAge();
        BindBusinessOwners();
        BindJobSearchDuration();
        BindAgreedWorkWeek();
        BindWorkAndStudyTime();
        BindTrainingByFirmSize();
        BindCompensationPayments();
        BindStressCases();
        BindDentalSubscriptions();
        BindDentalPrices();
        BindCareApplications();
        BindDeclaredPay();
        BindIncomeTaxCharges();
        BindLocalSupply();
        BindPublicFilings();
        BindAuctionResults();
        BindHistoricalRents();
        BindApartmentSizes();
        BindDisposableIncomeLevels();
        BindResidentAges();
        BindStudyTravel();
        BindIndustryBenchmarks();
        BindNewJobs();
        BindSectorEmployment();
        BindIndustryHours();
        BindLabourByBirth();
        BindFarmLandBenchmarks();
        BindStandardPlots();
        BindIndustrialLand();
        BindForestValuationStock();
        BindSmartNetworks();
        BindSchoolAidAbroadBySex();
        BindOverseasDebt();
        BindUniversityStaffing();
        BindClinicalDegrees();
        BindMainJobAbsence();
        BindHistoricalParticipation();
        BindLocalTaxHistory();
        BindGovernmentFlows();
        BindGdpReleases();
        BindCouncilPartyProfile();
        BindArchivedOutlook();
        BindReferenceRents();
        BindBloodCultureResults();
        BindTurnoutByBallot();
        BindPaidOffices();
        BindHousingDefects();
        BindResidencePeriodIncome();
        BindIncomeAtAge();
        BindPayBySector();
        BindMonthlyPaySpread();
        BindPayByEducation();
        BindEmployeesByBirth();
        BindActualWeek();
        BindAgreedWeek();
        BindParentalHours();
        BindAbsenceHours();
        BindForeignResidents();
        BindKarolinskaNursingAtTwentyThree();
        BindMatchedEmployment();
        BindSalariedPay();
        BindJobSearchByEducation();
        BindFiveYearMobility();
        BindFootballPitches();
        BindDanceClasses();
        BindPreschoolEngagement();
        BindEcosystems();
        BindEnvironmentalAccounts();
        BindConnectivity();

        BindHealthInequalities();
        BindSocialConditions();
        BindMigration();
        BindWaste();
        BindAssessment();
        BindHealthcare();
        BindHouseholdFinances();

        BindFishingAndFarming();
        BindPublicSpending();
        BindElectricityPrices();
        BindPublicServices();

        BindEnterprise();
        BindTaxation();
        BindAccommodation();
        BindEnvironmentalImpact();
        BindEducationAndLibraries();
        BindGrid();

        BindSocialInsurance();
        BindCare();

        BindConservationAndWater();
        BindElectricity();
        BindEmissionsAndTransport();

        BindEconomy();
        BindHealthAndParticipation();
        BindLearning();
        BindFarmingAndTourism();
        BindTemperatures();

        BindInsuranceAndDebt();
        BindLicensingAndElections();
        BindTrade();

        BindPopulationAndHousing();
        BindJustice();
        BindForestry();
        BindDigitalAdoption();
        BindEnergySupply();

        BindSalaries();
        BindUnemployment();
    }

    private static StatisticalSeries Checked(StatisticalSeries series, string unit) =>
        series.Unit == unit ? series : throw new InvalidDataException($"Expected {unit} for {series.Name}, got {series.Unit}.");

    private void Bind(string coordinate, StatisticalSeries series, string unit)
    {
        Checked(series, unit);
        fields.Add(coordinate, _ => series);
    }

    private void Map(string coordinate, string path, string unit) => Bind(coordinate, shortcuts[path], unit);

    private StatisticalSeries Exact(string group, params string[] labels) => measures[group].Items
        .Single(s => s.Categories.Select(c => c.Value).SequenceEqual(labels));

    private void BindLivingConditionsAndPrevention()
    {
        Map("SchoolProgressionRates.preschool", "education.preschoolEntry", "%");
        Map("SchoolProgressionRates.eligible", "education.secondaryEligibility", "%");
        Map("SchoolProgressionRates.graduated", "education.fourYearGraduation", "%");

        Map("ChildVaccinationCoverage.hpv", "immunisation.hpvCoverage", "%");
        Map("ChildVaccinationCoverage.mmr", "immunisation.mmrCoverage", "%");

        Map("TreatedInjuryRates.olderFalls", "injuryPrevention.olderFallRate", "per 100,000 people");
        Map("TreatedInjuryRates.youthAccidents", "injuryPrevention.youthAccidentRate", "per 100,000 people");

        Map("OvercrowdingShares.adults", "housing.adultOvercrowding", "%");
        Map("OvercrowdingShares.childrenAndYouth", "housing.youthOvercrowding", "%");

        Map("HomeHelpCoverage.women", "elderCare.womenWithHomeHelp", "%");
        Map("HomeHelpCoverage.men", "elderCare.menWithHomeHelp", "%");
    }

    private void BindHealthOutcomes()
    {
        Map("VascularIncidence.heartAttack", "healthEquity.standardisedHeartAttacks", "per 100,000 people");
        Map("VascularIncidence.stroke", "healthEquity.standardisedStrokes", "per 100,000 people");

        Map("PrematureMortalityByIncome.lowest", "healthEquity.lowIncomeMortality", "per 100,000 people");
        Map("PrematureMortalityByIncome.highest", "healthEquity.highIncomeMortality", "per 100,000 people");

        Map("LifeExpectancyAtBirth.women", "lifeExpectancy.femaleLifeExpectancy", "years");
        Map("LifeExpectancyAtBirth.men", "lifeExpectancy.maleLifeExpectancy", "years");

        Map("SeverePerinealTears.cases", "maternalHealth.severeTears", "cases");
        Map("SeverePerinealTears.share", "maternalHealth.severeTearShare", "%");

        Map("InfantDeathRates.firstWeek", "maternalHealth.firstWeekDeaths", "deaths per 1,000 births");
        Map("InfantDeathRates.firstYear", "maternalHealth.firstYearDeaths", "deaths per 1,000 births");
    }

    private void BindStudentLoansAndCourts()
    {
        Map("StudentLoanBalances.borrowers", "studentDebt.loanBorrowers", "persons");
        Map("StudentLoanBalances.debt", "studentDebt.openingDebt", "SEK million");

        Map("AnnualLoanAssessments.borrowers", "studentDebt.assessedBorrowers", "persons");
        Map("AnnualLoanAssessments.amount", "studentDebt.assessedAmount", "SEK million");

        Map("DistrictCourtTimes.criminal", "courtPerformance.districtCriminalTime", "months");
        Map("DistrictCourtTimes.civil", "courtPerformance.districtCivilTime", "months");

        Map("FastTrackJustice.decisions", "courtPerformance.fastTrackDecisions", "cases");
        Map("FastTrackJustice.fromOffence", "courtPerformance.offenceToDecision", "weeks");
        Map("FastTrackJustice.fromIndictment", "courtPerformance.indictmentToDecision", "weeks");
    }

    private void BindProductTesting()
    {
        Map("ChildSeatTests.tested", "productSafety.seatsTested", "tests");
        Map("ChildSeatTests.good", "productSafety.seatsGradedGood", "tests");
        Map("ChildSeatTests.poor", "productSafety.seatsGradedPoor", "tests");
    }

    private void BindPrimaryCare()
    {
        Map("PrimaryCareParticipation.clinics", "primaryCare.surveyedClinics", "clinics");
        Map("PrimaryCareParticipation.invitations", "primaryCare.patientInvitations", "invitations");
        Map("PrimaryCareParticipation.responses", "primaryCare.patientResponses", "responses");
    }

    private void BindCountyAdministration()
    {
        Map("NatureProtectionCases.incoming", "publicAdministration.natureCasesReceived", "cases");
        Map("NatureProtectionCases.decided", "publicAdministration.natureCasesDecided", "cases");
        Map("NatureProtectionCases.pending", "publicAdministration.natureCasesPending", "cases");
    }

    private void BindInternationalFinance()
    {
        Map("InternationalBalances.current", "externalAccounts.currentAccountBalance", "SEK billion");
        Map("InternationalBalances.trade", "externalAccounts.goodsAndServicesBalance", "SEK billion");
        Map("InternationalBalances.financial", "externalAccounts.financialAccountBalance", "SEK billion");

        Map("InternationalPosition.assets", "externalAccounts.externalAssets", "SEK billion");
        Map("InternationalPosition.liabilities", "externalAccounts.externalLiabilities", "SEK billion");
        Map("InternationalPosition.net", "externalAccounts.netExternalPosition", "SEK billion");

        Map("DirectInvestmentStocks.outward", "directInvestment.outwardInvestment", "SEK billion");
        Map("DirectInvestmentStocks.inward", "directInvestment.inwardInvestment", "SEK billion");
    }

    private void BindLeadership()
    {
        Map("ListedCompanyBoards.chairs", "leadership.womenChairingBoards", "%");
        Map("ListedCompanyBoards.members", "leadership.womenOnBoards", "%");
        Map("ListedCompanyBoards.executives", "leadership.womenChiefExecutives", "%");

        Map("GovernmentAgencyHeads.women", "leadership.femaleAgencyHeads", "count");
        Map("GovernmentAgencyHeads.men", "leadership.maleAgencyHeads", "count");
    }

    private void BindBusinessFormation()
    {
        Map("NewEnterprisesBySex.women", "business.womenLedStartups", "count");
        Map("NewEnterprisesBySex.men", "business.menLedStartups", "count");
    }

    private void BindEducationAndTraining()
    {
        Map("DoctoralAwards.women", "higherEducation.doctoratesWomen", "count");
        Map("DoctoralAwards.men", "higherEducation.doctoratesMen", "count");

        Map("UniversityProfessors.women", "higherEducation.womenProfessors", "count");
        Map("UniversityProfessors.men", "higherEducation.menProfessors", "count");

        Map("LanguageCourseParticipation.women", "adultEducation.womenLearningSwedish", "count");
        Map("LanguageCourseParticipation.men", "adultEducation.menLearningSwedish", "count");

        Map("VocationalQualifications.women", "adultEducation.womenVocationalGraduates", "count");
        Map("VocationalQualifications.men", "adultEducation.menVocationalGraduates", "count");

        Map("PreschoolStaffing.women", "education.womenPreschoolStaff", "full-time equivalents");
        Map("PreschoolStaffing.men", "education.menPreschoolStaff", "full-time equivalents");
    }

    private void BindHouseholdSaving()
    {
        Map("HouseholdSaving.net", "householdEconomy.netSavingRate", "%");
        Map("HouseholdSaving.excludingPensions", "householdEconomy.savingExcludingPensions", "%");
    }

    private void BindPayAndHours()
    {
        Map("SectorMedianPay.women", "work.medianPayWomen", "SEK");
        Map("SectorMedianPay.men", "work.medianPayMen", "SEK");

        Map("AgreedWeeklyHours.women", "work.agreedHoursWomen", "hours");
        Map("AgreedWeeklyHours.men", "work.agreedHoursMen", "hours");
    }

    private void BindPartyPolling()
    {
        Map("AnnualPartyPolling.socialDemocrats", "publicOpinion.socialDemocratSupport", "%");
        Map("AnnualPartyPolling.socialDemocratReports", "publicOpinion.socialDemocratPolls", "count");
        Map("AnnualPartyPolling.moderates", "publicOpinion.moderateSupport", "%");
        Map("AnnualPartyPolling.moderateReports", "publicOpinion.moderatePolls", "count");
        Map("AnnualPartyPolling.liberals", "publicOpinion.liberalSupport", "%");
        Map("AnnualPartyPolling.liberalReports", "publicOpinion.liberalPolls", "count");
        Map("AnnualPartyPolling.centreParty", "publicOpinion.centrePartySupport", "%");
        Map("AnnualPartyPolling.centrePartyReports", "publicOpinion.centrePartyPolls", "count");
        Map("AnnualPartyPolling.christianDemocrats", "publicOpinion.christianDemocratSupport", "%");
        Map("AnnualPartyPolling.christianDemocratReports", "publicOpinion.christianDemocratPolls", "count");
        Map("AnnualPartyPolling.leftParty", "publicOpinion.leftPartySupport", "%");
        Map("AnnualPartyPolling.leftPartyReports", "publicOpinion.leftPartyPolls", "count");
        Map("AnnualPartyPolling.greenParty", "publicOpinion.greenPartySupport", "%");
        Map("AnnualPartyPolling.greenPartyReports", "publicOpinion.greenPartyPolls", "count");
        Map("AnnualPartyPolling.swedenDemocrats", "publicOpinion.swedenDemocratSupport", "%");
        Map("AnnualPartyPolling.swedenDemocratReports", "publicOpinion.swedenDemocratPolls", "count");
        Map("AnnualPartyPolling.feministInitiative", "publicOpinion.feministInitiativeSupport", "%");
        Map("AnnualPartyPolling.feministInitiativeReports", "publicOpinion.feministInitiativePolls", "count");
    }

    private void BindPersonalAssistance()
    {
        Map("DecemberAssistance.recipients", "personalAssistance.assistanceRecipientsDecember", "persons");
        Map("DecemberAssistance.weeklyHours", "personalAssistance.assistanceWeeklyHours", "hours per week");

        Map("FirstAssistanceAwards.awards", "personalAssistance.firstAssistanceAwards", "count");
        Map("FirstAssistanceAwards.weeklyHours", "personalAssistance.firstAwardHours", "hours per week");
    }

    private void BindInternationalCare()
    {
        Map("PlannedCareReimbursements.medicalRecipients", "careAbroad.medicalCareAbroad", "persons");
        Map("PlannedCareReimbursements.medicalPayments", "careAbroad.medicalPaymentsAbroad", "SEK thousand");
        Map("PlannedCareReimbursements.dentalRecipients", "careAbroad.dentalCareAbroad", "persons");
        Map("PlannedCareReimbursements.dentalPayments", "careAbroad.dentalPaymentsAbroad", "SEK thousand");
    }

    private void BindCompensationDecisions()
    {
        Map("WorkCapacityDecisions.activityGranted", "incomeSupport.activityApprovals", "count");
        Map("WorkCapacityDecisions.activityRefused", "incomeSupport.activityRefusals", "count");
        Map("WorkCapacityDecisions.sicknessGranted", "incomeSupport.sicknessApprovals", "count");
        Map("WorkCapacityDecisions.sicknessRefused", "incomeSupport.sicknessRefusals", "count");
    }

    private void BindGeneralInsurance()
    {
        Map("NonLifeOperations.premiums", "nonLifeInsurance.earnedPremiums", "SEK million");
        Map("NonLifeOperations.claims", "nonLifeInsurance.incurredClaims", "SEK million");
    }

    private void BindServicePartners()
    {
        Map("EuropeanServiceTrade.exports", "commerce.euServiceExports", "SEK million");
        Map("EuropeanServiceTrade.imports", "commerce.euServiceImports", "SEK million");
    }

    private void BindPropertyTransactions()
    {
        Map("ResidentialTransactions.apartments", "propertyMarket.apartmentsSold", "count");
        Map("ResidentialTransactions.medianApartmentPrice", "propertyMarket.medianApartmentPrice", "SEK thousand");
        Map("ResidentialTransactions.meanApartmentPrice", "propertyMarket.meanApartmentPrice", "SEK thousand");
        Map("ResidentialTransactions.houses", "propertyMarket.permanentHomesSold", "count");
        Map("ResidentialTransactions.meanHousePrice", "propertyMarket.meanHousePrice", "SEK thousand");

        Map("FarmTransactions.sales", "propertyMarket.farmsSold", "count");
        Map("FarmTransactions.meanPrice", "propertyMarket.meanFarmPrice", "SEK thousand");
    }

    private void BindHouseProduction()
    {
        Map("GroupHousePrices.land", "housing.groupHouseLandPrice", "SEK per m²");
        Map("GroupHousePrices.building", "housing.groupHouseBuildingPrice", "SEK per m²");
        Map("GroupHousePrices.total", "housing.groupHouseTotalPrice", "SEK per m²");
    }

    private void BindSafetyPerceptions()
    {
        Map("EveningInsecurity.women", "publicSafety.womenUnsafeOutside", "%");
        Map("EveningInsecurity.men", "publicSafety.menUnsafeOutside", "%");
    }

    private void BindInformationSecurity()
    {
        Map("EnterpriseSecurityPolicies.documented", "digital.documentedSecurity", "%");
        Map("EnterpriseSecurityPolicies.insured", "digital.cyberInsurance", "%");
    }

    private void BindStaffing()
    {
        Map("AgencyStaffing.policeEmployees", "publicAdministration.policeEmployees", "persons");
        Map("AgencyStaffing.policeFullTimeEquivalents", "publicAdministration.policeFullTimeEquivalents", "full-time equivalents");
        Map("AgencyStaffing.taxEmployees", "publicAdministration.taxAgencyEmployees", "persons");
        Map("AgencyStaffing.taxFullTimeEquivalents", "publicAdministration.taxAgencyFullTimeEquivalents", "full-time equivalents");
    }

    private void BindAirAndTransit()
    {
        Map("AirportPassengers.departures", "transport.departingPassengers", "count");
        Map("AirportPassengers.domestic", "transport.domesticDepartures", "count");
        Map("AirportPassengers.international", "transport.internationalDepartures", "count");
        Map("AirportPassengers.seats", "transport.departingSeats", "count");

        Map("TransitProximity.residents", "transport.residentsNearStop", "%");
        Map("TransitProximity.dwellings", "transport.dwellingsNearStop", "%");
    }

    private void BindPrecipitation()
    {
        Map("AnnualPrecipitation.abisko", "weather.abiskoPrecipitation", "mm");
        Map("AnnualPrecipitation.gothenburg", "weather.gothenburgPrecipitation", "mm");
        Map("AnnualPrecipitation.stockholm", "weather.stockholmPrecipitation", "mm");
    }

    private void BindTransportFuels()
    {
        Map("IndustrialBiofuels.industry", "energy.industrialBiofuelUse", "GWh");
        Map("IndustrialBiofuels.pulp", "energy.pulpBiofuelUse", "GWh");

        Map("VehicleFuels.compressed", "energy.compressedBiogas", "thousand Nm³");
        Map("VehicleFuels.liquefied", "energy.liquefiedBiogas", "thousand kg");
    }

    private void BindWealth()
    {
        Map("SectorWealth.netWorth", "nationalWealth.nationalNetWorth", "SEK million");
        Map("SectorWealth.assets", "nationalWealth.nationalAssets", "SEK million");
        Map("SectorWealth.liabilities", "nationalWealth.nationalLiabilities", "SEK million");
        Map("SectorWealth.householdNetWorth", "nationalWealth.householdNetWorth", "SEK million");
    }

    private void BindGovernmentAccounts()
    {
        Map("FiscalBalance.revenue", "governmentAccounts.governmentRevenue", "SEK million");
        Map("FiscalBalance.expenditure", "governmentAccounts.governmentExpenditure", "SEK million");
        Map("FiscalBalance.netLending", "governmentAccounts.governmentNetLending", "SEK million");

        Map("PublicSpending.consumption", "governmentAccounts.governmentConsumption", "SEK million");
        Map("PublicSpending.investment", "governmentAccounts.governmentInvestment", "SEK million");
    }

    private void BindSocialProtection()
    {
        Map("SocialBenefits.total", "finance.socialBenefitExpenditure", "SEK million");
        Map("SocialBenefits.cash", "finance.cashBenefits", "SEK million");
        Map("SocialBenefits.inKind", "finance.benefitsInKind", "SEK million");
    }

    private void BindProductionInputs()
    {
        Map("ProductionInputs.employment", "economy.productionEmployment", "thousand people");
        Map("ProductionInputs.hours", "economy.productionHours", "ten thousand hours");
        Map("ProductionInputs.labourCosts", "economy.productionLabourCosts", "SEK million");
    }

    private void BindHousingExpenses()
    {
        Map("HouseholdCosts.median", "housing.medianHousingCost", "SEK thousand");
        Map("HouseholdCosts.share", "housing.medianHousingShare", "%");
        Map("HouseholdCosts.renters", "housing.renterHousingShare", "%");
    }

    private void BindIncomeDistribution()
    {
        Map("IncomeInequality.gini", "householdEconomy.disposableIncomeGini", "coefficient");
        Map("IncomeInequality.withoutGains", "householdEconomy.giniExcludingGains", "coefficient");
        Map("IncomeInequality.percentileRatio", "householdEconomy.incomePercentileRatio", "ratio");
    }

    private void BindResearchActivity()
    {
        Map("ResearchWorkforce.people", "researchAndDevelopment.internalResearchStaff", "persons");
        Map("ResearchWorkforce.fullTimeEquivalents", "researchAndDevelopment.researchStaffEquivalents", "full-time equivalents");

        Map("ResearchExpenditure.total", "researchAndDevelopment.intramuralResearch", "SEK million");
        Map("ResearchExpenditure.business", "researchAndDevelopment.businessIntramuralResearch", "SEK million");
        Map("ResearchExpenditure.higherEducation", "researchAndDevelopment.academicIntramuralResearch", "SEK million");
    }

    private void BindLibraryServices()
    {
        Map("LibraryServices.publicVisits", "culture.publicLibraryVisits", "visits");
        Map("LibraryServices.publicReports", "culture.publicVisitReports", "organisations");
        Map("LibraryServices.integratedVisits", "culture.integratedLibraryVisits", "visits");
        Map("LibraryServices.integratedReports", "culture.integratedVisitReports", "organisations");
        Map("LibraryServices.universityVisits", "culture.universityLibraryVisits", "visits");
        Map("LibraryServices.universityReports", "culture.universityVisitReports", "organisations");
    }

    private void BindDentalProtection()
    {
        Map("DentalProtection.recipients", "health.dentalProtectionRecipients", "persons");
        Map("DentalProtection.share", "health.dentalProtectionShare", "%");
    }

    private void BindProgrammeBenefits()
    {
        Map("AnnuityOutcomes.decisions", "incomeSupport.annuityDecisions", "decisions");
        Map("AnnuityOutcomes.granted", "incomeSupport.annuityGrants", "decisions");
        Map("AnnuityOutcomes.grantShare", "incomeSupport.annuityGrantShare", "%");

        Map("ProgrammeBenefits.recipients", "incomeSupport.programmeRecipients", "persons");
        Map("ProgrammeBenefits.payments", "incomeSupport.programmePayments", "SEK thousand");
    }

    private void BindSchoolFinance()
    {
        Map("EducationExpenditure.total", "educationFinance.educationExpenditure", "SEK million");
        Map("EducationExpenditure.gdpShare", "educationFinance.educationGdpShare", "%");
        Map("EducationExpenditure.compulsory", "educationFinance.compulsorySchoolCost", "SEK");
        Map("EducationExpenditure.upperSecondary", "educationFinance.upperSecondaryCost", "SEK");
    }

    private void BindEmploymentGaps()
    {
        Map("WorkParticipation.withDisability", "disabilityAndWork.disabledEmploymentShare", "%");
        Map("WorkParticipation.withDisabilityMargin", "disabilityAndWork.disabledEmploymentMargin", "percentage points");
        Map("WorkParticipation.withoutDisability", "disabilityAndWork.otherEmploymentShare", "%");
        Map("WorkParticipation.withoutDisabilityMargin", "disabilityAndWork.otherEmploymentMargin", "percentage points");
    }

    private void BindInternetAccess()
    {
        Map("HomeInternetAccess.withDisability", "digitalInclusion.internetWithDisability", "%");
        Map("HomeInternetAccess.others", "digitalInclusion.internetComparisonGroup", "%");
    }

    private void BindCareNeeds()
    {
        Map("UnmetCareNeeds.medical", "healthEquity.unmetMedicalDisability", "%");
        Map("UnmetCareNeeds.medicalComparison", "healthEquity.unmetMedicalComparison", "%");
        Map("UnmetCareNeeds.dental", "healthEquity.unmetDentalDisability", "%");
        Map("UnmetCareNeeds.dentalComparison", "healthEquity.unmetDentalComparison", "%");
    }

    private void BindCourtDecisions()
    {
        Map("CriminalJudgments.district", "justice.districtJudgments", "cases");
        Map("CriminalJudgments.appeal", "justice.appealJudgments", "cases");

        Map("DistrictHearingWork.cases", "justice.criminalHearingCases", "cases");
        Map("DistrictHearingWork.hours", "justice.criminalHearingHours", "hours");
    }

    private void BindCourtPriorities()
    {
        Map("PriorityProceedings.district", "courtPerformance.districtPriorityCases", "cases");
        Map("PriorityProceedings.appeal", "courtPerformance.appealPriorityCases", "cases");
        Map("PriorityProceedings.administrative", "courtPerformance.administrativePriorityCases", "cases");

        Map("YouthCaseDuration.cases", "courtPerformance.youthDecisions", "cases");
        Map("YouthCaseDuration.medianMonths", "courtPerformance.youthMedianMonths", "months");
        Map("YouthCaseDuration.upperQuartileMonths", "courtPerformance.youthUpperQuartileMonths", "months");

        Map("PendingCriminalCases.total", "courtPerformance.pendingCriminalCases", "cases");
        Map("PendingCriminalCases.overYear", "courtPerformance.pendingCriminalOverYear", "cases");
        Map("PendingCriminalCases.overTwoYears", "courtPerformance.pendingCriminalOverTwoYears", "cases");
    }

    private void BindMonitoringNetworks()
    {
        Map("MonitoringNetworks.air", "environment.airMonitoringSites", "sites");
        Map("MonitoringNetworks.pollutants", "environment.contaminantSites", "sites");
        Map("MonitoringNetworks.radiation", "environment.radiationSites", "sites");
        Map("MonitoringNetworks.farmland", "environment.farmlandSites", "sites");
    }

    private void BindNotifications()
    {
        Map("IntestinalNotifications.salmonella", "health.salmonellaCases", "cases");
        Map("IntestinalNotifications.rate", "health.salmonellaRate", "cases per 100,000 residents");
        Map("IntestinalNotifications.campylobacter", "health.campylobacterCases", "cases");
    }

    private void BindHousingResources()
    {
        Map("HouseholdOccupancy.households", "housing.registeredHouseholds", "households");
        Map("HouseholdOccupancy.meanSize", "housing.meanHouseholdSize", "persons per household");
        Map("HouseholdOccupancy.coverage", "housing.householdLinkage", "%");

        Map("HousingItems.rent", "housing.meanRentExpense", "SEK");
        Map("HousingItems.rentMargin", "housing.rentExpenseMargin", "SEK");

        Map("HousingResources.disposable", "housing.renterDisposableIncome", "SEK thousand");
        Map("HousingResources.residual", "housing.renterResidualIncome", "SEK thousand");
    }

    private void BindChildCircumstances()
    {
        Map("ParentsAtWork.mother", "childhood.motherEmployed", "%");
        Map("ParentsAtWork.father", "childhood.fatherEmployed", "%");

        Map("ChildLivingSpace.children", "childhood.childrenAtHome", "children");
        Map("ChildLivingSpace.space", "childhood.childLivingSpace", "m² per person");
    }

    private void BindTradeCurrencies()
    {
        Map("TradeCurrencies.imports", "commerce.euroImportShare", "%");
        Map("TradeCurrencies.exports", "commerce.euroExportShare", "%");
    }

    private void BindSoftwareJobs()
    {
        Map("SoftwareEmployment.women", "work.womenDevelopers", "persons");
        Map("SoftwareEmployment.men", "work.menDevelopers", "persons");
    }

    private void BindEnterpriseWeb()
    {
        Map("InternetCapacity.adequate", "digital.adequateBroadband", "%");
        Map("InternetCapacity.margin", "digital.broadbandMargin", "percentage points");

        Map("RemoteSystems.email", "digital.remoteEmail", "%");

        Map("GreenPurchasing.share", "digital.greenPurchasingShare", "%");

        Map("EnterpriseWeb.catalogue", "digital.onlineCatalogue", "%");
    }

    private void BindStudentGrants()
    {
        Map("BoardingSupport.students", "studentFinance.boardingRecipients", "persons");
        Map("BoardingSupport.paid", "studentFinance.boardingPayments", "SEK million");

        Map("StudyTransition.students", "studentFinance.retrainingRecipients", "persons");
        Map("StudyTransition.paid", "studentFinance.retrainingPayments", "SEK million");

        Map("InternationalStudents.students", "studentFinance.aidRecipientsAbroad", "persons");
        Map("InternationalStudents.paid", "studentFinance.aidPaymentsAbroad", "SEK million");

        Map("EntrySupport.students", "studentFinance.entryRecipients", "persons");
        Map("EntrySupport.paid", "studentFinance.entryPayments", "SEK million");
    }

    private void BindEnvironmentalHealth()
    {
        Map("HomeExposureSurvey.damp", "environmentalHealth.visibleDamp", "%");
        Map("HomeExposureSurvey.mould", "environmentalHealth.visibleMould", "%");

        Map("HomeNoiseSurvey.road", "environmentalHealth.roadNoise", "%");
        Map("HomeNoiseSurvey.rail", "environmentalHealth.railNoise", "%");

        Map("HearingSurvey.loss", "environmentalHealth.reportedHearingLoss", "%");
        Map("HearingSurvey.aids", "environmentalHealth.hearingAids", "%");

        Map("AllergySurvey.nickel", "environmentalHealth.nickelAllergy", "%");

        Map("SunSurvey.noBurns", "environmentalHealth.noSunburn", "%");

        Map("PrivateWaterSurvey.privateWells", "environmentalHealth.wellUsers", "%");
        Map("PrivateWaterSurvey.tested", "environmentalHealth.testedWells", "%");

        Map("SmokingSurvey.daily", "environmentalHealth.dailySmokers", "%");

        Map("NatureAccessSurvey.access", "environmentalHealth.nearbyNature", "%");
        Map("NatureAccessSurvey.lower", "environmentalHealth.nearbyNatureLower", "%");
        Map("NatureAccessSurvey.upper", "environmentalHealth.nearbyNatureUpper", "%");
        Map("NatureAccessSurvey.responses", "environmentalHealth.natureResponses", "responses");
    }

    private void BindClimateAttitudes()
    {
        Map("ClimateSurvey.concern", "climate.frequentConcern", "%");
        Map("ClimateSurvey.action", "climate.frequentAction", "%");
    }

    private void BindGroundwaterChemistry()
    {
        Map("GroundwaterChemistry.nitrate", "water.medianNitrate", "mg/L");
        Map("GroundwaterChemistry.nitrateSites", "water.reportingNitrateSites", "sites");
        Map("GroundwaterChemistry.chloride", "water.medianChloride", "mg/L");
        Map("GroundwaterChemistry.alkalinity", "water.medianAlkalinity", "mg HCO₃/L");
    }

    private void BindSchoolAid()
    {
        Map("SchoolAidPayments.recipients", "studentFinance.schoolAidRecipients", "persons");
        Map("SchoolAidPayments.payments", "studentFinance.schoolAidPaid", "SEK million");
    }

    private void BindStudentLoanCollection()
    {
        Map("StudentLoanCollection.receipts", "studentDebt.cashReceived", "SEK million");
        Map("StudentLoanCollection.charged", "studentDebt.amountCharged", "SEK million");
        Map("StudentLoanCollection.paid", "studentDebt.annualAmountPaid", "SEK million");
        Map("StudentLoanCollection.share", "studentDebt.shareCollected", "%");
        Map("StudentLoanCollection.writtenOff", "studentDebt.amountWrittenOff", "SEK million");
    }

    private void BindGasSupplierChanges()
    {
        Map("GasSupplierSwitches.customers", "energy.gasCustomersSwitching", "customers");
        Map("GasSupplierSwitches.installations", "energy.gasInstallationsSwitching", "installations");
    }

    private void BindReserveManagement()
    {
        Map("ReserveManagers.municipal", "nature.municipalReserves", "areas");
        Map("ReserveManagers.county", "nature.countyReserves", "areas");
    }

    private void BindEnvironmentalSector()
    {
        Map("EnvironmentalSectorTotals.exports", "environmentalEconomy.greenExports", "SEK million");
        Map("EnvironmentalSectorTotals.production", "environmentalEconomy.greenProduction", "SEK million");
    }

    private void BindConstructionPrices()
    {
        Map("ConstructionPriceIndices.apartments", "housing.apartmentTenderIndex", "index");
    }

    private void BindPersonalIncomes()
    {
        Map("PersonalIncomeLevels.median", "householdEconomy.medianNetIncome", "SEK thousand");
        Map("PersonalIncomeLevels.mean", "householdEconomy.meanNetIncome", "SEK thousand");
    }

    private void BindTaxComponents()
    {
        Map("PersonalTaxComponents.taxableIncome", "taxation.taxableIncomeTotal", "SEK million");
        Map("PersonalTaxComponents.finalTax", "taxation.finalTaxTotal", "SEK million");
    }

    private void BindVocationalCourses()
    {
        Map("VocationalCourseParticipation.applicants", "adultEducation.courseApplicants", "persons");
        Map("VocationalCourseParticipation.eligible", "adultEducation.eligibleCourseApplicants", "persons");
        Map("VocationalCourseParticipation.starts", "adultEducation.courseStarts", "persons");
    }

    private void BindOccupationalHealth()
    {
        Map("OccupationalHealthSurvey.share", "work.workRelatedProblems", "%");
        Map("OccupationalHealthSurvey.uncertainty", "work.workProblemsUncertainty", "percentage points");
    }

    private void BindTemperatureExtremes()
    {
        Map("TemperatureExtremes.maximum", "weather.stockholmMaximum", "°C");
        Map("TemperatureExtremes.minimum", "weather.stockholmMinimum", "°C");
        Map("TemperatureExtremes.summerDays", "weather.stockholmSummerDays", "days");
        Map("TemperatureExtremes.iceDays", "weather.stockholmIceDays", "days");
        Map("TemperatureExtremes.frostDays", "weather.stockholmFrostDays", "days");
    }

    private void BindCriminalAppealDecisions()
    {
        Map("CriminalAppealDecisions.granted", "justice.criminalLeaveGranted", "cases");
        Map("CriminalAppealDecisions.refused", "justice.criminalLeaveRefused", "cases");
    }

    private void BindPendingCriminalAppeals()
    {
        Map("PendingCriminalAppeals.total", "courtPerformance.pendingCriminalAppeals", "cases");
        Map("PendingCriminalAppeals.overSixMonths", "courtPerformance.olderCriminalAppeals", "cases");
    }

    private void BindParentalLeaveSharing()
    {
        Map("ParentalLeaveSharing.share", "familySupport.sharedLeaveShare", "%");
        Map("ParentalLeaveSharing.children", "familySupport.childrenSharingLeave", "children");
        Map("ParentalLeaveSharing.population", "familySupport.leaveCohort", "children");
    }

    private void BindFirstCompensationAwards()
    {
        Map("FirstCompensationAwards.activity", "incomeSupport.firstActivityAwards", "persons");
        Map("FirstCompensationAwards.sickness", "incomeSupport.firstSicknessAwards", "persons");
    }

    private void BindEmployerSickPayRelief()
    {
        Map("EmployerSickPayRelief.employers", "incomeSupport.reimbursedEmployers", "employers");
        Map("EmployerSickPayRelief.compensation", "incomeSupport.sickPayReimbursement", "SEK thousand");
    }

    private void BindAssistancePaymentsByAge()
    {
        Map("AssistancePaymentsByAge.recipients", "personalAssistance.paidAssistanceRecipients", "persons");
        Map("AssistancePaymentsByAge.payments", "personalAssistance.annualAssistancePayments", "SEK thousand");
    }

    private void BindSchoolworkSurvey()
    {
        Map("SchoolworkSurvey.stress", "schoolLife.schoolworkStress", "%");
        Map("SchoolworkSurvey.lower", "schoolLife.schoolworkStressLower", "%");
        Map("SchoolworkSurvey.upper", "schoolLife.schoolworkStressUpper", "%");
        Map("SchoolworkSurvey.responses", "schoolLife.schoolworkResponses", "responses");
        Map("SchoolworkSurvey.bullied", "schoolLife.bulliedPupils", "%");
        Map("SchoolworkSurvey.teachers", "schoolLife.positiveTeacherRelations", "%");
    }

    private void BindPupilWellbeingSurvey()
    {
        Map("PupilWellbeingSurvey.satisfied", "schoolLife.satisfiedPupils", "%");
        Map("PupilWellbeingSurvey.symptoms", "schoolLife.recurringPupilSymptoms", "%");
        Map("PupilWellbeingSurvey.health", "schoolLife.healthyPupils", "%");
    }

    private void BindPupilHabitsSurvey()
    {
        Map("PupilHabitsSurvey.active", "schoolLife.activePupils", "%");
        Map("PupilHabitsSurvey.vegetables", "schoolLife.vegetableIntakePupils", "%");
        Map("PupilHabitsSurvey.softDrinks", "schoolLife.softDrinksPupils", "%");
    }

    private void BindHomeExperienceSurvey()
    {
        Map("HomeExperienceSurvey.ownRoom", "childhood.ownRoom", "%");
        Map("HomeExperienceSurvey.costBarrier", "childhood.missedActivities", "%");
    }

    private void BindYouthLeisureSurvey()
    {
        Map("YouthLeisureSurvey.cinema", "culture.youthCinema", "%");
        Map("YouthLeisureSurvey.museum", "culture.youthMuseum", "%");
    }

    private void BindAdoptionFigures()
    {
        Map("AdoptionFigures.duringYear", "childhood.adoptionsDuringYear", "adoptions");
        Map("AdoptionFigures.children", "childhood.adoptedChildren", "children");
    }

    private void BindChildFamilyBenefits()
    {
        Map("ChildFamilyBenefits.shareOfIncome", "childhood.familyBenefitIncomeShare", "%");
        Map("ChildFamilyBenefits.coverage", "childhood.familyBenefitCoverage", "%");
    }

    private void BindYouthLowIncome()
    {
        Map("YouthLowIncome.current", "childhood.relativeYouthPoverty", "%");
        Map("YouthLowIncome.persistent", "childhood.persistentYouthPoverty", "%");
    }

    private void BindYouthHousingConditions()
    {
        Map("YouthHousingConditions.crowding", "housing.youthCrowding", "%");
    }

    private void BindYearNineMerit()
    {
        Map("YearNineMerit.girls", "education.meritGirls", "points");
        Map("YearNineMerit.boys", "education.meritBoys", "points");
    }

    private void BindLabourMigrationFamilies()
    {
        Map("LabourMigrationFamilies.children", "migration.labourMigrantChildren", "children");
    }

    private void BindEnvironmentalInnovation()
    {
        Map("EnvironmentalInnovation.enterprises", "business.greenInnovators", "enterprises");
        Map("EnvironmentalInnovation.share", "business.greenInnovationShare", "%");
        Map("EnvironmentalInnovation.margin", "business.greenInnovationMargin", "percentage points");
    }

    private void BindDigitalEnvironmentalTools()
    {
        Map("DigitalEnvironmentalTools.energy", "digital.digitalEnergySavings", "%");
    }

    private void BindNicotinePouchListings()
    {
        Map("NicotinePouchListings.listings", "consumerProducts.nicotinePouchListings", "listings");
        Map("NicotinePouchListings.median", "consumerProducts.medianNicotineContent", "mg/pouch");
    }

    private void BindCollectionNetwork()
    {
        Map("CollectionNetwork.stations", "environment.recyclingStations", "sites");
    }

    private void BindPackagingFlows()
    {
        Map("PackagingFlows.supply", "environment.reportedPackagingSupply", "tonnes");
        Map("PackagingFlows.collected", "environment.collectedPackaging", "tonnes");
        Map("PackagingFlows.recycled", "environment.recycledPackaging", "tonnes");
        Map("PackagingFlows.rate", "environment.reportedPackagingRate", "%");
    }

    private void BindNitrogenOxideSources()
    {
        Map("NitrogenOxideSources.machinery", "environment.machineryNitrogenOxides", "tonnes");
        Map("NitrogenOxideSources.power", "environment.powerNitrogenOxides", "tonnes");
        Map("NitrogenOxideSources.domestic", "environment.domesticNitrogenOxides", "tonnes");
        Map("NitrogenOxideSources.international", "environment.internationalNitrogenOxides", "tonnes");
        Map("NitrogenOxideSources.products", "environment.productsNitrogenOxides", "tonnes");
    }

    private void BindMineralFertiliserSales()
    {
        Map("MineralFertiliserSales.nitrogen", "agriculture.nitrogenSales", "thousand tonnes");
        Map("MineralFertiliserSales.phosphorus", "agriculture.phosphorusSales", "thousand tonnes");
        Map("MineralFertiliserSales.potassium", "agriculture.potassiumSales", "thousand tonnes");
    }

    private void BindCropNitrogenInputs()
    {
        Map("CropNitrogenInputs.available", "agriculture.availableCropNitrogen", "tonnes");
        Map("CropNitrogenInputs.mineral", "agriculture.mineralCropNitrogen", "tonnes");
        Map("CropNitrogenInputs.manure", "agriculture.manureCropNitrogen", "tonnes");
    }

    private void BindForestLandAssessments()
    {
        Map("ForestLandAssessments.units", "forestry.forestTaxUnits", "tax units");
        Map("ForestLandAssessments.area", "forestry.assessedForestArea", "hectares");
        Map("ForestLandAssessments.value", "forestry.forestValuePerHectare", "SEK/ha");
    }

    private void BindNatureReserveDecisions()
    {
        Map("NatureReserveDecisions.county", "nature.countyReserveDecisions", "decisions");
        Map("NatureReserveDecisions.local", "nature.localReserveDecisions", "decisions");
    }

    private void BindIndustrialEnergyWithTransport()
    {
        Map("IndustrialEnergyWithTransport.total", "energy.industryEnergyWithTransport", "GWh");
        Map("IndustrialEnergyWithTransport.electricity", "energy.industryPowerWithTransport", "GWh");
        Map("IndustrialEnergyWithTransport.biofuels", "energy.industryBiofuelsWithTransport", "GWh");
    }

    private void BindRegionalEnvironmentalOutput()
    {
        Map("RegionalEnvironmentalOutput.valueAdded", "environmentalEconomy.environmentalValueAdded", "SEK million");
        Map("RegionalEnvironmentalOutput.employed", "environmentalEconomy.environmentalJobs", "persons");
    }

    private void BindFixedInvestment()
    {
        Map("FixedInvestment.current", "economy.fixedInvestmentCurrent", "SEK million");
        Map("FixedInvestment.constant", "economy.fixedInvestmentConstant", "SEK million (2020 prices)");
        Map("FixedInvestment.volumeChange", "economy.investmentVolumeChange", "%");
    }

    private void BindNationalConsumptionFootprint()
    {
        Map("NationalConsumptionFootprint.emissions", "climate.consumptionEmissionsTotal", "million tonnes CO₂e");
    }

    private void BindProductUseFootprint()
    {
        Map("ProductUseFootprint.emissions", "climate.productUseCarbon", "kt CO₂e");
    }

    private void BindAdultMentalWellbeing()
    {
        Map("AdultMentalWellbeing.stress", "healthEquity.adultStress", "%");
        Map("AdultMentalWellbeing.distress", "healthEquity.adultSeriousDistress", "%");
        Map("AdultMentalWellbeing.wellbeing", "healthEquity.adultWellbeing", "%");
    }

    private void BindHealthByIncome()
    {
        Map("HealthByIncome.lowest", "healthEquity.goodHealthLowestIncome", "%");
        Map("HealthByIncome.highest", "healthEquity.goodHealthHighestIncome", "%");
    }

    private void BindAdultActivityLevels()
    {
        Map("AdultActivityLevels.active", "livingHabits.adultsActiveWeekly", "%");
        Map("AdultActivityLevels.sedentary", "livingHabits.adultsSittingDaily", "%");
    }

    private void BindAdultTrust()
    {
        Map("AdultTrust.people", "socialConditions.lowPersonalTrust", "%");
        Map("AdultTrust.institutions", "socialConditions.lowInstitutionalTrust", "%");
    }

    private void BindForgoneMedicalCare()
    {
        Map("ForgoneMedicalCare.share", "healthEquity.skippedCareShare", "%");
        Map("ForgoneMedicalCare.lower", "healthEquity.skippedCareLower", "%");
        Map("ForgoneMedicalCare.upper", "healthEquity.skippedCareUpper", "%");
        Map("ForgoneMedicalCare.responses", "healthEquity.skippedCareResponses", "responses");
    }

    private void BindRegisteredDiabetes()
    {
        Map("RegisteredDiabetes.newCases", "healthEquity.registeredDiabetesIncidence", "per 100,000 people");
        Map("RegisteredDiabetes.prevalence", "healthEquity.registeredDiabetesPrevalence", "per 100,000 people");
    }

    private void BindSoftwareOccupationLinks()
    {
        Map("SoftwareOccupationLinks.skills", "work.developerSkills", "skills");
        Map("SoftwareOccupationLinks.titles", "work.developerTitles", "titles");
        Map("SoftwareOccupationLinks.groups", "work.developerInternationalGroups", "groups");
    }

    private void BindOccupationPayFacts()
    {
        Map("OccupationPayFacts.basic", "work.developerBasicPay", "SEK/month");
        Map("OccupationPayFacts.monthly", "work.developerMonthlyPay", "SEK/month");
        Map("OccupationPayFacts.employees", "work.developerEmployees", "persons");
    }

    private void BindFamilyWorkingHours()
    {
        Map("FamilyWorkingHours.women", "work.mothersWeeklyHours", "hours/week");
        Map("FamilyWorkingHours.men", "work.fathersWeeklyHours", "hours/week");
    }

    private void BindEducationMatchFacts()
    {
        Map("EducationMatchFacts.employees", "work.employeesWithMatchData", "persons");
        Map("EducationMatchFacts.full", "work.fullyMatchedShare", "%");
        Map("EducationMatchFacts.partial", "work.partlyMatchedShare", "%");
    }

    private void BindAircraftRegistrationFacts()
    {
        Map("AircraftRegistrationFacts.listed", "transport.aircraftWithoutRemoval", "records");
        Map("AircraftRegistrationFacts.removed", "transport.removedAircraft", "records");
    }

    private void BindSummerMarriages()
    {
        Map("SummerMarriages.june", "demography.juneMarriages", "events");
        Map("SummerMarriages.july", "demography.julyMarriages", "events");
        Map("SummerMarriages.august", "demography.augustMarriages", "events");
    }

    private void BindAdoptionFacts()
    {
        Map("AdoptionFacts.all", "demography.newlyAdoptedPeople", "persons");
        Map("AdoptionFacts.children", "demography.newlyAdoptedChildren", "persons");
        Map("AdoptionFacts.adults", "demography.newlyAdoptedAdults", "persons");
    }

    private void BindPopulationMortalityRates()
    {
        Map("PopulationMortalityRates.infants", "demography.infantDeathsPerThousand", "per 1,000 live births");
        Map("PopulationMortalityRates.allAges", "demography.populationDeathRate", "per 1,000");
    }

    private void BindChildSurveyHealth()
    {
        Map("ChildSurveyHealth.good", "environmentalHealth.childrenGoodHealth", "%");
        Map("ChildSurveyHealth.asthma", "environmentalHealth.childrenWithAsthma", "%");
        Map("ChildSurveyHealth.pollen", "environmentalHealth.childrenPollenSymptoms", "%");
    }

    private void BindChildGreenSpace()
    {
        Map("ChildGreenSpace.access", "environmentalHealth.childGreenSpaceAccess", "%");
        Map("ChildGreenSpace.visits", "environmentalHealth.childGreenSpaceVisits", "%");
    }

    private void BindChildHousingConditions()
    {
        Map("ChildHousingConditions.damp", "environmentalHealth.childMouldSigns", "%");
        Map("ChildHousingConditions.heat", "environmentalHealth.childExcessHeat", "%");
    }

    private void BindSchoolTravelFacts()
    {
        Map("SchoolTravelFacts.active", "environmentalHealth.walkingOrCyclingToSchool", "%");
        Map("SchoolTravelFacts.car", "environmentalHealth.drivenToSchool", "%");
        Map("SchoolTravelFacts.other", "environmentalHealth.otherSchoolTravel", "%");
    }

    private void BindSchoolYearSupplements()
    {
        Map("SchoolYearSupplements.extra", "studentFinance.academicExtraRecipients", "persons");
        Map("SchoolYearSupplements.boarding", "studentFinance.academicBoardingRecipients", "persons");
    }

    private void BindAcademicRetrainingFacts()
    {
        Map("AcademicRetrainingFacts.recipients", "studentFinance.academicTransitionStudents", "persons");
        Map("AcademicRetrainingFacts.paid", "studentFinance.academicTransitionPayments", "SEK million");
    }

    private void BindAcademicSchoolFacts()
    {
        Map("AcademicSchoolFacts.recipients", "studentFinance.academicSchoolStudents", "persons");
        Map("AcademicSchoolFacts.paid", "studentFinance.academicSchoolPayments", "SEK million");
    }

    private void BindAcademicFinanceFacts()
    {
        Map("AcademicFinanceFacts.recipients", "studentFinance.academicFinanceStudents", "persons");
        Map("AcademicFinanceFacts.domestic", "studentFinance.academicDomesticStudents", "persons");
        Map("AcademicFinanceFacts.abroad", "studentFinance.academicStudentsAbroad", "persons");
        Map("AcademicFinanceFacts.paid", "studentFinance.academicFinancePaid", "SEK million");
        Map("AcademicFinanceFacts.exchange", "studentFinance.academicExchangeStudents", "persons");
    }

    private void BindAcademicEntryFacts()
    {
        Map("AcademicEntryFacts.recipients", "studentFinance.academicEntryStudents", "persons");
        Map("AcademicEntryFacts.paid", "studentFinance.academicEntryPayments", "SEK million");
    }

    private void BindBiographicalCoverageFacts()
    {
        Map("BiographicalCoverageFacts.people", "culture.personArticles", "articles");
        Map("BiographicalCoverageFacts.women", "culture.womenArticles", "articles");
        Map("BiographicalCoverageFacts.men", "culture.menArticles", "articles");
        Map("BiographicalCoverageFacts.unspecified", "culture.unspecifiedArticles", "articles");
        Map("BiographicalCoverageFacts.families", "culture.familyArticles", "articles");
    }

    private void BindAnnuityDebtFacts()
    {
        Map("AnnuityDebtFacts.recentBorrowers", "studentDebt.recentAnnuityBorrowers", "persons");
        Map("AnnuityDebtFacts.recentBalance", "studentDebt.recentAnnuityBalance", "SEK million");
        Map("AnnuityDebtFacts.earlierBorrowers", "studentDebt.earlierAnnuityBorrowers", "persons");
        Map("AnnuityDebtFacts.earlierBalance", "studentDebt.earlierAnnuityBalance", "SEK million");
    }

    private void BindSchemeAssessmentFacts()
    {
        Map("SchemeAssessmentFacts.recent", "studentDebt.recentAnnuityAssessment", "SEK million");
        Map("SchemeAssessmentFacts.earlier", "studentDebt.earlierAnnuityAssessment", "SEK million");
    }

    private void BindRecoveryDebtFacts()
    {
        Map("RecoveryDebtFacts.people", "studentDebt.recoveryDebtors", "persons");
        Map("RecoveryDebtFacts.balance", "studentDebt.recoveryBalance", "SEK million");
    }

    private void BindProgrammeAdmissionFacts()
    {
        Map("ProgrammeAdmissionFacts.applicants", "adultEducation.programmeApplicantCount", "persons");
        Map("ProgrammeAdmissionFacts.eligible", "adultEducation.eligibleProgrammeApplicants", "persons");
        Map("ProgrammeAdmissionFacts.admitted", "adultEducation.programmeAdmitted", "persons");
    }

    private void BindProgrammeResultFacts()
    {
        Map("ProgrammeResultFacts.entrants", "adultEducation.programmeEntrants", "persons");
        Map("ProgrammeResultFacts.students", "adultEducation.programmeStudents", "persons");
        Map("ProgrammeResultFacts.graduates", "adultEducation.programmeGraduates", "persons");
        Map("ProgrammeResultFacts.rate", "adultEducation.programmeGraduationRate", "%");
    }

    private void BindFurtherStudyFacts()
    {
        Map("FurtherStudyFacts.eligible", "adultEducation.folkSchoolEligible", "persons");
        Map("FurtherStudyFacts.continued", "adultEducation.postSecondaryWithinOneYear", "%");
        Map("FurtherStudyFacts.university", "adultEducation.universityWithinOneYear", "%");
    }

    private void BindStudyAssociationFacts()
    {
        Map("StudyAssociationFacts.people", "adultEducation.associationLearners", "persons");
        Map("StudyAssociationFacts.circles", "adultEducation.circleLearners", "persons");
    }

    private void BindGenerationMixFacts()
    {
        Map("GenerationMixFacts.hydro", "energy.hydroOutput", "MWh");
        Map("GenerationMixFacts.wind", "energy.windOutput", "MWh");
        Map("GenerationMixFacts.solar", "energy.solarOutput", "MWh");
        Map("GenerationMixFacts.total", "energy.totalPowerOutput", "MWh");
    }

    private void BindWinterWheatFacts()
    {
        Map("WinterWheatFacts.area", "agriculture.winterWheatArea", "hectares");
        Map("WinterWheatFacts.yield", "agriculture.historicalWheatYield", "kg/ha");
        Map("WinterWheatFacts.harvest", "agriculture.winterWheatHarvest", "tonnes");
    }

    private void BindFarmTenureFacts()
    {
        Map("FarmTenureFacts.owned", "agriculture.ownedHoldings", "holdings");
        Map("FarmTenureFacts.leased", "agriculture.leasedHoldings", "holdings");
        Map("FarmTenureFacts.mixed", "agriculture.partlyLeasedHoldings", "holdings");
    }

    private void BindElectionParticipationFacts()
    {
        Map("ElectionParticipationFacts.adults", "elections.participatingAdults", "%");
        Map("ElectionParticipationFacts.young", "elections.youngParticipants", "%");
    }

    private void BindIncomePovertyFacts()
    {
        Map("IncomePovertyFacts.relative", "householdEconomy.relativeIncomePoverty", "%");
        Map("IncomePovertyFacts.persistentRelative", "householdEconomy.persistentIncomePoverty", "%");
        Map("IncomePovertyFacts.basicNeeds", "householdEconomy.basicNeedsPoverty", "%");
        Map("IncomePovertyFacts.persistentBasicNeeds", "householdEconomy.persistentBasicNeedsPoverty", "%");
    }

    private void BindWorkEnvironmentFacts()
    {
        Map("WorkEnvironmentFacts.noise", "work.noisyWorkplaceShare", "%");
        Map("WorkEnvironmentFacts.physical", "work.physicalStrainShare", "%");
        Map("WorkEnvironmentFacts.strain", "work.jobStrainShare", "%");
        Map("WorkEnvironmentFacts.care", "work.occupationalCareShare", "%");
    }

    private void BindJoblessnessFacts()
    {
        Map("JoblessnessFacts.unemployed", "work.unemployedLabourShare", "%");
        Map("JoblessnessFacts.longTerm", "work.longUnemployedLabourShare", "%");
    }

    private void BindYouthParticipationFacts()
    {
        Map("YouthParticipationFacts.people", "work.youthOutsideCount", "thousand persons");
        Map("YouthParticipationFacts.share", "work.youthOutsideShare", "%");
    }

    private void BindAntenatalParticipationFacts()
    {
        Map("AntenatalParticipationFacts.early", "maternalHealth.earlyRegistrationShare", "%");
        Map("AntenatalParticipationFacts.support", "maternalHealth.parentSupportShare", "%");
        Map("AntenatalParticipationFacts.smoking", "maternalHealth.pregnancySmokingShare", "%");
    }

    private void BindNotificationFacts()
    {
        Map("NotificationFacts.tickBorneEncephalitis", "health.tbeNotifications", "cases");
        Map("NotificationFacts.tuberculosis", "health.tuberculosisNotifications", "cases");
    }

    private void BindTrafficSleepFacts()
    {
        Map("TrafficSleepFacts.women", "healthEquity.trafficSleepWomen", "%");
        Map("TrafficSleepFacts.men", "healthEquity.trafficSleepMen", "%");
    }

    private void BindBreakfastFacts()
    {
        Map("BreakfastFacts.girls", "schoolLife.weekdayBreakfastGirls", "%");
        Map("BreakfastFacts.boys", "schoolLife.weekdayBreakfastBoys", "%");
    }

    private void BindPupilConfidenceFacts()
    {
        Map("PupilConfidenceFacts.girls", "schoolLife.selfEsteemGirls", "%");
        Map("PupilConfidenceFacts.boys", "schoolLife.selfEsteemBoys", "%");
    }

    private void BindWinterDesignFacts()
    {
        Map("WinterDesignFacts.kirunaOneDay", "housing.kirunaDayDesign", "°C");
        Map("WinterDesignFacts.kirunaSevenDays", "housing.kirunaWeekDesign", "°C");
        Map("WinterDesignFacts.stockholmOneDay", "housing.stockholmDayDesign", "°C");
        Map("WinterDesignFacts.stockholmSevenDays", "housing.stockholmWeekDesign", "°C");
        Map("WinterDesignFacts.malmoOneDay", "housing.malmoDayDesign", "°C");
        Map("WinterDesignFacts.malmoSevenDays", "housing.malmoWeekDesign", "°C");
    }

    private void BindApartmentLayoutFacts()
    {
        Map("ApartmentLayoutFacts.oneRoom", "housing.oneRoomKitchen", "dwellings");
        Map("ApartmentLayoutFacts.twoRooms", "housing.twoRoomKitchen", "dwellings");
        Map("ApartmentLayoutFacts.threeRooms", "housing.threeRoomKitchen", "dwellings");
    }

    private void BindRentalSurveyFacts()
    {
        Map("RentalSurveyFacts.annual", "housing.annualSquareMetreRent", "SEK/m²");
        Map("RentalSurveyFacts.margin", "housing.annualRentMargin", "SEK/m²");
        Map("RentalSurveyFacts.private", "housing.privateSquareMetreRent", "SEK/m²");
        Map("RentalSurveyFacts.municipal", "housing.municipalSquareMetreRent", "SEK/m²");
        Map("RentalSurveyFacts.change", "housing.meanRentChange", "%");
        Map("RentalSurveyFacts.changeMargin", "housing.rentChangeMargin", "percentage points");
    }

    private void BindReassessmentFacts()
    {
        Map("ReassessmentFacts.industrialUnits", "propertyMarket.industrialUnitsReviewed", "tax units");
        Map("ReassessmentFacts.industrialRatio", "propertyMarket.industrialReassessment", "ratio");
        Map("ReassessmentFacts.farmUnits", "propertyMarket.farmUnitsReviewed", "tax units");
        Map("ReassessmentFacts.farmRatio", "propertyMarket.farmReassessment", "ratio");
    }

    private void BindTreeDensityFacts()
    {
        Map("TreeDensityFacts.outside", "forestry.largeTreesOutside", "trees/ha");
        Map("TreeDensityFacts.all", "forestry.largeTreesIncludingProtected", "trees/ha");
    }

    private void BindSiteProductivityFacts()
    {
        Map("SiteProductivityFacts.inside", "forestry.protectedSitePotential", "m³sk/ha/year");
        Map("SiteProductivityFacts.outside", "forestry.unprotectedSitePotential", "m³sk/ha/year");
        Map("SiteProductivityFacts.all", "forestry.overallSitePotential", "m³sk/ha/year");
    }

    private void BindSeedlingStandFacts()
    {
        Map("SeedlingStandFacts.cultivated", "forestry.cultivatedSeedlings", "thousand hectares");
        Map("SeedlingStandFacts.other", "forestry.otherSeedlings", "thousand hectares");
    }

    private void BindWoodHabitatFacts()
    {
        Map("WoodHabitatFacts.inside", "forestEcology.protectedDeadWood", "m³/ha");
        Map("WoodHabitatFacts.outside", "forestEcology.unprotectedDeadWood", "m³/ha");
    }

    private void BindVegetationLayerFacts()
    {
        Map("VegetationLayerFacts.bottom", "forestEcology.bottomLayerCover", "%");
        Map("VegetationLayerFacts.field", "forestEcology.fieldLayerCover", "%");
    }

    private void BindWeeklySymptomFacts()
    {
        Map("WeeklySymptomFacts.headache", "environmentalHealth.weeklyHeadache", "%");
        Map("WeeklySymptomFacts.fatigue", "environmentalHealth.weeklyFatigue", "%");
    }

    private void BindIndoorHeatFacts()
    {
        Map("IndoorHeatFacts.houses", "environmentalHealth.houseHeatDaily", "%");
        Map("IndoorHeatFacts.flats", "environmentalHealth.flatHeatDaily", "%");
        Map("IndoorHeatFacts.flatLower", "environmentalHealth.flatHeatLower", "%");
        Map("IndoorHeatFacts.flatUpper", "environmentalHealth.flatHeatUpper", "%");
    }

    private void BindGreenAccessFacts()
    {
        Map("GreenAccessFacts.withDisability", "environmentalHealth.greenWithDisability", "%");
        Map("GreenAccessFacts.withoutDisability", "environmentalHealth.greenWithoutDisability", "%");
    }

    private void BindClimateConcernFacts()
    {
        Map("ClimateConcernFacts.compulsory", "climate.compulsoryClimateConcern", "%");
        Map("ClimateConcernFacts.secondary", "climate.secondaryClimateConcern", "%");
        Map("ClimateConcernFacts.higher", "climate.higherClimateConcern", "%");
    }

    private void BindServiceCostsFacts()
    {
        Map("ServiceCostsFacts.parks", "publicAdministration.parkNetCost", "SEK per resident");
        Map("ServiceCostsFacts.tourism", "publicAdministration.tourismNetCost", "SEK per resident");
    }

    private void BindCrimeReportsFacts()
    {
        Map("CrimeReportsFacts.all", "publicSafety.reportedCrimeRate", "offences per 100,000 residents");
        Map("CrimeReportsFacts.burglary", "publicSafety.residentialBurglaryRate", "offences per 100,000 residents");
    }

    private void BindRoadTransportFacts()
    {
        Map("RoadAccessFacts.chargers", "transport.publicChargingPoints", "charging points");
        Map("RoadAccessFacts.ultraFast", "transport.ultraFastPoints", "charging points");
        Map("RoadAccessFacts.cycleways", "transport.cyclewayMetres", "metres");

        Map("CarOwnershipFacts.all", "transport.carsPerThousand", "cars per 1,000 residents");
        Map("CarOwnershipFacts.electric", "transport.electricCarsPerThousand", "cars per 1,000 residents");
    }

    private void BindGigabitAccessFacts()
    {
        Map("GigabitAccessFacts.dense", "connectivity.denseGigabit", "%");
        Map("GigabitAccessFacts.sparse", "connectivity.sparseGigabit", "%");
    }

    private void BindTenureMixFacts()
    {
        Map("TenureMixFacts.rental", "housing.rentalStockShare", "%");
        Map("TenureMixFacts.cooperative", "housing.cooperativeStockShare", "%");
    }

    private void BindPropertyTransfersFacts()
    {
        Map("PropertyTransfersFacts.houses", "propertyMarket.soldHouses", "sales");
        Map("PropertyTransfersFacts.holidayHomes", "propertyMarket.soldHolidayHomes", "sales");
    }

    private void BindDeviceProvision()
    {
        Map("MobilityAidsFacts.rollators", "assistiveTechnology.prescribedRollators", "devices");
        Map("MobilityAidsFacts.walkingFrames", "assistiveTechnology.prescribedWalkingFrames", "devices");

        Map("SensoryAidsFacts.hearingAids", "assistiveTechnology.prescribedHearingAids", "devices");
        Map("SensoryAidsFacts.videoMagnifiers", "assistiveTechnology.prescribedVideoMagnifiers", "devices");
    }

    private void BindWaterDemandFacts()
    {
        Map("WaterDemandFacts.households", "water.householdWaterPerResident", "m³ per resident");
        Map("WaterDemandFacts.industry", "water.industrialWaterPerResident", "m³ per resident");
    }

    private void BindProtectedSharesFacts()
    {
        Map("ProtectedSharesFacts.land", "nature.protectedLandPercent", "%");
        Map("ProtectedSharesFacts.inlandWater", "nature.protectedInlandWaterPercent", "%");
    }

    private void BindResearchIntensityFacts()
    {
        Map("ResearchIntensityFacts.business", "researchAndDevelopment.businessResearchPerResident", "SEK per resident");
        Map("ResearchIntensityFacts.higherEducation", "researchAndDevelopment.universityResearchPerResident", "SEK per resident");
    }

    private void BindAirReleasesFacts()
    {
        Map("AirReleasesFacts.nitrogenOxides", "environment.nitrogenOxidesPerResident", "kg per resident");
        Map("AirReleasesFacts.ammonia", "environment.ammoniaPerResident", "kg per resident");
    }

    private void BindSectorFootprintFacts()
    {
        Map("SectorFootprintFacts.transport", "climate.transportCarbonPerResident", "tonnes CO₂e per resident");
        Map("SectorFootprintFacts.industry", "climate.industryCarbonPerResident", "tonnes CO₂e per resident");
    }

    private void BindNeighbourhoodIncomeFacts()
    {
        Map("NeighbourhoodIncomeFacts.majorChallenges", "householdEconomy.neighbourhoodIncomeChallenged", "%");
        Map("NeighbourhoodIncomeFacts.veryGoodConditions", "householdEconomy.neighbourhoodIncomeAdvantaged", "%");
    }

    private void BindEarlyMortalityFacts()
    {
        Map("EarlyMortalityFacts.majorChallenges", "healthEquity.earlyMortalityChallenged", "deaths per 100,000");
        Map("EarlyMortalityFacts.veryGoodConditions", "healthEquity.earlyMortalityAdvantaged", "deaths per 100,000");
    }

    private void BindAreaProgressionFacts()
    {
        Map("AreaProgressionFacts.majorChallenges", "education.areaProgressionChallenged", "%");
        Map("AreaProgressionFacts.veryGoodConditions", "education.areaProgressionAdvantaged", "%");
    }

    private void BindAreaLongevityFacts()
    {
        Map("AreaLongevityFacts.majorChallenges", "lifeExpectancy.areaLongevityChallenged", "years");
        Map("AreaLongevityFacts.veryGoodConditions", "lifeExpectancy.areaLongevityAdvantaged", "years");
    }

    private void BindDigitalParticipationFacts()
    {
        Map("InternetReachFacts.home", "digitalInclusion.internetAtHome", "%");
        Map("InternetReachFacts.recent", "digitalInclusion.recentInternetUsers", "%");

        Map("DigitalSkillsFacts.basicOrHigher", "digitalInclusion.atLeastBasicSkills", "%");
        Map("DigitalSkillsFacts.margin", "digitalInclusion.basicSkillsMargin", "percentage points");

        Map("PrivacyChoicesFacts.location", "digitalInclusion.restrictedLocationAccess", "%");
        Map("PrivacyChoicesFacts.advertising", "digitalInclusion.refusedAdvertisingUse", "%");

        Map("HomeDevicesFacts.television", "digitalInclusion.connectedTelevisions", "%");
        Map("HomeDevicesFacts.console", "digitalInclusion.connectedConsoles", "%");
    }

    private void BindShoppingHabitsFacts()
    {
        Map("ShoppingHabitsFacts.recent", "commerce.recentOnlineBuyers", "%");
        Map("ShoppingHabitsFacts.never", "commerce.neverBoughtOnline", "%");
    }

    private void BindRegionalAccounts()
    {
        Map("RegionalResultsFacts.taxRevenue", "regionalFinance.regionalTaxRevenue", "SEK per resident");
        Map("RegionalResultsFacts.result", "regionalFinance.regionalAnnualResult", "SEK per resident");

        Map("RegionalPositionFacts.equityRatio", "regionalFinance.regionalEquityRatio", "%");
        Map("RegionalPositionFacts.includingPensions", "regionalFinance.regionalEquityWithPensions", "%");

        Map("RegionalProductionFacts.health", "regionalFinance.healthProductionCost", "SEK per resident");
        Map("RegionalProductionFacts.total", "regionalFinance.totalRegionalProductionCost", "SEK per resident");
    }

    private void BindPublicServiceStaffing()
    {
        Map("RegionalStaffingFacts.employees", "publicAdministration.monthlyRegionalEmployees", "persons");
        Map("RegionalStaffingFacts.equivalents", "publicAdministration.regionalFullTimeEquivalents", "full-time equivalents");

        Map("WelfareEmploymentFacts.education", "publicAdministration.educationEmployees", "persons");
        Map("WelfareEmploymentFacts.health", "publicAdministration.healthServiceEmployees", "persons");
        Map("WelfareEmploymentFacts.socialServices", "publicAdministration.socialServiceEmployees", "persons");
    }

    private void BindSchoolRegisterFacts()
    {
        Map("SchoolRegisterFacts.active", "education.activeSchoolUnits", "school units");
        Map("SchoolRegisterFacts.planned", "education.plannedSchoolUnits", "school units");
    }

    private void BindSpecialTransportFacts()
    {
        Map("SpecialTransportFacts.holders", "transport.specialTransportPermits", "persons per 1,000 residents");
        Map("SpecialTransportFacts.use", "transport.specialTransportUse", "%");
    }

    private void BindHealthAndIllness()
    {
        Map("HealthFinancingFacts.total", "health.currentCareSpending", "SEK million");
        Map("HealthFinancingFacts.outOfPocket", "health.directCareSpending", "SEK million");

        Map("CancerDeathFacts.breast", "health.breastCancerDeathRate", "deaths per 100,000 women");
        Map("CancerDeathFacts.prostate", "health.prostateCancerDeathRate", "deaths per 100,000 men");

        Map("RespiratorySeasonFacts.covid", "health.seasonalCovidDeaths", "per 100,000 residents");
        Map("RespiratorySeasonFacts.influenza", "health.seasonalFluDeaths", "per 100,000 residents");

        Map("TobaccoHabitsFacts.smoking", "health.surveyDailySmoking", "%");
        Map("TobaccoHabitsFacts.snuff", "health.surveyDailySnuff", "%");
    }

    private void BindSpecialistWaitingFacts()
    {
        Map("SpecialistWaitingFacts.firstContact", "hospitalCare.completedContactWait", "days");
        Map("SpecialistWaitingFacts.procedure", "hospitalCare.completedProcedureWait", "days");
    }

    private void BindPrimaryResponseFacts()
    {
        Map("PrimaryResponseFacts.assessment", "primaryCare.primaryAssessmentTarget", "%");
        Map("PrimaryResponseFacts.calls", "primaryCare.primaryCallTarget", "%");
    }

    private void BindSicknessBurdenFacts()
    {
        Map("SicknessBurdenFacts.days", "incomeSupport.sicknessRateDays", "days");
        Map("SicknessBurdenFacts.share", "incomeSupport.sicknessRateContributors", "%");
    }

    private void BindInfantSurvivalFacts()
    {
        Map("InfantSurvivalFacts.girls", "maternalHealth.infantMortalityGirls", "deaths per 1,000 births");
        Map("InfantSurvivalFacts.boys", "maternalHealth.infantMortalityBoys", "deaths per 1,000 births");
    }

    private void BindTreatmentNeedsFacts()
    {
        Map("TreatmentNeedsFacts.medical", "healthEquity.unmetMedicalShare", "%");
        Map("TreatmentNeedsFacts.dental", "healthEquity.unmetDentalShare", "%");
    }

    private void BindHousingSurveyFacts()
    {
        Map("HousingSurveyFacts.insured", "housing.insuredHomeShare", "%");
        Map("HousingSurveyFacts.margin", "housing.insuredHomeMargin", "percentage points");
    }

    private void BindLeisureHabitsFacts()
    {
        Map("LeisureHabitsFacts.travel", "culture.weekHolidayShare", "%");
        Map("LeisureHabitsFacts.reading", "culture.weeklyReadingShare", "%");
    }

    private void BindPoliticalParticipationFacts()
    {
        Map("PoliticalParticipationFacts.members", "civilSociety.partyMemberShare", "%");
        Map("PoliticalParticipationFacts.discussion", "civilSociety.politicalDiscussionShare", "%");
    }

    private void BindJobConditionsFacts()
    {
        Map("JobConditionsFacts.mentalStrain", "work.mentalStrainAtWork", "%");
        Map("JobConditionsFacts.lifting", "work.liftingAtWork", "%");
    }

    private void BindSafetySurveyFacts()
    {
        Map("SafetySurveyFacts.exposure", "publicSafety.surveyThreatsOrViolence", "%");
        Map("SafetySurveyFacts.stayedIn", "publicSafety.surveyStayedIn", "%");
    }

    private void BindMedicineSupply()
    {
        Map("MedicineSupplyFacts.shortages", "medicineSupply.medicineShortages", "notices");
        Map("MedicineSupplyFacts.cessations", "medicineSupply.medicineCessations", "notices");

        Map("DentalPrescribingFacts.antibacterials", "medicineSupply.dentalAntibacterials", "prescriptions per 1,000 residents");
        Map("DentalPrescribingFacts.penicillinV", "medicineSupply.dentalPenicillin", "prescriptions per 1,000 residents");
    }

    private void BindDentalServices()
    {
        Map("DentalVisitFacts.visits", "dentalCare.visitsPerAdult", "visits per adult");
        Map("DentalVisitFacts.examined", "dentalCare.adultsExamined", "%");

        Map("ChildDentalFacts.ageThree", "dentalCare.cariesFreeAtThree", "%");
        Map("ChildDentalFacts.ageSix", "dentalCare.cariesFreeAtSix", "%");
        Map("ChildDentalFacts.ageTwelve", "dentalCare.cariesFreeAtTwelve", "%");
    }

    private void BindChildcare()
    {
        Map("PreschoolEnrolmentFacts.children", "childcare.enrolledPreschoolChildren", "children");
        Map("PreschoolEnrolmentFacts.groupSize", "childcare.childrenPerPreschoolGroup", "children per group");

        Map("AfterSchoolFacts.younger", "childcare.afterSchoolSixToNine", "%");
        Map("AfterSchoolFacts.older", "childcare.afterSchoolTenToTwelve", "%");

        Map("EnrolledChildCostFacts.preschool", "childcare.preschoolCostPerChild", "SEK per enrolled child");
        Map("EnrolledChildCostFacts.afterSchool", "childcare.afterSchoolCostPerChild", "SEK per enrolled child");
    }

    private void BindYouthPlacementFacts()
    {
        Map("YouthPlacementFacts.foster", "childhood.fosterPlacements", "persons");
        Map("YouthPlacementFacts.residential", "childhood.residentialPlacements", "persons");
    }

    private void BindParticipationInElections()
    {
        Map("TurnoutReferenceFacts.parliament", "elections.latestParliamentTurnout", "%");
        Map("TurnoutReferenceFacts.europe", "elections.latestEuropeanTurnout", "%");

        Map("CouncilMemberFacts.municipal", "elections.womenOnMunicipalCouncils", "%");
        Map("CouncilMemberFacts.regional", "elections.womenOnRegionalCouncils", "%");
    }

    private void BindUtilityInvestmentFacts()
    {
        Map("UtilityInvestmentFacts.water", "publicAdministration.waterInvestment", "SEK per resident");
        Map("UtilityInvestmentFacts.waste", "publicAdministration.wasteInvestment", "SEK per resident");
    }

    private void BindVisitorPressureFacts()
    {
        Map("VisitorPressureFacts.nights", "tourism.guestNightsPerResident", "per resident");
        Map("VisitorPressureFacts.arrivals", "tourism.arrivalsPerResident", "per resident");
    }

    private void BindTurnoverScaleFacts()
    {
        Map("TurnoverScaleFacts.total", "business.totalBusinessTurnover", "SEK million");
        Map("TurnoverScaleFacts.perResident", "business.turnoverPerResident", "SEK thousand per resident");
    }

    private void BindEnergyUse()
    {
        Map("RenewableCapacityFacts.solar", "energy.installedSolarCapacity", "MW");
        Map("RenewableCapacityFacts.wind", "energy.installedWindCapacity", "MW");

        Map("FinalEnergyFacts.total", "energy.totalFinalEnergy", "MWh");
        Map("FinalEnergyFacts.transport", "energy.transportFinalEnergy", "MWh");
    }

    private void BindCulturalLandscapeFacts()
    {
        Map("CulturalLandscapeFacts.reserves", "nature.designatedCulturalReserves", "reserves");
        Map("CulturalLandscapeFacts.area", "nature.culturalReserveArea", "hectares");
    }

    private void BindArtsProgrammes()
    {
        Map("ArtsStudentFacts.students", "artsEducation.artsStudentsEnrolled", "persons");
        Map("ArtsStudentFacts.completions", "artsEducation.artsCompletions", "persons");

        Map("ArtsProgressionFacts.oneYear", "artsEducation.artsEntryWithinOneYear", "persons");
        Map("ArtsProgressionFacts.threeYears", "artsEducation.artsEntryWithinThreeYears", "persons");
    }

    private void BindYouthActivityFacts()
    {
        Map("YouthActivityFacts.cinema", "culture.teenCinemaAttendance", "%");
        Map("YouthActivityFacts.margin", "culture.teenCinemaMargin", "percentage points");
    }

    private void BindBusinessRobotFacts()
    {
        Map("BusinessRobotFacts.industrial", "digital.industrialRobotUse", "%");
        Map("BusinessRobotFacts.service", "digital.serviceRobotUse", "%");
    }

    private void BindSpecialistServices()
    {
        Map("ClinicalStaffingFacts.contracted", "hospitalCare.contractedFullTime", "%");
        Map("ClinicalStaffingFacts.worked", "hospitalCare.workedFullTime", "%");

        Map("SpecialistSpendingFacts.somatic", "hospitalCare.somaticNetCosts", "SEK per resident");
        Map("SpecialistSpendingFacts.psychiatric", "hospitalCare.psychiatricNetCosts", "SEK per resident");

        Map("SpecialistAdmissionFacts.somatic", "hospitalCare.somaticAdmissions", "admissions per 100,000 residents");
        Map("SpecialistAdmissionFacts.psychiatric", "hospitalCare.psychiatricAdmissions", "admissions per 100,000 residents");

        Map("JointReplacementFacts.knee", "hospitalCare.kneeReplacementStay", "days");
        Map("JointReplacementFacts.hip", "hospitalCare.hipReplacementStay", "days");
    }

    private void BindPrimarySpendingFacts()
    {
        Map("PrimarySpendingFacts.total", "primaryCare.primaryCareNetCosts", "SEK per resident");
        Map("PrimarySpendingFacts.generalPractice", "primaryCare.generalPracticeCosts", "SEK per resident");
    }

    private void BindRegulatedSales()
    {
        Map("AlcoholSalesFacts.includingBeer", "consumerProducts.alcoholIncludingMediumBeer", "litres of pure alcohol per resident aged 15 and over");
        Map("AlcoholSalesFacts.excludingBeer", "consumerProducts.alcoholExcludingMediumBeer", "litres of pure alcohol per resident aged 15 and over");

        Map("SalesPermissionFacts.alcohol", "consumerProducts.alcoholServingPermits", "permits");
        Map("SalesPermissionFacts.tobacco", "consumerProducts.tobaccoRetailPermits", "permits");
    }

    private void BindDrinkingAndGambling()
    {
        Map("RecentDrinkingFacts.currentMethod", "livingHabits.recentDrinkingFromChange", "%");
        Map("RecentDrinkingFacts.earlierMethod", "livingHabits.recentDrinkingBeforeChange", "%");

        Map("GamblingProblemFacts.share", "livingHabits.problemGamblingShare", "%");
        Map("GamblingProblemFacts.responses", "livingHabits.problemGamblingResponses", "responses");
    }

    private void BindTickBorneFacts()
    {
        Map("TickBorneFacts.breakthrough", "health.tbeBreakthrough", "cases");
        Map("TickBorneFacts.other", "health.tbeWithoutBreakthrough", "cases");
        Map("TickBorneFacts.unknown", "health.tbeUnknownStatus", "cases");
    }

    private void BindProcurementCoverageFacts()
    {
        Map("ProcurementCoverageFacts.agreements", "publicAdministration.validFrameworkAgreements", "agreements");
        Map("ProcurementCoverageFacts.suppliers", "publicAdministration.frameworkSuppliers", "organisations");
    }

    private void BindAdultSkills()
    {
        Map("QualificationStatusFacts.active", "adultEducation.activeQualifications", "qualifications");
        Map("QualificationStatusFacts.expired", "adultEducation.expiredQualifications", "qualifications");

        Map("LanguageStudyFacts.students", "adultEducation.swedishLanguageStudents", "students");
        Map("LanguageStudyFacts.passed", "adultEducation.languageCourseProgress", "%");

        Map("AdultEnrolmentFacts.basic", "adultEducation.basicAdultStudents", "students");
        Map("AdultEnrolmentFacts.secondary", "adultEducation.secondaryAdultStudents", "students");

        Map("VocationalTrackFacts.care", "adultEducation.adultCareStudents", "students");
        Map("VocationalTrackFacts.construction", "adultEducation.adultConstructionStudents", "students");
    }

    private void BindAdaptedEducationAndGraduation()
    {
        Map("GraduateFollowUpFacts.vocational", "education.vocationalGraduateEmployment", "%");
        Map("GraduateFollowUpFacts.preparatory", "education.preparatoryGraduateEmployment", "%");

        Map("AdaptedStudentFacts.compulsory", "education.adaptedCompulsoryPupils", "pupils");
        Map("AdaptedStudentFacts.secondary", "education.adaptedSecondaryPupils", "pupils");
    }

    private void BindAdultSpendingFacts()
    {
        Map("AdultSpendingFacts.basic", "educationFinance.basicAdultCost", "SEK per full-time student");
        Map("AdultSpendingFacts.secondary", "educationFinance.secondaryAdultCost", "SEK per full-time student");
    }

    private void BindAgeAndMovement()
    {
        Map("AgeingPopulationFacts.seventy", "demography.residentsFromSeventy", "%");
        Map("AgeingPopulationFacts.eightyFive", "demography.residentsFromEightyFive", "%");

        Map("MigrationByAgeFacts.inward", "demography.workingAgeArrivals", "persons");
        Map("MigrationByAgeFacts.outward", "demography.workingAgeDepartures", "persons");
    }

    private void BindHousingAndConstruction()
    {
        Map("HouseholdCountFacts.total", "housing.allHouseholdCount", "households");
        Map("HouseholdCountFacts.singleAdult", "housing.singleAdultHouseholds", "households");

        Map("ResidentialBuildingFacts.total", "housing.residentialBuildingCount", "buildings");
        Map("ResidentialBuildingFacts.detached", "housing.detachedBuildingCount", "buildings");

        Map("ProjectScaleFacts.small", "housing.smallBuildingProjects", "projects");
        Map("ProjectScaleFacts.large", "housing.largeBuildingProjects", "projects");

        Map("NewRentFacts.twoRooms", "housing.newTwoRoomRent", "SEK per dwelling per month");
        Map("NewRentFacts.threeRooms", "housing.newThreeRoomRent", "SEK per dwelling per month");
    }

    private void BindParentAndYouthServices()
    {
        Map("ParentCircumstanceFacts.education", "childhood.parentsCompulsoryEducation", "%");
        Map("ParentCircumstanceFacts.unemployment", "childhood.parentsLongTermUnemployed", "%");

        Map("YouthWelfareAccountFacts.revenue", "childhood.youthWelfareRevenue", "SEK per resident");
        Map("YouthWelfareAccountFacts.netCost", "childhood.youthWelfareNetCost", "SEK per resident");
    }

    private void BindRefugeeReception()
    {
        Map("AsylumAgeFacts.children", "migration.asylumChildren", "persons");
        Map("AsylumAgeFacts.adults", "migration.asylumAdults", "persons");

        Map("RefugeeArrivalFacts.received", "migration.refugeesReceived", "persons");
        Map("RefugeeArrivalFacts.assigned", "migration.unaccompaniedChildren", "persons");
    }

    private void BindEmploymentAndPay()
    {
        Map("EmploymentByOriginFacts.domestic", "work.domesticBornEmployment", "%");
        Map("EmploymentByOriginFacts.foreignBorn", "work.foreignBornEmployment", "%");

        Map("PensionerShareFacts.sixty", "work.pensionersFromSixty", "%");
        Map("PensionerShareFacts.sixtyFive", "work.pensionersFromSixtyFive", "%");

        Map("GovernmentPayFacts.central", "work.centralMedianSalary", "SEK/month");
        Map("GovernmentPayFacts.regional", "work.regionalMedianSalary", "SEK/month");
        Map("GovernmentPayFacts.local", "work.localMedianSalary", "SEK/month");
    }

    private void BindLandAndBuildings()
    {
        Map("UrbanPopulationFacts.localities", "landUse.urbanLocalities", "localities");
        Map("UrbanPopulationFacts.share", "landUse.urbanPopulationShare", "%");

        Map("LandAreaFacts.agricultural", "landUse.agriculturalLandArea", "hectares");
        Map("LandAreaFacts.forest", "landUse.forestLandExtent", "hectares");

        Map("UrbanGreenSpaceFacts.total", "landUse.urbanGreenArea", "hectares");
        Map("UrbanGreenSpaceFacts.accessible", "landUse.publicGreenArea", "hectares");

        Map("BuildingTotalFacts.buildings", "landUse.buildingCount", "buildings");
        Map("BuildingTotalFacts.groundArea", "landUse.buildingGroundArea", "thousand square metres");

        Map("IslandPopulationFacts.inhabited", "landUse.inhabitedIslands", "islands");
        Map("IslandPopulationFacts.residents", "landUse.islandResidents", "persons");
    }

    private void BindCareUserCostFacts()
    {
        Map("CareUserCostFacts.homeHelp", "elderCare.homeHelpCostPerUser", "SEK per recipient");
        Map("CareUserCostFacts.housing", "elderCare.specialHousingCostPerUser", "SEK per recipient");
    }

    private void BindDisabilitySupport()
    {
        Map("DisabilityAccountFacts.cost", "disabilitySupport.disabilityServiceCost", "SEK per resident");
        Map("DisabilityAccountFacts.netCost", "disabilitySupport.disabilityServiceNetCost", "SEK per resident");

        Map("ParticipatingServiceFacts.housing", "disabilitySupport.supportHousingUnits", "units");
        Map("ParticipatingServiceFacts.dayActivities", "disabilitySupport.supportDayUnits", "units");

        Map("AssistantStaffingFacts.staff", "disabilitySupport.personalAssistantStaff", "persons");
        Map("AssistantStaffingFacts.equivalents", "disabilitySupport.personalAssistantEquivalents", "full-time equivalents");
    }

    private void BindSocialWork()
    {
        Map("FamilyServiceFinanceFacts.cost", "socialWork.familyServiceCost", "SEK per resident");
        Map("FamilyServiceFinanceFacts.revenue", "socialWork.familyServiceRevenue", "SEK per resident");

        Map("SocialStaffingFacts.staff", "socialWork.socialWorkerStaff", "persons");
        Map("SocialStaffingFacts.equivalents", "socialWork.socialWorkerEquivalents", "full-time equivalents");
    }

    private void BindCultureBudgetFacts()
    {
        Map("CultureBudgetFacts.culture", "culture.cultureBudgetShare", "%");
        Map("CultureBudgetFacts.recreation", "culture.recreationBudgetShare", "%");
    }

    private void BindAssistanceHouseholds()
    {
        Map("BenefitFamilyFacts.total", "socialAssistance.assistanceHouseholdCount", "households");
        Map("BenefitFamilyFacts.couplesWithChildren", "socialAssistance.recipientCouplesWithChildren", "households");

        Map("BenefitCostFacts.cost", "socialAssistance.workingAgeAssistanceCost", "SEK per resident aged 18–64");
        Map("BenefitCostFacts.netCost", "socialAssistance.workingAgeAssistanceNetCost", "SEK per resident aged 18–64");
    }

    private void BindBeerOutletFacts()
    {
        Map("BeerOutletFacts.retail", "consumerProducts.beerRetailOutlets", "outlets");
        Map("BeerOutletFacts.serving", "consumerProducts.beerServingOutlets", "outlets");
    }

    private void BindPupilAlcoholFacts()
    {
        Map("PupilAlcoholFacts.gradeNine", "schoolLife.gradeNineDrinking", "%");
        Map("PupilAlcoholFacts.secondary", "schoolLife.secondaryDrinking", "%");
    }

    private void BindTobaccoAndAlcohol()
    {
        Map("TobaccoHabitFacts.smoking", "livingHabits.dailySmokingSurvey", "%");
        Map("TobaccoHabitFacts.snus", "livingHabits.dailySnusSurvey", "%");

        Map("DrinkingRiskFacts.women", "livingHabits.drinkingRiskWomen", "%");
        Map("DrinkingRiskFacts.men", "livingHabits.drinkingRiskMen", "%");
    }

    private void BindSciencePrizeReadings()
    {
        Map("SciencePrizeFacts.physics", "internationalAwards.physicsLaureates", "recipients");
        Map("SciencePrizeFacts.chemistry", "internationalAwards.chemistryLaureates", "recipients");
        Map("SciencePrizeFacts.medicine", "internationalAwards.medicineLaureates", "recipients");
    }

    private void BindWellbeingProfileReadings()
    {
        Map("WellbeingProfileFacts.quality", "qualityOfLife.regionalQualityScore", "index points");
        Map("WellbeingProfileFacts.sustainability", "qualityOfLife.regionalSustainabilityScore", "index points");
    }

    private void BindResidentSurvey()
    {
        Map("ServiceOpinionFacts.response", "publicOpinion.residentSurveyResponse", "%");
        Map("ServiceOpinionFacts.schools", "publicOpinion.schoolSatisfaction", "%");
        Map("ServiceOpinionFacts.care", "publicOpinion.olderCareSatisfaction", "%");

        Map("SafetyOpinionFacts.day", "publicOpinion.safeInDaylight", "%");
        Map("SafetyOpinionFacts.night", "publicOpinion.safeAfterDark", "%");

        Map("PublicTrustFacts.local", "publicOpinion.trustLocalPoliticians", "%");
        Map("PublicTrustFacts.parliament", "publicOpinion.trustLegislators", "%");
    }

    private void BindVolatileCompoundReadings()
    {
        Map("VolatileCompoundFacts.total", "environment.volatileTonnes", "tonnes");
        Map("VolatileCompoundFacts.perResident", "environment.volatilePerResident", "tonnes per resident");
    }

    private void BindOrganicLandReadings()
    {
        Map("OrganicLandFacts.total", "agriculture.organicHectares", "hectares");
        Map("OrganicLandFacts.arable", "agriculture.organicArableHectares", "hectares");
        Map("OrganicLandFacts.pasture", "agriculture.organicPastureHectares", "hectares");
    }

    private void BindEnterpriseBirthReadings()
    {
        Map("EnterpriseBirthFacts.enterprises", "business.newEnterpriseCount", "enterprises");
        Map("EnterpriseBirthFacts.establishments", "business.newEstablishmentCount", "establishments");
    }

    private void BindSupportVolumeReadings()
    {
        Map("SupportVolumeFacts.total", "incomeSupport.supportEquivalents", "full-year equivalents");
        Map("SupportVolumeFacts.sickness", "incomeSupport.sicknessEquivalents", "full-year equivalents");
    }

    private void BindChildCoverageReadings()
    {
        Map("ChildCoverageFacts.first", "immunisation.firstMeaslesDose", "%");
        Map("ChildCoverageFacts.second", "immunisation.secondMeaslesDose", "%");
    }

    private void BindPersistentIncomeReadings()
    {
        Map("PersistentIncomeFacts.relative", "householdEconomy.persistentRelativePoverty", "%");
        Map("PersistentIncomeFacts.absolute", "householdEconomy.persistentAbsolutePoverty", "%");
    }

    private void BindPopulationHealth()
    {
        Map("PrescribingRateFacts.unadjusted", "health.antibioticsPerThousand", "prescriptions per 1,000 residents");
        Map("PrescribingRateFacts.standardised", "health.standardAntibioticRate", "prescriptions per 1,000 residents");

        Map("DiagnosisRateFacts.women", "health.femaleLungCancerRate", "per 100,000 residents");
        Map("DiagnosisRateFacts.men", "health.maleLungCancerRate", "per 100,000 residents");

        Map("AvoidableMortalityFacts.treatable", "health.treatableDeathRate", "per 100,000 residents");
        Map("AvoidableMortalityFacts.preventable", "health.preventableDeathRate", "per 100,000 residents");

        Map("DigitalCareFacts.consultation", "health.positiveDigitalCare", "%");
        Map("DigitalCareFacts.home", "health.positiveHomeVisits", "%");
    }

    private void BindResidentialCare()
    {
        Map("CareParticipantFacts.residents", "elderCare.careSurveyParticipants", "residents");
        Map("CareParticipantFacts.older", "elderCare.careSurveyOlderResidents", "residents");

        Map("CareAntibioticFacts.share", "elderCare.careAntibioticShare", "%");
        Map("CareAntibioticFacts.residents", "elderCare.careAntibioticCount", "residents");
    }

    private void BindAreaProfileReadings()
    {
        Map("AreaProfileFacts.major", "socialConditions.majorAreaChallenges", "areas");
        Map("AreaProfileFacts.other", "socialConditions.otherAreaChallenges", "areas");
    }

    private void BindNeighbourhoodExposure()
    {
        Map("AirDisturbanceFacts.indoors", "environmentalHealth.dailyIndoorExhaust", "%");
        Map("AirDisturbanceFacts.outside", "environmentalHealth.dailyOutdoorExhaust", "%");

        Map("LocalNoiseFacts.road", "environmentalHealth.roadNoiseAnnoyance", "%");
        Map("LocalNoiseFacts.neighbours", "environmentalHealth.neighbourNoiseAnnoyance", "%");
    }

    private void BindHouseholdLifeReadings()
    {
        Map("HouseholdLifeFacts.atThirty", "lifeExpectancy.remainingYearsAtThirty", "years");
        Map("HouseholdLifeFacts.atSixtyFive", "lifeExpectancy.remainingYearsAtSixtyFive", "years");
    }

    private void BindPopulationStructure()
    {
        Map("PopulationAgeFacts.mean", "demography.meanResidentAge", "years");
        Map("PopulationAgeFacts.median", "demography.medianResidentAge", "years");

        Map("DependencyRatioFacts.older", "demography.olderDependencyRatio", "per 100 residents aged 20–64");
        Map("DependencyRatioFacts.younger", "demography.youngDependencyRatio", "per 100 residents aged 20–64");
    }

    private void BindParentDistanceReadings()
    {
        Map("ParentDistanceFacts.near", "childhood.parentWithinTwo", "persons");
        Map("ParentDistanceFacts.far", "childhood.parentBeyondFifty", "persons");
    }

    private void BindReceptionCohortReadings()
    {
        Map("ReceptionCohortFacts.arrival", "migration.settlementAtReception", "persons");
        Map("ReceptionCohortFacts.later", "migration.settlementAfterFive", "persons");
    }

    private void BindEducationAndResearch()
    {
        Map("EducationEntryFacts.secondary", "education.secondaryEligibilityRate", "%");
        Map("EducationEntryFacts.higher", "education.higherEligibilityRate", "%");

        Map("ResearchBudgetFacts.total", "education.coordinatedBudget", "SEK million");
    }

    private void BindLanguageOutcomeReadings()
    {
        Map("LanguageOutcomeFacts.share", "adultEducation.languageApprovalRate", "%");
        Map("LanguageOutcomeFacts.days", "adultEducation.languageApprovalDays", "days");
    }

    private void BindHousingMaterials()
    {
        Map("RentalVacancyFacts.vacant", "housing.vacantRentalHomes", "%");
        Map("RentalVacancyFacts.unlet", "housing.unletRentalHomes", "dwellings");

        Map("ConstructionInputFacts.total", "housing.apartmentCostIndex", "index (1968 = 100)");
        Map("ConstructionInputFacts.materials", "housing.apartmentMaterialIndex", "index (1968 = 100)");

        Map("FrameMaterialFacts.wood", "housing.woodFrameHomes", "dwellings");
        Map("FrameMaterialFacts.concrete", "housing.concreteFrameHomes", "dwellings");
    }

    private void BindRailFootprintReadings()
    {
        Map("RailFootprintFacts.land", "landUse.railwayLand", "hectares");
        Map("RailFootprintFacts.tunnels", "landUse.railwayTunnels", "hectares");
    }

    private void BindConsolidatedDebtReadings()
    {
        Map("ConsolidatedDebtFacts.total", "governmentAccounts.maastrichtLiabilities", "SEK million");
    }

    private void BindBasketPriceReadings()
    {
        Map("BasketPriceFacts.headline", "economy.annualConsumerLink", "index");
        Map("BasketPriceFacts.fixed", "economy.annualFixedLink", "index");
    }

    private void BindEmploymentAndEarnings()
    {
        Map("ManualPayFacts.workers", "work.privateManualWorkers", "employees");
        Map("ManualPayFacts.hourly", "work.manualHourlyEarnings", "SEK/hour");

        Map("PayParityFacts.weighted", "work.standardPayRatio", "%");
        Map("PayParityFacts.unweighted", "work.unweightedPayRatio", "%");

        Map("StaffShortfallFacts.estimate", "work.workerShortage", "persons");
        Map("StaffShortfallFacts.margin", "work.workerShortageMargin", "persons");

        Map("EducationLabourFacts.secondary", "work.secondaryEmploymentCount", "thousand persons");
        Map("EducationLabourFacts.tertiary", "work.tertiaryEmploymentCount", "thousand persons");

        Map("JobAttachmentFacts.permanent", "work.permanentEmployeeCount", "thousand persons");
        Map("JobAttachmentFacts.temporary", "work.temporaryEmployeeCount", "thousand persons");
    }

    private void BindResearchExpenditureAndStaff()
    {
        Map("InternalResearchFacts.total", "researchAndDevelopment.inHouseOutlays", "SEK million");
        Map("InternalResearchFacts.business", "researchAndDevelopment.companyResearchOutlays", "SEK million");

        Map("ExternalResearchFacts.total", "researchAndDevelopment.commissionedOutlays", "SEK million");
        Map("ExternalResearchFacts.abroad", "researchAndDevelopment.foreignResearchOutlays", "SEK million");

        Map("BusinessIntensityFacts.sales", "researchAndDevelopment.researchToSales", "%");
        Map("BusinessIntensityFacts.employment", "researchAndDevelopment.researchToEmployment", "%");

        Map("BusinessResearchTypeFacts.basic", "researchAndDevelopment.basicResearchOutlays", "SEK million");
        Map("BusinessResearchTypeFacts.applied", "researchAndDevelopment.appliedResearchOutlays", "SEK million");

        Map("IndustrialResearchFacts.people", "researchAndDevelopment.industryResearchStaff", "persons");
        Map("IndustrialResearchFacts.equivalents", "researchAndDevelopment.industryResearchEquivalents", "full-time equivalents");
    }

    private void BindAccreditationComparisons()
    {
        Map("VehicleRepairFacts.accreditations", "accreditation.repairAccreditations", "accreditations");
        Map("VehicleRepairFacts.organisations", "accreditation.identifiedRepairOrganisations", "organisations");
        Map("VehicleRepairFacts.undisclosed", "accreditation.repairAccreditationsWithoutId", "accreditations");

        Map("ChemicalAnalysisFacts.accreditations", "accreditation.chemicalAnalysisAccreditations", "accreditations");
        Map("ChemicalAnalysisFacts.organisations", "accreditation.chemicalAnalysisOrganisations", "organisations");

        Map("SystemCertificationFacts.quality", "accreditation.qualitySystemAccreditations", "accreditations");
        Map("SystemCertificationFacts.security", "accreditation.securitySystemAccreditations", "accreditations");
    }

    private void BindEducationComparisons()
    {
        Map("SchoolStaffTimeFacts.agreed", "education.schoolFullTimeAgreements", "%");
        Map("SchoolStaffTimeFacts.actual", "education.schoolFullTimeWork", "%");

        Map("SubjectResultFacts.english", "education.gradeSixEnglish", "%");
        Map("SubjectResultFacts.mathematics", "education.gradeSixMathematics", "%");
        Map("SubjectResultFacts.swedish", "education.gradeSixSwedish", "%");

        Map("MathematicsGradeFacts.above", "education.mathematicsAboveTest", "%");
        Map("MathematicsGradeFacts.below", "education.mathematicsBelowTest", "%");

        Map("ProgrammeRouteFacts.vocational", "education.vocationalRouteEligibility", "%");
        Map("ProgrammeRouteFacts.science", "education.scienceRouteEligibility", "%");
    }

    private void BindEducationFinanceComparisons()
    {
        Map("PupilCostFacts.teaching", "educationFinance.teachingPerPupil", "SEK per pupil");
        Map("PupilCostFacts.meals", "educationFinance.mealsPerPupil", "SEK per pupil");
    }

    private void BindChildcareComparisons()
    {
        Map("PreschoolWorkFacts.staff", "childcare.preschoolStaffEquivalents", "full-time equivalents");
        Map("PreschoolWorkFacts.childrenPerStaff", "childcare.preschoolChildLoad", "children per full-time equivalent");
    }

    private void BindDisabilitySupportComparisons()
    {
        Map("SupportParticipationFacts.housing", "disabilitySupport.supportedHousingRecipients", "persons");
        Map("SupportParticipationFacts.activities", "disabilitySupport.dailyActivityRecipients", "persons");
    }

    private void BindAssistiveTechnologyComparisons()
    {
        Map("WheelchairActivityFacts.purchased", "assistiveTechnology.manualWheelchairsPurchased", "devices");
        Map("WheelchairActivityFacts.issued", "assistiveTechnology.manualWheelchairsIssued", "devices");
        Map("WheelchairActivityFacts.returned", "assistiveTechnology.manualWheelchairsReturned", "devices");
    }

    private void BindNatureComparisons()
    {
        Map("CoastalIndicatorFacts.protectedShare", "nature.marineAreaShare", "%");
        Map("CoastalIndicatorFacts.developedShare", "nature.developedShoreShare", "%");
    }

    private void BindHealthComparisons()
    {
        Map("CancerIncidenceFacts.lung", "health.newLungCancerRate", "per 100,000 residents");
        Map("CancerIncidenceFacts.melanoma", "health.newMelanomaRate", "per 100,000 residents");
    }

    private void BindDentalCareComparisons()
    {
        Map("ToothHealthFacts.youngPeople", "dentalCare.approximalCariesFreeShare", "%");
        Map("ToothHealthFacts.adults", "dentalCare.medianIntactTeeth", "teeth");

        Map("DentalResourceFacts.staff", "dentalCare.dentalStaffEquivalents", "full-time equivalents");
        Map("DentalResourceFacts.cost", "dentalCare.dentalCostPerResident", "SEK per resident");
    }

    private void BindSocialWorkComparisons()
    {
        Map("DependencyServiceFacts.patients", "socialWork.addictionOutpatientCount", "patients");
        Map("DependencyServiceFacts.visits", "socialWork.addictionVisitCount", "visits");
    }

    private void BindPublicAdministrationComparisons()
    {
        Map("LocalSpendingFacts.employment", "publicAdministration.labourMeasuresNetCost", "SEK per resident");
        Map("LocalSpendingFacts.reception", "publicAdministration.refugeeReceptionNetCost", "SEK per resident");
    }

    private void BindWorkComparisons()
    {
        Map("UnionContractFacts.permanent", "work.permanentNonMembers", "thousand persons");
        Map("UnionContractFacts.temporary", "work.temporaryNonMembers", "thousand persons");

        Map("UnemploymentSpellFacts.weeks", "work.meanUnemploymentWeeks", "weeks");
        Map("UnemploymentSpellFacts.margin", "work.unemploymentWeeksMargin", "weeks");

        Map("WeeklyCommitmentFacts.hours", "work.agreedHoursMean", "hours per week");
        Map("WeeklyCommitmentFacts.margin", "work.agreedHoursMargin", "hours per week");

        Map("RemoteFrequencyFacts.frequent", "work.mostlyHomeWorking", "thousand persons");
        Map("RemoteFrequencyFacts.none", "work.noHomeWorking", "thousand persons");

        Map("OlderParticipationFacts.participation", "work.olderParticipationRate", "%");
        Map("OlderParticipationFacts.employment", "work.olderEmploymentRate", "%");

        Map("StudyAndWorkFacts.both", "work.employedYoungStudents", "thousand persons");
        Map("StudyAndWorkFacts.neither", "work.youthOutsideBoth", "thousand persons");
    }

    private void BindLivingHabitsComparisons()
    {
        Map("PupilSubstanceFacts.gradeNine", "livingHabits.gradeNineDrugUse", "%");
        Map("PupilSubstanceFacts.upperSecondary", "livingHabits.upperSchoolDrugUse", "%");

        Map("PupilSmokingFacts.gradeNine", "livingHabits.gradeNineSmoking", "%");
        Map("PupilSmokingFacts.upperSecondary", "livingHabits.upperSchoolSmoking", "%");
    }

    private void BindHealthEquityComparisons()
    {
        Map("AdultWeightStatusFacts.overweight", "healthEquity.adultOverweightShare", "%");
        Map("AdultWeightStatusFacts.obesity", "healthEquity.adultObesityShare", "%");
    }

    private void BindElderCareComparisons()
    {
        Map("ResidentialInfectionFacts.share", "elderCare.careInfectionShare", "%");
        Map("ResidentialInfectionFacts.residents", "elderCare.infectionSurveyResidents", "residents");
    }

    private void BindCultureIndicators()
    {
        Map("CollectionSizesFacts.aeroseum", "culture.collectionSizesAeroseum", "records");
        Map("CollectionSizesFacts.flygvapenmuseum", "culture.collectionSizesFlygvapenmuseum", "records");
        Map("CollectionSizesFacts.arsenalen", "culture.collectionSizesArsenalen", "records");

        Map("LibraryOperationsFacts.longest", "culture.libraryOperationsLongest", "hours per week");
        Map("LibraryOperationsFacts.other", "culture.libraryOperationsOther", "hours per week");
    }

    private void BindHealthIndicators()
    {
        Map("SpecificationCoverageFacts.total", "health.specificationCoverageTotal", "specifications");
        Map("SpecificationCoverageFacts.nursing", "health.specificationCoverageNursing", "specifications");
        Map("SpecificationCoverageFacts.medicines", "health.specificationCoverageMedicines", "specifications");

        Map("AlcoholDeathsFacts.poisoning", "health.alcoholDeathsPoisoning", "per 100,000 residents");
        Map("AlcoholDeathsFacts.liverDisease", "health.alcoholDeathsLiverDisease", "per 100,000 residents");

        Map("CareSpendingProfileFacts.primary", "health.careSpendingProfilePrimary", "SEK per resident");
        Map("CareSpendingProfileFacts.somatic", "health.careSpendingProfileSomatic", "SEK per resident");
    }

    private void BindDemographyIndicators()
    {
        Map("PopulationForecastFacts.fiveYears", "demography.populationForecastFiveYears", "persons");
        Map("PopulationForecastFacts.tenYears", "demography.populationForecastTenYears", "persons");

        Map("AgeProfileFacts.infants", "demography.ageProfileInfants", "persons");
        Map("AgeProfileFacts.centenarians", "demography.ageProfileCentenarians", "persons");

        Map("NaturalChangeFacts.births", "demography.naturalChangeBirths", "persons");
        Map("NaturalChangeFacts.deaths", "demography.naturalChangeDeaths", "persons");
    }

    private void BindFinanceIndicators()
    {
        Map("LocalAssetsFacts.assets", "finance.localAssetsAssets", "SEK per resident");
        Map("LocalAssetsFacts.liabilities", "finance.localAssetsLiabilities", "SEK per resident");
    }

    private void BindEducationIndicators()
    {
        Map("AdultAttainmentFacts.younger", "education.adultAttainmentYounger", "%");
        Map("AdultAttainmentFacts.older", "education.adultAttainmentOlder", "%");
    }

    private void BindElectionsIndicators()
    {
        Map("TurnoutGapFacts.lowest", "elections.turnoutGapLowest", "%");
        Map("TurnoutGapFacts.highest", "elections.turnoutGapHighest", "%");
    }

    private void BindEnvironmentIndicators()
    {
        Map("NearbyServicesFacts.groceries", "environment.nearbyServicesGroceries", "%");
        Map("NearbyServicesFacts.school", "environment.nearbyServicesSchool", "%");
    }

    private void BindHospitalCareIndicators()
    {
        Map("BedOccupancyFacts.occupied", "hospitalCare.bedOccupancyOccupied", "%");
        Map("BedOccupancyFacts.readyToLeave", "hospitalCare.bedOccupancyReadyToLeave", "%");

        Map("StrokeOutcomesFacts.directAdmission", "hospitalCare.strokeOutcomesDirectAdmission", "%");
        Map("StrokeOutcomesFacts.dependentOrDead", "hospitalCare.strokeOutcomesDependentOrDead", "%");
    }

    private void BindHouseholdEconomyIndicators()
    {
        Map("IncomeVulnerabilityFacts.young", "householdEconomy.incomeVulnerabilityYoung", "%");
        Map("IncomeVulnerabilityFacts.workingAge", "householdEconomy.incomeVulnerabilityWorkingAge", "%");
        Map("IncomeVulnerabilityFacts.older", "householdEconomy.incomeVulnerabilityOlder", "%");
    }

    private void BindDigitalInclusionIndicators()
    {
        Map("PublicServiceUseFacts.users", "digitalInclusion.publicServiceUseUsers", "%");
        Map("PublicServiceUseFacts.interaction", "digitalInclusion.publicServiceUseInteraction", "%");

        Map("IdentityUseFacts.people", "digitalInclusion.identityUsePeople", "persons");
        Map("IdentityUseFacts.share", "digitalInclusion.identityUseShare", "%");

        Map("GenerativeAdoptionFacts.people", "digitalInclusion.generativeAdoptionPeople", "persons");
        Map("GenerativeAdoptionFacts.share", "digitalInclusion.generativeAdoptionShare", "%");
        Map("GenerativeAdoptionFacts.margin", "digitalInclusion.generativeAdoptionMargin", "percentage points");
    }

    private void BindCommerceIndicators()
    {
        Map("OnlineOrdersFacts.low", "commerce.onlineOrdersLow", "%");
        Map("OnlineOrdersFacts.high", "commerce.onlineOrdersHigh", "%");
    }

    private void BindLivingHabitsIndicators()
    {
        Map("PupilNicotineFacts.selfPurchase", "livingHabits.pupilNicotineSelfPurchase", "%");
        Map("PupilNicotineFacts.inStore", "livingHabits.pupilNicotineInStore", "%");

        Map("EarlyDrinkingFacts.drinking", "livingHabits.earlyDrinkingDrinking", "%");
        Map("EarlyDrinkingFacts.intoxication", "livingHabits.earlyDrinkingIntoxication", "%");
    }

    private void BindElderCareIndicators()
    {
        Map("OlderPatientOutcomesFacts.hipFractures", "elderCare.olderPatientOutcomesHipFractures", "episodes per 100,000 residents");
        Map("OlderPatientOutcomesFacts.falls", "elderCare.olderPatientOutcomesFalls", "episodes per 100,000 residents");

        Map("CareWorkExtentFacts.fullTime", "elderCare.careWorkExtentFullTime", "%");
        Map("CareWorkExtentFacts.nearFullTime", "elderCare.careWorkExtentNearFullTime", "%");
    }

    private void BindAdultEducationIndicators()
    {
        Map("CoursePassRatesFacts.basic", "adultEducation.coursePassRatesBasic", "%");
        Map("CoursePassRatesFacts.upperSecondary", "adultEducation.coursePassRatesUpperSecondary", "%");
    }

    private void BindWorkIndicators()
    {
        Map("GraduateMatchFacts.employed", "work.graduateMatchEmployed", "graduates");
        Map("GraduateMatchFacts.matching", "work.graduateMatchMatching", "%");
    }

    private void BindRegionalFinanceIndicators()
    {
        Map("RegionalEquityFacts.includingLiability", "regionalFinance.regionalEquityIncludingLiability", "%");
        Map("RegionalEquityFacts.excludingLiability", "regionalFinance.regionalEquityExcludingLiability", "%");
    }

    private void BindChildcareIndicators()
    {
        Map("OpenProvisionFacts.all", "childcare.openProvisionAll", "sites");
        Map("OpenProvisionFacts.familyCentres", "childcare.openProvisionFamilyCentres", "sites");
    }

    private void BindDisabilitySupportIndicators()
    {
        Map("CommunitySupportFacts.homeHelp", "disabilitySupport.communitySupportHomeHelp", "persons");
        Map("CommunitySupportFacts.dayServices", "disabilitySupport.communitySupportDayServices", "persons");
    }

    private void BindConnectivityIndicators()
    {
        Map("SpeedTestsFacts.download", "connectivity.speedTestsDownload", "Mbit/s");
        Map("SpeedTestsFacts.upload", "connectivity.speedTestsUpload", "Mbit/s");
    }

    private void BindSchoolLifeIndicators()
    {
        Map("TeacherTrustFacts.girls", "schoolLife.teacherTrustGirls", "%");
        Map("TeacherTrustFacts.boys", "schoolLife.teacherTrustBoys", "%");

        Map("FamilyTrustFacts.girls", "schoolLife.familyTrustGirls", "%");
        Map("FamilyTrustFacts.boys", "schoolLife.familyTrustBoys", "%");
    }

    private void BindPrimaryCareIndicators()
    {
        Map("HealthCentreRatingsFacts.women", "primaryCare.healthCentreRatingsWomen", "score");
        Map("HealthCentreRatingsFacts.men", "primaryCare.healthCentreRatingsMen", "score");
    }

    private void BindBusinessIndicators()
    {
        Map("InnovationActivityFacts.products", "business.innovationActivityProducts", "enterprises");
        Map("InnovationActivityFacts.processes", "business.innovationActivityProcesses", "enterprises");
    }

    private void BindDigitalIndicators()
    {
        Map("BusinessApplicationsFacts.sales", "digital.businessApplicationsSales", "%");
        Map("BusinessApplicationsFacts.security", "digital.businessApplicationsSecurity", "%");

        Map("DataMethodsFacts.machineLearning", "digital.dataMethodsMachineLearning", "%");
        Map("DataMethodsFacts.language", "digital.dataMethodsLanguage", "%");

        Map("DigitalMarketingFacts.advertising", "digital.digitalMarketingAdvertising", "%");
        Map("DigitalMarketingFacts.procurement", "digital.digitalMarketingProcurement", "%");

        Map("StaffTechnologyFacts.computers", "digital.staffTechnologyComputers", "%");
        Map("StaffTechnologyFacts.portable", "digital.staffTechnologyPortable", "%");
    }

    private void BindResearchAndDevelopmentStatistics()
    {
        Map("PatentDocumentsFacts.applications", "researchAndDevelopment.patentDocumentsApplications", "documents");
        Map("PatentDocumentsFacts.specifications", "researchAndDevelopment.patentDocumentsSpecifications", "documents");
        Map("PatentDocumentsFacts.translations", "researchAndDevelopment.patentDocumentsTranslations", "documents");
    }

    private void BindSportStatistics()
    {
        Map("YouthSportParticipationFacts.children", "sport.youthParticipationChildren", "participations per resident");
        Map("YouthSportParticipationFacts.teens", "sport.youthParticipationTeens", "participations per resident");
        Map("YouthSportParticipationFacts.youngAdults", "sport.youthParticipationYoungAdults", "participations per resident");

        Map("ClubSportsFacts.football", "sport.clubSportsFootball", "participations per resident");
        Map("ClubSportsFacts.aquatics", "sport.clubSportsAquatics", "participations per resident");
        Map("ClubSportsFacts.equestrian", "sport.clubSportsEquestrian", "participations per resident");

        Map("ClubGrantsFacts.clubs", "sport.clubGrantsClubs", "clubs per 10,000 residents");
        Map("ClubGrantsFacts.funding", "sport.clubGrantsFunding", "SEK per resident");
    }

    private void BindPublicAdministrationStatistics()
    {
        Map("StaffAbsenceFacts.overall", "publicAdministration.staffAbsenceOverall", "%");
        Map("StaffAbsenceFacts.extended", "publicAdministration.staffAbsenceExtended", "%");

        Map("StaffHoursFacts.contracted", "publicAdministration.staffHoursContracted", "%");
        Map("StaffHoursFacts.actual", "publicAdministration.staffHoursActual", "%");
    }

    private void BindWorkStatistics()
    {
        Map("EmployerPayFacts.municipal", "work.employerPayMunicipal", "SEK/month");
        Map("EmployerPayFacts.regional", "work.employerPayRegional", "SEK/month");
    }

    private void BindHouseholdEconomyStatistics()
    {
        Map("IncomeByAgeFacts.workingAge", "householdEconomy.incomeByAgeWorkingAge", "SEK");
        Map("IncomeByAgeFacts.older", "householdEconomy.incomeByAgeOlder", "SEK");
    }

    private void BindTaxationStatistics()
    {
        Map("LocalRatesFacts.total", "taxation.localRatesTotal", "%");
        Map("LocalRatesFacts.municipal", "taxation.localRatesMunicipal", "%");
        Map("LocalRatesFacts.regional", "taxation.localRatesRegional", "%");
    }

    private void BindIncomeSupportStatistics()
    {
        Map("CompensatedDaysFacts.younger", "incomeSupport.compensatedDaysYounger", "days");
        Map("CompensatedDaysFacts.older", "incomeSupport.compensatedDaysOlder", "days");
    }

    private void BindFamilySupportStatistics()
    {
        Map("BenefitDaysFacts.parental", "familySupport.benefitDaysParental", "days per recipient");
        Map("BenefitDaysFacts.sickChild", "familySupport.benefitDaysSickChild", "days per recipient");
    }

    private void BindDebtEnforcementStatistics()
    {
        Map("AdultDebtFacts.share", "debtEnforcement.adultDebtShare", "%");
        Map("AdultDebtFacts.median", "debtEnforcement.adultDebtMedian", "SEK");
    }

    private void BindMigrationStatistics()
    {
        Map("EstablishmentOutcomesFacts.working", "migration.establishmentOutcomesWorking", "%");
        Map("EstablishmentOutcomesFacts.studying", "migration.establishmentOutcomesStudying", "%");

        Map("RefugeeParticipationFacts.working", "migration.refugeeParticipationWorking", "%");
        Map("RefugeeParticipationFacts.studying", "migration.refugeeParticipationStudying", "%");
    }

    private void BindHousingStatistics()
    {
        Map("HousingOutputFacts.new", "housing.housingOutputNew", "dwellings per 1,000 residents");
        Map("HousingOutputFacts.includingConversions", "housing.housingOutputIncludingConversions", "dwellings per 1,000 residents");

        Map("FirstRentsFacts.monthly", "housing.firstRentsMonthly", "SEK/dwelling/month");
        Map("FirstRentsFacts.area", "housing.firstRentsArea", "m² per dwelling");
    }

    private void BindTransportStatistics()
    {
        Map("CarTravelFacts.perCar", "transport.carTravelPerCar", "10 km per car");
        Map("CarTravelFacts.perResident", "transport.carTravelPerResident", "10 km per resident");
    }

    private void BindAgricultureStatistics()
    {
        Map("GrasslandFacts.pasture", "agriculture.grasslandPasture", "%");
        Map("GrasslandFacts.meadow", "agriculture.grasslandMeadow", "%");
    }

    private void BindElderCareStatistics()
    {
        Map("CareServiceCostsFacts.cost", "elderCare.careServiceCostsCost", "SEK per resident");
        Map("CareServiceCostsFacts.net", "elderCare.careServiceCostsNet", "SEK per resident");

        Map("MedicinesAtHomeFacts.many", "elderCare.medicinesAtHomeMany", "%");
        Map("MedicinesAtHomeFacts.psychotropics", "elderCare.medicinesAtHomePsychotropics", "%");
    }

    private void BindEnvironmentStatistics()
    {
        Map("CollectedWasteFacts.total", "environment.collectedWasteTotal", "kg per adjusted resident");
        Map("CollectedWasteFacts.bulky", "environment.collectedWasteBulky", "kg per adjusted resident");
        Map("CollectedWasteFacts.packaging", "environment.collectedWastePackaging", "kg per adjusted resident");

        Map("PeatRightsFacts.count", "environment.peatRightsCount", "concessions");
        Map("PeatRightsFacts.area", "environment.peatRightsArea", "hectares");
    }

    private void BindBusinessStatistics()
    {
        Map("BusinessServiceRatingsFacts.permits", "business.businessServiceRatingsPermits", "index");
        Map("BusinessServiceRatingsFacts.inspections", "business.businessServiceRatingsInspections", "index");
    }

    private void BindPublicSafetyStatistics()
    {
        Map("AmbulanceAlarmsFacts.handling", "publicSafety.ambulanceAlarmsHandling", "minutes");
        Map("AmbulanceAlarmsFacts.firstResponse", "publicSafety.ambulanceAlarmsFirstResponse", "responses per 1,000 residents");
    }

    private void BindInjuryPreventionStatistics()
    {
        Map("FallAdmissionRatesFacts.crude", "injuryPrevention.fallAdmissionRatesCrude", "per 100,000 residents");
        Map("FallAdmissionRatesFacts.standardised", "injuryPrevention.fallAdmissionRatesStandardised", "per 100,000 residents");
    }

    private void BindHealthStatistics()
    {
        Map("RespiratoryDeathsFacts.copd", "health.respiratoryDeathsCopd", "per 100,000 residents");
        Map("RespiratoryDeathsFacts.lungCancer", "health.respiratoryDeathsLungCancer", "per 100,000 residents");

        Map("UnmetNeedsFacts.medical", "health.unmetNeedsMedical", "%");
        Map("UnmetNeedsFacts.dental", "health.unmetNeedsDental", "%");
    }

    private void BindLivingHabitsStatistics()
    {
        Map("WeeklyActivityFacts.active", "livingHabits.weeklyActivityActive", "%");
        Map("WeeklyActivityFacts.sitting", "livingHabits.weeklyActivitySitting", "%");
    }

    private void BindImmunisationStatistics()
    {
        Map("ChildhoodDosesFacts.first", "immunisation.childhoodDosesFirst", "%");
        Map("ChildhoodDosesFacts.second", "immunisation.childhoodDosesSecond", "%");
    }

    private void BindEnvironmentalHealthStatistics()
    {
        Map("SummerHeatFacts.nearGreenery", "environmentalHealth.summerHeatNearGreenery", "%");
        Map("SummerHeatFacts.withoutGreenery", "environmentalHealth.summerHeatWithoutGreenery", "%");

        Map("SleepDisruptionFacts.road", "environmentalHealth.sleepDisruptionRoad", "%");
        Map("SleepDisruptionFacts.courtyard", "environmentalHealth.sleepDisruptionCourtyard", "%");
    }

    private void BindStudentFinanceStatistics()
    {
        Map("AbsenceWithdrawalsFacts.recipients", "studentFinance.absenceWithdrawalsRecipients", "persons");
        Map("AbsenceWithdrawalsFacts.withdrawn", "studentFinance.absenceWithdrawalsWithdrawn", "persons");
        Map("AbsenceWithdrawalsFacts.share", "studentFinance.absenceWithdrawalsShare", "%");
    }

    private void BindPropertyMarketStatistics()
    {
        Map("FarmAssessmentsFacts.units", "propertyMarket.farmAssessmentsUnits", "assessed units");
        Map("FarmAssessmentsFacts.value", "propertyMarket.farmAssessmentsValue", "SEK million");
    }

    private void BindChildhoodStatistics()
    {
        Map("ChildResourcesSurveyFacts.ownRoom", "childhood.childResourcesSurveyOwnRoom", "%");
        Map("ChildResourcesSurveyFacts.computer", "childhood.childResourcesSurveyComputer", "%");
    }

    private void BindForestryStatistics()
    {
        Map("TreePopulationFacts.pine", "forestry.treePopulationPine", "million stems");
        Map("TreePopulationFacts.spruce", "forestry.treePopulationSpruce", "million stems");

        Map("ForestBiomassFacts.total", "forestry.forestBiomassTotal", "million tonnes dry weight");
        Map("ForestBiomassFacts.roots", "forestry.forestBiomassRoots", "million tonnes dry weight");

        Map("TimberBalanceFacts.growth", "forestry.timberBalanceGrowth", "million m³sk");
        Map("TimberBalanceFacts.loss", "forestry.timberBalanceLoss", "million m³sk");
        Map("TimberBalanceFacts.natural", "forestry.timberBalanceNatural", "million m³sk");

        Map("HarvestMethodsFacts.finalFelling", "forestry.harvestMethodsFinalFelling", "million m³sk");
        Map("HarvestMethodsFacts.thinning", "forestry.harvestMethodsThinning", "million m³sk");

        Map("ThinningNeedsFacts.total", "forestry.thinningNeedsTotal", "thousand hectares");
        Map("ThinningNeedsFacts.individuals", "forestry.thinningNeedsIndividuals", "thousand hectares");
    }

    private void BindForestEcologyStatistics()
    {
        Map("DecayingWoodFacts.hard", "forestEcology.decayingWoodHard", "million m³");
        Map("DecayingWoodFacts.decayed", "forestEcology.decayingWoodDecayed", "million m³");
    }

    private void BindLandUseStatistics()
    {
        Map("ForestLandFacts.productive", "landUse.forestLandProductive", "thousand hectares");
        Map("ForestLandFacts.unproductive", "landUse.forestLandUnproductive", "thousand hectares");
    }

    private void BindMarineSurveys()
    {
        Map("MarineWildlifePorpoiseSurveyFacts.records", "marineWildlife.porpoiseSurveyRecords", "records");
        Map("MarineWildlifePorpoiseSurveyFacts.detections", "marineWildlife.porpoiseSurveyDetections", "records");

        Map("MarineWildlifeSeabedSurveyFacts.samples", "marineWildlife.seabedSurveySamples", "samples");
        Map("MarineWildlifeSeabedSurveyFacts.names", "marineWildlife.seabedSurveyNames", "names");
    }

    private void BindProductFlowsAndRecycling()
    {
        Map("EnvironmentBatteryFlowsFacts.sold", "environment.batteryFlowsSold", "tonnes");
        Map("EnvironmentBatteryFlowsFacts.collected", "environment.batteryFlowsCollected", "tonnes");

        Map("EnvironmentEquipmentFlowsFacts.sold", "environment.equipmentFlowsSold", "tonnes");
        Map("EnvironmentEquipmentFlowsFacts.collected", "environment.equipmentFlowsCollected", "tonnes");

        Map("EnvironmentPackagingHistoryFacts.market", "environment.packagingHistoryMarket", "tonnes");
        Map("EnvironmentPackagingHistoryFacts.recycled", "environment.packagingHistoryRecycled", "tonnes");
        Map("EnvironmentPackagingHistoryFacts.rate", "environment.packagingHistoryRate", "%");

        Map("EnvironmentRegionalPurchasesFacts.food", "environment.regionalPurchasesFood", "%");
        Map("EnvironmentRegionalPurchasesFacts.fuel", "environment.regionalPurchasesFuel", "%");
        Map("EnvironmentRegionalPurchasesFacts.waste", "environment.regionalPurchasesWaste", "%");
    }

    private void BindVotersAndCandidates()
    {
        Map("ElectionsFirstTimeElectorateFacts.parliament", "elections.firstTimeElectorateParliament", "persons");
        Map("ElectionsFirstTimeElectorateFacts.european", "elections.firstTimeElectorateEuropean", "persons");

        Map("ElectionsTurnoutSurveyFacts.estimate", "elections.turnoutSurveyEstimate", "%");
        Map("ElectionsTurnoutSurveyFacts.margin", "elections.turnoutSurveyMargin", "percentage points");

        Map("ElectionsParliamentSeatsFacts.preference", "elections.parliamentSeatsPreference", "persons");
        Map("ElectionsParliamentSeatsFacts.comparison", "elections.parliamentSeatsComparison", "persons");
        Map("ElectionsParliamentSeatsFacts.total", "elections.parliamentSeatsTotal", "persons");

        Map("ElectionsParliamentaryCandidatesFacts.nominated", "elections.parliamentaryCandidatesNominated", "persons");
        Map("ElectionsParliamentaryCandidatesFacts.elected", "elections.parliamentaryCandidatesElected", "persons");
    }

    private void BindDefenceResearch()
    {
        Map("ResearchAndDevelopmentResearchBudgetFacts.total", "researchAndDevelopment.researchBudgetTotal", "SEK million");
        Map("ResearchAndDevelopmentResearchBudgetFacts.research", "researchAndDevelopment.researchBudgetResearch", "SEK million");
    }

    private void BindInnovationSurveys()
    {
        Map("BusinessInnovationSpendingFacts.earlier", "business.innovationSpendingEarlier", "SEK million");
        Map("BusinessInnovationSpendingFacts.later", "business.innovationSpendingLater", "SEK million");
    }

    private void BindSecondaryOutcomes()
    {
        Map("EducationLeaverSurveyFacts.studying", "education.leaverSurveyStudying", "%");
        Map("EducationLeaverSurveyFacts.unemployed", "education.leaverSurveyUnemployed", "%");

        Map("EducationTeachingCredentialsFacts.compulsory", "education.teachingCredentialsCompulsory", "%");
        Map("EducationTeachingCredentialsFacts.secondary", "education.teachingCredentialsSecondary", "%");

        Map("EducationSecondaryRollFacts.municipal", "education.secondaryRollMunicipal", "persons");
        Map("EducationSecondaryRollFacts.independent", "education.secondaryRollIndependent", "persons");
        Map("EducationSecondaryRollFacts.total", "education.secondaryRollTotal", "persons");

        Map("EducationResidentCompletionFacts.threeYears", "education.residentCompletionThreeYears", "%");
        Map("EducationResidentCompletionFacts.fourYears", "education.residentCompletionFourYears", "%");

        Map("EducationEligibilityTimingFacts.vocational", "education.eligibilityTimingVocational", "%");
        Map("EducationEligibilityTimingFacts.preparatory", "education.eligibilityTimingPreparatory", "%");

        Map("EducationGraduateGradesFacts.vocational", "education.graduateGradesVocational", "points");
        Map("EducationGraduateGradesFacts.preparatory", "education.graduateGradesPreparatory", "points");

        Map("EducationAdaptedCapacityFacts.pupils", "education.adaptedCapacityPupils", "persons");
        Map("EducationAdaptedCapacityFacts.teachers", "education.adaptedCapacityTeachers", "full-time equivalents");

        Map("EducationAfterSchoolFacts.diploma", "education.afterSchoolDiploma", "%");
        Map("EducationAfterSchoolFacts.certificate", "education.afterSchoolCertificate", "%");
    }

    private void BindStudentFunding()
    {
        Map("StudentFinanceApprenticePaymentsFacts.recipients", "studentFinance.apprenticePaymentsRecipients", "persons");
        Map("StudentFinanceApprenticePaymentsFacts.payments", "studentFinance.apprenticePaymentsPayments", "SEK million");

        Map("StudentFinanceSchoolGrantsFacts.study", "studentFinance.schoolGrantsStudy", "persons");
        Map("StudentFinanceSchoolGrantsFacts.boarding", "studentFinance.schoolGrantsBoarding", "persons");
        Map("StudentFinanceSchoolGrantsFacts.extra", "studentFinance.schoolGrantsExtra", "persons");

        Map("StudentFinanceCareerFundingFacts.grants", "studentFinance.careerFundingGrants", "persons");
        Map("StudentFinanceCareerFundingFacts.loans", "studentFinance.careerFundingLoans", "persons");
        Map("StudentFinanceCareerFundingFacts.total", "studentFinance.careerFundingTotal", "persons");

        Map("StudentFinanceStudyPaymentsFacts.grants", "studentFinance.studyPaymentsGrants", "SEK million");
        Map("StudentFinanceStudyPaymentsFacts.loans", "studentFinance.studyPaymentsLoans", "SEK million");
    }

    private void BindPupilReports()
    {
        Map("SchoolLifeOnlineContactFacts.girls", "schoolLife.onlineContactGirls", "%");
        Map("SchoolLifeOnlineContactFacts.boys", "schoolLife.onlineContactBoys", "%");

        Map("SchoolLifeBullyingFrequencyFacts.girls", "schoolLife.bullyingFrequencyGirls", "%");
        Map("SchoolLifeBullyingFrequencyFacts.boys", "schoolLife.bullyingFrequencyBoys", "%");

        Map("SchoolLifeSchoolSymptomsFacts.girls", "schoolLife.schoolSymptomsGirls", "%");
        Map("SchoolLifeSchoolSymptomsFacts.boys", "schoolLife.schoolSymptomsBoys", "%");
    }

    private void BindHomeAndResidentialCare()
    {
        Map("ElderCareHomeHelpCoverageFacts.younger", "elderCare.homeHelpCoverageYounger", "%");
        Map("ElderCareHomeHelpCoverageFacts.older", "elderCare.homeHelpCoverageOlder", "%");

        Map("ElderCareMedicineBurdenFacts.multiple", "elderCare.medicineBurdenMultiple", "%");
        Map("ElderCareMedicineBurdenFacts.psychotropic", "elderCare.medicineBurdenPsychotropic", "%");
    }

    private void BindAgeAndFertility()
    {
        Map("DemographyOlderAgeSharesFacts.allOlder", "demography.olderAgeSharesAllOlder", "%");
        Map("DemographyOlderAgeSharesFacts.younger", "demography.olderAgeSharesYounger", "%");

        Map("DemographyBirthRatesFacts.all", "demography.birthRatesAll", "births per 1,000 women");
        Map("DemographyBirthRatesFacts.younger", "demography.birthRatesYounger", "births per 1,000 women");
        Map("DemographyBirthRatesFacts.middle", "demography.birthRatesMiddle", "births per 1,000 women");
        Map("DemographyBirthRatesFacts.older", "demography.birthRatesOlder", "births per 1,000 women");
    }

    private void BindAsylumHousing()
    {
        Map("MigrationReceptionPlacesFacts.agency", "migration.receptionPlacesAgency", "persons");
        Map("MigrationReceptionPlacesFacts.own", "migration.receptionPlacesOwn", "persons");
        Map("MigrationReceptionPlacesFacts.other", "migration.receptionPlacesOther", "persons");
        Map("MigrationReceptionPlacesFacts.total", "migration.receptionPlacesTotal", "persons");
    }

    private void BindEnergyAndInterruptions()
    {
        Map("EnergyPerResidentFacts.households", "energy.energyPerResidentHouseholds", "MWh per resident");
        Map("EnergyPerResidentFacts.electricity", "energy.energyPerResidentElectricity", "MWh per resident");

        Map("EnergyPowerInterruptionsFacts.minutes", "energy.powerInterruptionsMinutes", "minutes per customer");
        Map("EnergyPowerInterruptionsFacts.frequent", "energy.powerInterruptionsFrequent", "%");
    }

    private void BindLocalRevenues()
    {
        Map("FinanceLocalRevenueFacts.taxes", "finance.localRevenueTaxes", "SEK per resident");
        Map("FinanceLocalRevenueFacts.grants", "finance.localRevenueGrants", "SEK per resident");
    }

    private void BindClinicalFollowUp()
    {
        Map("HealthHeartAttackRatesFacts.workingAges", "health.heartAttackRatesWorkingAges", "per 100,000 residents");
        Map("HealthHeartAttackRatesFacts.adults", "health.heartAttackRatesAdults", "per 100,000 residents");

        Map("HealthDiabetesChecksFacts.foot", "health.diabetesChecksFoot", "%");
        Map("HealthDiabetesChecksFacts.retina", "health.diabetesChecksRetina", "%");

        Map("HealthFinalWeekFacts.pain", "health.finalWeekPain", "%");
        Map("HealthFinalWeekFacts.oral", "health.finalWeekOral", "%");
    }

    private void BindHospitalOutcomes()
    {
        Map("HospitalCareAccessSurveyFacts.hospital", "hospitalCare.careAccessSurveyHospital", "%");
        Map("HospitalCareAccessSurveyFacts.primary", "hospitalCare.careAccessSurveyPrimary", "%");

        Map("HospitalCareColonSurgeryFacts.planned", "hospitalCare.colonSurgeryPlanned", "%");
        Map("HospitalCareColonSurgeryFacts.emergency", "hospitalCare.colonSurgeryEmergency", "%");

        Map("HospitalCareStrokeFollowUpFacts.rehabilitation", "hospitalCare.strokeFollowUpRehabilitation", "%");
        Map("HospitalCareStrokeFollowUpFacts.support", "hospitalCare.strokeFollowUpSupport", "%");
    }

    private void BindRiverFlows()
    {
        Map("WaterMorrumFlowFacts.mean", "water.morrumFlowMean", "m³/s");
        Map("WaterMorrumFlowFacts.low", "water.morrumFlowLow", "m³/s");
        Map("WaterMorrumFlowFacts.high", "water.morrumFlowHigh", "m³/s");

        Map("WaterNiemiselFlowFacts.mean", "water.niemiselFlowMean", "m³/s");
        Map("WaterNiemiselFlowFacts.low", "water.niemiselFlowLow", "m³/s");
        Map("WaterNiemiselFlowFacts.high", "water.niemiselFlowHigh", "m³/s");
    }

    private void BindFarmAccounts()
    {
        Map("AgricultureFarmHoldingsFacts.companies", "agriculture.farmHoldingsCompanies", "farms");
        Map("AgricultureFarmHoldingsFacts.estates", "agriculture.farmHoldingsEstates", "farms");

        Map("AgricultureDairyHerdFacts.cows", "agriculture.dairyHerdCows", "animals per farm");
        Map("AgricultureDairyHerdFacts.margin", "agriculture.dairyHerdMargin", "animals per farm");

        Map("AgricultureDairyOperationsFacts.hours", "agriculture.dairyOperationsHours", "hours per farm");
        Map("AgricultureDairyOperationsFacts.investment", "agriculture.dairyOperationsInvestment", "SEK per farm");

        Map("AgricultureDairyFinancesFacts.revenue", "agriculture.dairyFinancesRevenue", "SEK per farm");
        Map("AgricultureDairyFinancesFacts.costs", "agriculture.dairyFinancesCosts", "SEK per farm");
        Map("AgricultureDairyFinancesFacts.debt", "agriculture.dairyFinancesDebt", "SEK per farm");
    }

    private void BindCommodityTrade()
    {
        Map("EconomyGrainTradeFacts.imports", "economy.grainTradeImports", "tonnes");
        Map("EconomyGrainTradeFacts.exports", "economy.grainTradeExports", "tonnes");

        Map("EconomyCoffeeImportsFacts.earlier", "economy.coffeeImportsEarlier", "tonnes");
        Map("EconomyCoffeeImportsFacts.later", "economy.coffeeImportsLater", "tonnes");
    }

    private void BindManagementRoles()
    {
        Map("LeadershipPrivateManagementFacts.women", "leadership.privateManagementWomen", "persons");
        Map("LeadershipPrivateManagementFacts.men", "leadership.privateManagementMen", "persons");
        Map("LeadershipPrivateManagementFacts.womenShare", "leadership.privateManagementWomenShare", "%");

        Map("LeadershipPublicManagementFacts.women", "leadership.publicManagementWomen", "persons");
        Map("LeadershipPublicManagementFacts.men", "leadership.publicManagementMen", "persons");
        Map("LeadershipPublicManagementFacts.womenShare", "leadership.publicManagementWomenShare", "%");

        Map("LeadershipBoardMembershipFacts.women", "leadership.boardMembershipWomen", "persons");
        Map("LeadershipBoardMembershipFacts.men", "leadership.boardMembershipMen", "persons");
    }

    private void BindQualificationsAndFaculty()
    {
        Map("EducationProfessorshipsFacts.women", "education.professorshipsWomen", "persons");
        Map("EducationProfessorshipsFacts.men", "education.professorshipsMen", "persons");
        Map("EducationProfessorshipsFacts.womenShare", "education.professorshipsWomenShare", "%");

        Map("EducationAdultEducationLevelsFacts.higher", "education.adultEducationLevelsHigher", "%");
        Map("EducationAdultEducationLevelsFacts.research", "education.adultEducationLevelsResearch", "%");
    }

    private void BindJobseekersAndUnions()
    {
        Map("WorkUnionActivityFacts.women", "work.unionActivityWomen", "%");
        Map("WorkUnionActivityFacts.men", "work.unionActivityMen", "%");

        Map("WorkRegisteredJobseekersFacts.open", "work.registeredJobseekersOpen", "%");
        Map("WorkRegisteredJobseekersFacts.programme", "work.registeredJobseekersProgramme", "%");
        Map("WorkRegisteredJobseekersFacts.longTerm", "work.registeredJobseekersLongTerm", "%");
    }

    private void BindParticipationAndOffice()
    {
        Map("ElectionsFirstElectionFacts.women", "elections.firstElectionWomen", "%");
        Map("ElectionsFirstElectionFacts.men", "elections.firstElectionMen", "%");

        Map("ElectionsNomineeOriginsFacts.women", "elections.nomineeOriginsWomen", "persons");
        Map("ElectionsNomineeOriginsFacts.men", "elections.nomineeOriginsMen", "persons");

        Map("ElectionsCouncilChairsFacts.women", "elections.councilChairsWomen", "persons");
        Map("ElectionsCouncilChairsFacts.men", "elections.councilChairsMen", "persons");

        Map("ElectionsPartyActivityFacts.women", "elections.partyActivityWomen", "%");
        Map("ElectionsPartyActivityFacts.men", "elections.partyActivityMen", "%");
    }

    private void BindDomesticAndOverseasAid()
    {
        Map("StudentFinanceOverseasStudyFacts.recipients", "studentFinance.overseasStudyRecipients", "persons");
        Map("StudentFinanceOverseasStudyFacts.payments", "studentFinance.overseasStudyPayments", "SEK million");

        Map("StudentFinanceDomesticAidFacts.recipients", "studentFinance.domesticAidRecipients", "persons");
        Map("StudentFinanceDomesticAidFacts.payments", "studentFinance.domesticAidPayments", "SEK million");
    }

    private void BindNotificationsAndMonitoring()
    {
        Map("HealthTbeByOriginFacts.cases", "health.tbeByOriginCases", "cases");
        Map("HealthTbeByOriginFacts.domestic", "health.tbeByOriginDomestic", "cases");
        Map("HealthTbeByOriginFacts.rate", "health.tbeByOriginRate", "cases per 100,000 residents");

        Map("HealthHepatitisReportsFacts.hepatitisA", "health.hepatitisReportsHepatitisA", "cases");
        Map("HealthHepatitisReportsFacts.hepatitisE", "health.hepatitisReportsHepatitisE", "cases");

        Map("HealthMsMonitoringFacts.imaging", "health.msMonitoringImaging", "%");
        Map("HealthMsMonitoringFacts.therapy", "health.msMonitoringTherapy", "%");
    }

    private void BindStaffingLevels()
    {
        Map("PublicAdministrationRegionalAgeFacts.younger", "publicAdministration.regionalAgeYounger", "persons");
        Map("PublicAdministrationRegionalAgeFacts.older", "publicAdministration.regionalAgeOlder", "persons");

        Map("PublicAdministrationTechnicalWorkforceFacts.people", "publicAdministration.technicalWorkforcePeople", "persons");
        Map("PublicAdministrationTechnicalWorkforceFacts.volume", "publicAdministration.technicalWorkforceVolume", "full-time equivalents");
    }

    private void BindLivingArrangements()
    {
        Map("DemographySingleLivingFacts.population", "demography.singleLivingPopulation", "%");
        Map("DemographySingleLivingFacts.peers", "demography.singleLivingPeers", "%");
    }

    private void BindAssetGains()
    {
        Map("HouseholdEconomyCapitalGainsFacts.financial", "householdEconomy.capitalGainsFinancial", "SEK");
        Map("HouseholdEconomyCapitalGainsFacts.property", "householdEconomy.capitalGainsProperty", "SEK");
    }

    private void BindExperienceOfHarm()
    {
        Map("PublicSafetyReportedHarmFacts.offensive", "publicSafety.reportedHarmOffensive", "%");
        Map("PublicSafetyReportedHarmFacts.violence", "publicSafety.reportedHarmViolence", "%");
    }

    private void BindForegoneCare()
    {
        Map("HealthEquityForegoneCareFacts.medical", "healthEquity.foregoneCareMedical", "%");
        Map("HealthEquityForegoneCareFacts.dental", "healthEquity.foregoneCareDental", "%");
    }

    private void BindCareEmployment()
    {
        Map("ElderCareEmploymentFacts.permanent", "elderCare.careEmploymentPermanent", "persons");
        Map("ElderCareEmploymentFacts.temporary", "elderCare.careEmploymentTemporary", "persons");

        Map("ElderCareHomeHelpStaffingFacts.weekdays", "elderCare.homeHelpStaffingWeekdays", "recipients per staff member");
        Map("ElderCareHomeHelpStaffingFacts.weekends", "elderCare.homeHelpStaffingWeekends", "recipients per staff member");
    }

    private void BindAssistanceFlows()
    {
        Map("DisabilitySupportAssistanceFlowsFacts.received", "disabilitySupport.assistanceFlowsReceived", "SEK per resident");
        Map("DisabilitySupportAssistanceFlowsFacts.paid", "disabilitySupport.assistanceFlowsPaid", "SEK per resident");
    }

    private void BindRegionalCostsAndTaxes()
    {
        Map("RegionalFinanceRegionalCostsFacts.total", "regionalFinance.regionalCostsTotal", "SEK per resident");
        Map("RegionalFinanceRegionalCostsFacts.net", "regionalFinance.regionalCostsNet", "SEK per resident");

        Map("RegionalFinanceRegionTaxFacts.reported", "regionalFinance.regionTaxReported", "%");
        Map("RegionalFinanceRegionTaxFacts.adjusted", "regionalFinance.regionTaxAdjusted", "%");
    }

    private void BindLiquidityAndEquity()
    {
        Map("FinanceLocalResilienceFacts.liquidity", "finance.localResilienceLiquidity", "%");
        Map("FinanceLocalResilienceFacts.equity", "finance.localResilienceEquity", "%");
    }

    private void BindHistoricalCarTravel()
    {
        Map("TransportEarlierCarTravelFacts.perVehicle", "transport.earlierCarTravelPerVehicle", "Swedish miles per car");
        Map("TransportEarlierCarTravelFacts.perResident", "transport.earlierCarTravelPerResident", "Swedish miles per resident");
    }

    private void BindClinicalInterventions()
    {
        Map("HospitalCareStrokeInterventionsFacts.unit", "hospitalCare.strokeInterventionsUnit", "%");
        Map("HospitalCareStrokeInterventionsFacts.swallowing", "hospitalCare.strokeInterventionsSwallowing", "%");

        Map("HospitalCareCoronaryCareFacts.treated", "hospitalCare.coronaryCareTreated", "%");
        Map("HospitalCareCoronaryCareFacts.timely", "hospitalCare.coronaryCareTimely", "%");

        Map("HospitalCareCancerInterventionsFacts.breast", "hospitalCare.cancerInterventionsBreast", "%");
        Map("HospitalCareCancerInterventionsFacts.rectal", "hospitalCare.cancerInterventionsRectal", "%");
    }

    private void BindSeaConditions()
    {
        Map("WaterFinngrundetWavesFacts.mean", "water.finngrundetWavesMean", "m");
        Map("WaterFinngrundetWavesFacts.highest", "water.finngrundetWavesHighest", "m");
        Map("WaterFinngrundetWavesFacts.days", "water.finngrundetWavesDays", "days");

        Map("WaterNorrbynWaterFacts.salinity", "water.norrbynWaterSalinity", "PSU");
        Map("WaterNorrbynWaterFacts.salinityDays", "water.norrbynWaterSalinityDays", "days");
        Map("WaterNorrbynWaterFacts.temperature", "water.norrbynWaterTemperature", "°C");
        Map("WaterNorrbynWaterFacts.temperatureDays", "water.norrbynWaterTemperatureDays", "days");
    }

    private void BindMonthlyInfections()
    {
        Map("HealthSummerInfectionsFacts.cases", "health.summerInfectionsCases", "cases");
        Map("HealthSummerInfectionsFacts.rate", "health.summerInfectionsRate", "cases per 100,000 residents");
        Map("HealthSummerInfectionsFacts.baseline", "health.summerInfectionsBaseline", "cases");

        Map("HealthSalmonellaOriginsFacts.domestic", "health.salmonellaOriginsDomestic", "cases");
        Map("HealthSalmonellaOriginsFacts.abroad", "health.salmonellaOriginsAbroad", "cases");
        Map("HealthSalmonellaOriginsFacts.unknown", "health.salmonellaOriginsUnknown", "cases");
    }

    private void BindParticipationAndHours()
    {
        Map("WorkLabourForceProfileFacts.women", "work.labourForceProfileWomen", "thousand persons");
        Map("WorkLabourForceProfileFacts.men", "work.labourForceProfileMen", "thousand persons");
        Map("WorkLabourForceProfileFacts.womenEmployed", "work.labourForceProfileWomenEmployed", "thousand persons");
        Map("WorkLabourForceProfileFacts.menEmployed", "work.labourForceProfileMenEmployed", "thousand persons");

        Map("WorkPartTimeWorkFacts.women", "work.partTimeWorkWomen", "%");
        Map("WorkPartTimeWorkFacts.womenMargin", "work.partTimeWorkWomenMargin", "percentage points");
        Map("WorkPartTimeWorkFacts.men", "work.partTimeWorkMen", "%");
        Map("WorkPartTimeWorkFacts.menMargin", "work.partTimeWorkMenMargin", "percentage points");

        Map("WorkWageGeographyFacts.women", "work.wageGeographyWomen", "million SEK");
        Map("WorkWageGeographyFacts.men", "work.wageGeographyMen", "million SEK");
    }

    private void BindParentBenefitDays()
    {
        Map("FamilySupportPaidLeaveFacts.women", "familySupport.paidLeaveWomen", "thousand days");
        Map("FamilySupportPaidLeaveFacts.men", "familySupport.paidLeaveMen", "thousand days");
        Map("FamilySupportPaidLeaveFacts.womenTemporary", "familySupport.paidLeaveWomenTemporary", "thousand days");
        Map("FamilySupportPaidLeaveFacts.menTemporary", "familySupport.paidLeaveMenTemporary", "thousand days");
    }

    private void BindEnterpriseOwners()
    {
        Map("BusinessOwnersByIndustryFacts.women", "business.ownersByIndustryWomen", "persons");
        Map("BusinessOwnersByIndustryFacts.men", "business.ownersByIndustryMen", "persons");
    }

    private void BindUniversityStudy()
    {
        Map("HigherEducationUniversityTotalsFacts.women", "higherEducation.universityTotalsWomen", "persons");
        Map("HigherEducationUniversityTotalsFacts.men", "higherEducation.universityTotalsMen", "persons");
        Map("HigherEducationUniversityTotalsFacts.womenDegrees", "higherEducation.universityTotalsWomenDegrees", "degrees");
        Map("HigherEducationUniversityTotalsFacts.menDegrees", "higherEducation.universityTotalsMenDegrees", "degrees");
    }

    private void BindYouthVisits()
    {
        Map("CultureYouthCultureFacts.girls", "culture.youthCultureGirls", "%");
        Map("CultureYouthCultureFacts.boys", "culture.youthCultureBoys", "%");
        Map("CultureYouthCultureFacts.girlsMargin", "culture.youthCultureGirlsMargin", "percentage points");
        Map("CultureYouthCultureFacts.boysMargin", "culture.youthCultureBoysMargin", "percentage points");
    }

    private void BindRemainingLife()
    {
        Map("LifeExpectancyLifeAfterRetirementFacts.women", "lifeExpectancy.lifeAfterRetirementWomen", "years");
        Map("LifeExpectancyLifeAfterRetirementFacts.men", "lifeExpectancy.lifeAfterRetirementMen", "years");
    }

    private void BindAdultNetIncome()
    {
        Map("HouseholdEconomyAdultIncomeFacts.women", "householdEconomy.adultIncomeWomen", "SEK");
        Map("HouseholdEconomyAdultIncomeFacts.men", "householdEconomy.adultIncomeMen", "SEK");
        Map("HouseholdEconomyAdultIncomeFacts.ratio", "householdEconomy.adultIncomeRatio", "%");
    }

    private void BindLicensingAndCosts()
    {
        Map("ChildcareTeacherLicensingFacts.municipal", "childcare.teacherLicensingMunicipal", "%");
        Map("ChildcareTeacherLicensingFacts.independent", "childcare.teacherLicensingIndependent", "%");

        Map("ChildcareCareCostsPerChildFacts.preschool", "childcare.careCostsPerChildPreschool", "SEK per enrolled child");
        Map("ChildcareCareCostsPerChildFacts.afterSchool", "childcare.careCostsPerChildAfterSchool", "SEK per enrolled child");
    }

    private void BindCareSettings()
    {
        Map("ElderCareResidentialCoverageFacts.younger", "elderCare.residentialCoverageYounger", "%");
        Map("ElderCareResidentialCoverageFacts.older", "elderCare.residentialCoverageOlder", "%");

        Map("ElderCareNursingAtHomeFacts.younger", "elderCare.nursingAtHomeYounger", "persons per 1,000 residents");
        Map("ElderCareNursingAtHomeFacts.older", "elderCare.nursingAtHomeOlder", "persons per 1,000 residents");

        Map("ElderCareCareFeedbackFacts.home", "elderCare.careFeedbackHome", "%");
        Map("ElderCareCareFeedbackFacts.residential", "elderCare.careFeedbackResidential", "%");
    }

    private void BindPathwaysAndAdmissions()
    {
        Map("HospitalCareCancerPathwaysFacts.coverage", "hospitalCare.cancerPathwaysCoverage", "%");
        Map("HospitalCareCancerPathwaysFacts.timeliness", "hospitalCare.cancerPathwaysTimeliness", "%");

        Map("HospitalCareYouthAdmissionsFacts.assault", "hospitalCare.youthAdmissionsAssault", "persons per 100,000 residents");
        Map("HospitalCareYouthAdmissionsFacts.selfHarm", "hospitalCare.youthAdmissionsSelfHarm", "persons per 100,000 residents");
        Map("HospitalCareYouthAdmissionsFacts.psychiatric", "hospitalCare.youthAdmissionsPsychiatric", "persons per 100,000 residents");
    }

    private void BindDentalServiceCosts()
    {
        Map("DentalCareDentalCostsFacts.adult", "dentalCare.dentalCostsAdult", "SEK per adult");
        Map("DentalCareDentalCostsFacts.youth", "dentalCare.dentalCostsYouth", "SEK per young resident");
    }

    private void BindVehicleCompatibility()
    {
        Map("TransportCarFuelOptionsFacts.alternatives", "transport.carFuelOptionsAlternatives", "%");
        Map("TransportCarFuelOptionsFacts.renewableDiesel", "transport.carFuelOptionsRenewableDiesel", "%");
    }

    private void BindEvictionRates()
    {
        Map("HousingEvictionImpactFacts.evictions", "housing.evictionImpactEvictions", "evictions per 100,000 residents");
        Map("HousingEvictionImpactFacts.children", "housing.evictionImpactChildren", "children per 100,000 residents");
    }

    private void BindIndividualPlans()
    {
        Map("DisabilitySupportIndividualSupportFacts.housing", "disabilitySupport.individualSupportHousing", "%");
        Map("DisabilitySupportIndividualSupportFacts.dayServices", "disabilitySupport.individualSupportDayServices", "%");
    }

    private void BindSnowAndRain()
    {
        Map("WeatherSnowObservationsFacts.maximum", "weather.snowObservationsMaximum", "m");
        Map("WeatherSnowObservationsFacts.deepDays", "weather.snowObservationsDeepDays", "days");
        Map("WeatherSnowObservationsFacts.days", "weather.snowObservationsDays", "days");

        Map("WeatherHeavyRainFacts.maximum", "weather.heavyRainMaximum", "mm");
        Map("WeatherHeavyRainFacts.wetDays", "weather.heavyRainWetDays", "days");
        Map("WeatherHeavyRainFacts.days", "weather.heavyRainDays", "days");
    }

    private void BindPowerAndHeat()
    {
        Map("EnergyJanuaryPowerFacts.generation", "energy.januaryPowerGeneration", "GWh");
        Map("EnergyJanuaryPowerFacts.wind", "energy.januaryPowerWind", "GWh");
        Map("EnergyJanuaryPowerFacts.domestic", "energy.januaryPowerDomestic", "GWh");

        Map("EnergyJanuaryContractsFacts.variable", "energy.januaryContractsVariable", "%");
        Map("EnergyJanuaryContractsFacts.fixed", "energy.januaryContractsFixed", "%");

        Map("EnergyBuildingConsumptionFacts.total", "energy.buildingConsumptionTotal", "kWh/m²");
        Map("EnergyBuildingConsumptionFacts.heat", "energy.buildingConsumptionHeat", "kWh/m²");
    }

    private void BindJanuaryRegistrations()
    {
        Map("TransportJanuaryVehiclesFacts.electric", "transport.januaryVehiclesElectric", "cars");
        Map("TransportJanuaryVehiclesFacts.hybrid", "transport.januaryVehiclesHybrid", "cars");
        Map("TransportJanuaryVehiclesFacts.total", "transport.januaryVehiclesTotal", "vehicles");
    }

    private void BindJanuaryPrices()
    {
        Map("EconomyJanuaryPricesFacts.index", "economy.januaryPricesIndex", "index (2020=100)");
        Map("EconomyJanuaryPricesFacts.annualChange", "economy.januaryPricesAnnualChange", "%");
    }

    private void BindJanuaryTrade()
    {
        Map("CommerceJanuaryTradeFacts.imports", "commerce.januaryTradeImports", "million SEK");
        Map("CommerceJanuaryTradeFacts.exports", "commerce.januaryTradeExports", "million SEK");
        Map("CommerceJanuaryTradeFacts.balance", "commerce.januaryTradeBalance", "million SEK");
    }

    private void BindJanuaryLending()
    {
        Map("FinanceJanuaryBorrowingFacts.newLoans", "finance.januaryBorrowingNewLoans", "%");
        Map("FinanceJanuaryBorrowingFacts.outstanding", "finance.januaryBorrowingOutstanding", "%");
    }

    private void BindJanuaryEarnings()
    {
        Map("WorkJanuaryPayFacts.salary", "work.januaryPaySalary", "SEK/month");
        Map("WorkJanuaryPayFacts.hourly", "work.januaryPayHourly", "SEK/hour");
    }

    private void BindCompensatedSickness()
    {
        Map("IncomeSupportLabourForceAbsenceFacts.women", "incomeSupport.labourForceAbsenceWomen", "days");
        Map("IncomeSupportLabourForceAbsenceFacts.men", "incomeSupport.labourForceAbsenceMen", "days");
    }

    private void BindActiveYears()
    {
        Map("LifeExpectancyActiveYearsFacts.women", "lifeExpectancy.activeYearsWomen", "years");
        Map("LifeExpectancyActiveYearsFacts.men", "lifeExpectancy.activeYearsMen", "years");
    }

    private void BindAlcoholAffordability()
    {
        Map("ConsumerProductsAlcoholPurchasingFacts.litres", "consumerProducts.alcoholPurchasingLitres", "litres of pure alcohol");
        Map("ConsumerProductsAlcoholPurchasingFacts.checks", "consumerProducts.alcoholPurchasingChecks", "%");
    }

    private void BindRegisterCoverage()
    {
        Map("ImmunisationRegisterCoverageFacts.hpv", "immunisation.registerCoverageHpv", "%");
        Map("ImmunisationRegisterCoverageFacts.mmr", "immunisation.registerCoverageMmr", "%");
    }

    private void BindPupilHealth()
    {
        Map("SchoolLifeSchoolHealthFacts.stress", "schoolLife.schoolHealthStress", "%");
        Map("SchoolLifeSchoolHealthFacts.satisfaction", "schoolLife.schoolHealthSatisfaction", "%");
    }

    private void BindGradeNineOutcomes()
    {
        Map("EducationGradeNineEligibilityFacts.passed", "education.gradeNineEligibilityPassed", "%");
        Map("EducationGradeNineEligibilityFacts.vocational", "education.gradeNineEligibilityVocational", "%");

        Map("EducationTestComparisonsFacts.above", "education.testComparisonsAbove", "%");
        Map("EducationTestComparisonsFacts.below", "education.testComparisonsBelow", "%");
    }

    private void BindLanguageExits()
    {
        Map("AdultEducationLanguageCourseExitsFacts.working", "adultEducation.languageCourseExitsWorking", "%");
        Map("AdultEducationLanguageCourseExitsFacts.studying", "adultEducation.languageCourseExitsStudying", "%");
        Map("AdultEducationLanguageCourseExitsFacts.either", "adultEducation.languageCourseExitsEither", "%");
    }

    private void BindFirstTimeVoters()
    {
        Map("ElectionsFirstTimeVotersFacts.parliament", "elections.firstTimeVotersParliament", "%");
        Map("ElectionsFirstTimeVotersFacts.local", "elections.firstTimeVotersLocal", "%");
    }

    private void BindCountyFrame()
    {
        Map("LandUseCountyFrameFacts.west", "landUse.countyFrameWest", "degrees");
        Map("LandUseCountyFrameFacts.east", "landUse.countyFrameEast", "degrees");
        Map("LandUseCountyFrameFacts.south", "landUse.countyFrameSouth", "degrees");
        Map("LandUseCountyFrameFacts.north", "landUse.countyFrameNorth", "degrees");
    }

    private void BindPopulationOutlook()
    {
        Map("DemographySkaneOutlookFacts.womenBase", "demography.skaneOutlookWomenBase", "persons");
        Map("DemographySkaneOutlookFacts.womenProjected", "demography.skaneOutlookWomenProjected", "persons");
        Map("DemographySkaneOutlookFacts.menBase", "demography.skaneOutlookMenBase", "persons");
        Map("DemographySkaneOutlookFacts.menProjected", "demography.skaneOutlookMenProjected", "persons");

        Map("DemographyJanuaryPopulationFacts.births", "demography.januaryPopulationBirths", "persons");
        Map("DemographyJanuaryPopulationFacts.deaths", "demography.januaryPopulationDeaths", "persons");
    }

    private void BindFuelSupply()
    {
        Map("EnergySupplierChangesFacts.households", "energy.supplierChangesHouseholds", "switches");
        Map("EnergySupplierChangesFacts.other", "energy.supplierChangesOther", "switches");

        Map("EnergyJanuaryTransfersFacts.imports", "energy.januaryTransfersImports", "GWh");
        Map("EnergyJanuaryTransfersFacts.exports", "energy.januaryTransfersExports", "GWh");

        Map("EnergyDieselSupplyFacts.domestic", "energy.dieselSupplyDomestic", "m³");
        Map("EnergyDieselSupplyFacts.stockChange", "energy.dieselSupplyStockChange", "tonnes");
    }

    private void BindCreditTerms()
    {
        Map("FinanceMonetaryGrowthFacts.narrow", "finance.monetaryGrowthNarrow", "%");
        Map("FinanceMonetaryGrowthFacts.broad", "finance.monetaryGrowthBroad", "%");

        Map("FinanceMortgageTermsFacts.variable", "finance.mortgageTermsVariable", "%");
        Map("FinanceMortgageTermsFacts.longTerm", "finance.mortgageTermsLongTerm", "%");

        Map("FinanceGreenDebtFacts.green", "finance.greenDebtGreen", "million SEK");
        Map("FinanceGreenDebtFacts.all", "finance.greenDebtAll", "million SEK");
    }

    private void BindTreasury()
    {
        Map("GovernmentAccountsDecemberDebtFacts.total", "governmentAccounts.decemberDebtTotal", "million SEK");
        Map("GovernmentAccountsDecemberDebtFacts.bills", "governmentAccounts.decemberDebtBills", "million SEK");
    }

    private void BindInternationalOpinions()
    {
        Map("PublicOpinionMayOpinionsFacts.union", "publicOpinion.mayOpinionsUnion", "%");
        Map("PublicOpinionMayOpinionsFacts.euro", "publicOpinion.mayOpinionsEuro", "%");
        Map("PublicOpinionMayOpinionsFacts.nato", "publicOpinion.mayOpinionsNato", "%");
    }

    private void BindPriceMeasures()
    {
        Map("EconomyJanuaryInflationFacts.actual", "economy.januaryInflationActual", "%");
        Map("EconomyJanuaryInflationFacts.constant", "economy.januaryInflationConstant", "%");
    }

    private void BindHousePurchase()
    {
        Map("PropertyMarketJanuaryHouseSalesFacts.purchases", "propertyMarket.januaryHouseSalesPurchases", "houses");
        Map("PropertyMarketJanuaryHouseSalesFacts.price", "propertyMarket.januaryHouseSalesPrice", "thousand SEK");
    }

    private void BindTradePeriods()
    {
        Map("CommerceTradeWindowsFacts.month", "commerce.tradeWindowsMonth", "billion SEK");
        Map("CommerceTradeWindowsFacts.yearToDate", "commerce.tradeWindowsYearToDate", "billion SEK");
    }

    private void BindHouseholdSpending()
    {
        Map("HouseholdEconomyJanuaryConsumptionFacts.current", "householdEconomy.januaryConsumptionCurrent", "index (2021=100)");
        Map("HouseholdEconomyJanuaryConsumptionFacts.constant", "householdEconomy.januaryConsumptionConstant", "index (2021=100)");
    }

    private void BindPublicPay()
    {
        Map("WorkJanuaryPublicPayFacts.municipalities", "work.januaryPublicPayMunicipalities", "SEK/month");
        Map("WorkJanuaryPublicPayFacts.regions", "work.januaryPublicPayRegions", "SEK/month");
    }

    private void BindCareHours()
    {
        Map("ElderCareHomeCareIntensityFacts.hours", "elderCare.homeCareIntensityHours", "hours per recipient per month");
        Map("ElderCareHomeCareIntensityFacts.intensive", "elderCare.homeCareIntensityIntensive", "%");
    }

    private void BindFamilyCounselling()
    {
        Map("SocialWorkCustodySupportFacts.talks", "socialWork.custodySupportTalks", "children per 10000 residents aged 0–17");
        Map("SocialWorkCustodySupportFacts.investigations", "socialWork.custodySupportInvestigations", "children per 10000 residents aged 0–17");
    }

    private void BindClinicExperience()
    {
        Map("PrimaryCareClinicRatingsFacts.overall", "primaryCare.clinicRatingsOverall", "index");
        Map("PrimaryCareClinicRatingsFacts.continuity", "primaryCare.clinicRatingsContinuity", "index");
    }

    private void BindHospitalAccess()
    {
        Map("HospitalCarePsychiatryWaitingTimesFacts.children", "hospitalCare.psychiatryWaitingTimesChildren", "%");
        Map("HospitalCarePsychiatryWaitingTimesFacts.general", "hospitalCare.psychiatryWaitingTimesGeneral", "%");

        Map("HospitalCareCancerNursingFacts.prostate", "hospitalCare.cancerNursingProstate", "%");
        Map("HospitalCareCancerNursingFacts.breast", "hospitalCare.cancerNursingBreast", "%");
    }

    private void BindPassengerExperience()
    {
        Map("TransportTransportOpinionsFacts.public", "transport.transportOpinionsPublic", "%");
        Map("TransportTransportOpinionsFacts.passengers", "transport.transportOpinionsPassengers", "%");
    }

    private void BindRegionalWaste()
    {
        Map("EnvironmentUmeaCollectionFacts.bulky", "environment.umeaCollectionBulky", "kg per person");
        Map("EnvironmentUmeaCollectionFacts.hazardous", "environment.umeaCollectionHazardous", "kg per person");
        Map("EnvironmentUmeaCollectionFacts.foodAndResidual", "environment.umeaCollectionFoodAndResidual", "kg per person");
    }

    private void BindTransitNetwork()
    {
        Map("TransportMalmoNetworkFacts.city", "transport.malmoNetworkCity", "directional services");
        Map("TransportMalmoNetworkFacts.regional", "transport.malmoNetworkRegional", "directional services");
    }

    private void BindQuarterlyGrowth()
    {
        Map("EconomyFourthQuarterGrowthFacts.annual", "economy.fourthQuarterGrowthAnnual", "%");
        Map("EconomyFourthQuarterGrowthFacts.quarterly", "economy.fourthQuarterGrowthQuarterly", "%");
        Map("EconomyFourthQuarterGrowthFacts.firstEstimate", "economy.fourthQuarterGrowthFirstEstimate", "%");
    }

    private void BindQuarterlySaving()
    {
        Map("HouseholdEconomyFourthQuarterSavingFacts.saving", "householdEconomy.fourthQuarterSavingSaving", "%");
        Map("HouseholdEconomyFourthQuarterSavingFacts.debt", "householdEconomy.fourthQuarterSavingDebt", "%");
    }

    private void BindIndustryCapacity()
    {
        Map("BusinessFourthQuarterCapacityFacts.actual", "business.fourthQuarterCapacityActual", "%");
        Map("BusinessFourthQuarterCapacityFacts.adjusted", "business.fourthQuarterCapacityAdjusted", "%");
    }

    private void BindQuarterlyPermits()
    {
        Map("HousingFourthQuarterPermitsFacts.houses", "housing.fourthQuarterPermitsHouses", "m²");
        Map("HousingFourthQuarterPermitsFacts.apartments", "housing.fourthQuarterPermitsApartments", "m²");
    }

    private void BindQuarterlyPurchases()
    {
        Map("PropertyMarketFourthQuarterPurchasesFacts.rental", "propertyMarket.fourthQuarterPurchasesRental", "purchases");
        Map("PropertyMarketFourthQuarterPurchasesFacts.industrial", "propertyMarket.fourthQuarterPurchasesIndustrial", "purchases");
    }

    private void BindQuarterlyVacancies()
    {
        Map("WorkSecondQuarterVacanciesFacts.total", "work.secondQuarterVacanciesTotal", "jobs");
        Map("WorkSecondQuarterVacanciesFacts.advertised", "work.secondQuarterVacanciesAdvertised", "jobs");
        Map("WorkSecondQuarterVacanciesFacts.unadvertised", "work.secondQuarterVacanciesUnadvertised", "jobs");
        Map("WorkSecondQuarterVacanciesFacts.margin", "work.secondQuarterVacanciesMargin", "jobs");
    }

    private void BindQuarterlyGas()
    {
        Map("EnergyFourthQuarterGasFacts.imports", "energy.fourthQuarterGasImports", "million m³");
        Map("EnergyFourthQuarterGasFacts.deliveries", "energy.fourthQuarterGasDeliveries", "million m³");
    }

    private void BindQuarterlyMarkets()
    {
        Map("FinanceFourthQuarterFundsFacts.total", "finance.fourthQuarterFundsTotal", "funds");
        Map("FinanceFourthQuarterFundsFacts.equity", "finance.fourthQuarterFundsEquity", "funds");
        Map("FinanceFourthQuarterFundsFacts.fixedIncome", "finance.fourthQuarterFundsFixedIncome", "funds");

        Map("FinanceFourthQuarterExternalBalanceFacts.current", "finance.fourthQuarterExternalBalanceCurrent", "billion SEK");
        Map("FinanceFourthQuarterExternalBalanceFacts.goods", "finance.fourthQuarterExternalBalanceGoods", "billion SEK");
        Map("FinanceFourthQuarterExternalBalanceFacts.services", "finance.fourthQuarterExternalBalanceServices", "billion SEK");

        Map("FinanceFourthQuarterLoanQualityFacts.households", "finance.fourthQuarterLoanQualityHouseholds", "%");
        Map("FinanceFourthQuarterLoanQualityFacts.companies", "finance.fourthQuarterLoanQualityCompanies", "%");
    }

    private void BindQuarterlyAccounts()
    {
        Map("GovernmentAccountsFourthQuarterDebtFacts.total", "governmentAccounts.fourthQuarterDebtTotal", "million SEK");
        Map("GovernmentAccountsFourthQuarterDebtFacts.loans", "governmentAccounts.fourthQuarterDebtLoans", "million SEK");

        Map("GovernmentAccountsFourthQuarterBudgetFacts.revenue", "governmentAccounts.fourthQuarterBudgetRevenue", "million SEK");
        Map("GovernmentAccountsFourthQuarterBudgetFacts.spending", "governmentAccounts.fourthQuarterBudgetSpending", "million SEK");
        Map("GovernmentAccountsFourthQuarterBudgetFacts.balance", "governmentAccounts.fourthQuarterBudgetBalance", "million SEK");
    }

    private void BindStudentPayments()
    {
        Map("StudentFinanceBoardingByHalfFacts.firstHalf", "studentFinance.boardingByHalfFirstHalf", "SEK million");
        Map("StudentFinanceBoardingByHalfFacts.secondHalf", "studentFinance.boardingByHalfSecondHalf", "SEK million");

        Map("StudentFinanceRetrainingByHalfFacts.firstHalf", "studentFinance.retrainingByHalfFirstHalf", "SEK million");
        Map("StudentFinanceRetrainingByHalfFacts.secondHalf", "studentFinance.retrainingByHalfSecondHalf", "SEK million");

        Map("StudentFinanceSchoolAidByHalfFacts.firstHalf", "studentFinance.schoolAidByHalfFirstHalf", "SEK million");
        Map("StudentFinanceSchoolAidByHalfFacts.secondHalf", "studentFinance.schoolAidByHalfSecondHalf", "SEK million");

        Map("StudentFinanceStudentPaymentsFacts.firstHalf", "studentFinance.studentPaymentsFirstHalf", "SEK million");
        Map("StudentFinanceStudentPaymentsFacts.secondHalf", "studentFinance.studentPaymentsSecondHalf", "SEK million");
        Map("StudentFinanceStudentPaymentsFacts.firstHalfRecipients", "studentFinance.studentPaymentsFirstHalfRecipients", "persons");
        Map("StudentFinanceStudentPaymentsFacts.secondHalfRecipients", "studentFinance.studentPaymentsSecondHalfRecipients", "persons");

        Map("StudentFinanceAutumnParticipationFacts.students", "studentFinance.autumnParticipationStudents", "persons");
        Map("StudentFinanceAutumnParticipationFacts.supportShare", "studentFinance.autumnParticipationSupportShare", "%");
    }

    private void BindHealthWindows()
    {
        Map("HealthTbeBySexFacts.total", "health.tbeBySexTotal", "cases");
        Map("HealthTbeBySexFacts.women", "health.tbeBySexWomen", "cases");
        Map("HealthTbeBySexFacts.men", "health.tbeBySexMen", "cases");

        Map("HealthInfantSurvivalFacts.firstWeek", "health.infantSurvivalFirstWeek", "deaths per 1,000 births");
        Map("HealthInfantSurvivalFacts.firstYear", "health.infantSurvivalFirstYear", "deaths per 1,000 births");

        Map("HealthDiabetesRegistrationFacts.incidence", "health.diabetesRegistrationIncidence", "cases per 100,000 residents");
        Map("HealthDiabetesRegistrationFacts.prevalence", "health.diabetesRegistrationPrevalence", "cases per 100,000 residents");

        Map("HealthMentalDistressFacts.share", "health.mentalDistressShare", "%");
        Map("HealthMentalDistressFacts.responses", "health.mentalDistressResponses", "responses");
    }

    private void BindWeeklyExercise()
    {
        Map("LivingHabitsWeeklyExerciseFacts.share", "livingHabits.weeklyExerciseShare", "%");
        Map("LivingHabitsWeeklyExerciseFacts.lower", "livingHabits.weeklyExerciseLower", "%");
        Map("LivingHabitsWeeklyExerciseFacts.upper", "livingHabits.weeklyExerciseUpper", "%");
    }

    private void BindEquityOwnership()
    {
        Map("FinanceDecemberOwnershipFacts.populationShare", "finance.decemberOwnershipPopulationShare", "%");
        Map("FinanceDecemberOwnershipFacts.marketValue", "finance.decemberOwnershipMarketValue", "million SEK");
        Map("FinanceDecemberOwnershipFacts.householdShare", "finance.decemberOwnershipHouseholdShare", "%");
    }

    private void BindEmployeeTraining()
    {
        Map("WorkAutumnTrainingFacts.participation", "work.autumnTrainingParticipation", "%");
        Map("WorkAutumnTrainingFacts.timeShare", "work.autumnTrainingTimeShare", "%");
    }

    private void BindOpenData()
    {
        Map("PublicAdministrationDataOpennessFacts.sweden", "publicAdministration.dataOpennessSweden", "points");
        Map("PublicAdministrationDataOpennessFacts.average", "publicAdministration.dataOpennessAverage", "points");
    }

    private void BindCommunityFacilities()
    {
        Map("CultureCentralLibraryFacts.loans", "culture.centralLibraryLoans", "loans");
        Map("CultureCentralLibraryFacts.visits", "culture.centralLibraryVisits", "visits");

        Map("CulturePlaygroundMapsFacts.skovde", "culture.playgroundMapsSkovde", "listings");
        Map("CulturePlaygroundMapsFacts.sodertalje", "culture.playgroundMapsSodertalje", "listings");
    }

    private void BindConstructionApprovals()
    {
        Map("HousingYearEndBuildingCostsFacts.apartments", "housing.yearEndBuildingCostsApartments", "index");
        Map("HousingYearEndBuildingCostsFacts.houses", "housing.yearEndBuildingCostsHouses", "index");

        Map("HousingFourthQuarterApprovalsFacts.residential", "housing.fourthQuarterApprovalsResidential", "permits");
        Map("HousingFourthQuarterApprovalsFacts.houses", "housing.fourthQuarterApprovalsHouses", "dwellings");
        Map("HousingFourthQuarterApprovalsFacts.apartments", "housing.fourthQuarterApprovalsApartments", "dwellings");
    }

    private void BindLabourMatching()
    {
        Map("WorkFourthQuarterYouthFacts.people", "work.fourthQuarterYouthPeople", "thousand persons");
        Map("WorkFourthQuarterYouthFacts.share", "work.fourthQuarterYouthShare", "%");

        Map("WorkQuarterlyMatchingFacts.unemployed", "work.quarterlyMatchingUnemployed", "persons");
        Map("WorkQuarterlyMatchingFacts.openings", "work.quarterlyMatchingOpenings", "jobs");
        Map("WorkQuarterlyMatchingFacts.immediate", "work.quarterlyMatchingImmediate", "jobs");

        Map("WorkSurveyWorkFacts.employed", "work.surveyWorkEmployed", "thousand persons");
        Map("WorkSurveyWorkFacts.unemployed", "work.surveyWorkUnemployed", "thousand persons");
    }

    private void BindTradeInServices()
    {
        Map("CommerceFourthQuarterServicesFacts.exports", "commerce.fourthQuarterServicesExports", "million SEK");
        Map("CommerceFourthQuarterServicesFacts.imports", "commerce.fourthQuarterServicesImports", "million SEK");
        Map("CommerceFourthQuarterServicesFacts.balance", "commerce.fourthQuarterServicesBalance", "million SEK");
    }

    private void BindTrafficInsurance()
    {
        Map("NonLifeInsuranceQuarterlyInsuranceFacts.premiums", "nonLifeInsurance.quarterlyInsurancePremiums", "million SEK");
        Map("NonLifeInsuranceQuarterlyInsuranceFacts.claims", "nonLifeInsurance.quarterlyInsuranceClaims", "million SEK");
    }

    private void BindCorporateAccounts()
    {
        Map("BusinessYearEndCorporateAssetsFacts.balance", "business.yearEndCorporateAssetsBalance", "million SEK");
        Map("BusinessYearEndCorporateAssetsFacts.transactions", "business.yearEndCorporateAssetsTransactions", "million SEK");

        Map("BusinessFourthQuarterMarginsFacts.income", "business.fourthQuarterMarginsIncome", "million SEK");
        Map("BusinessFourthQuarterMarginsFacts.margin", "business.fourthQuarterMarginsMargin", "%");
    }

    private void BindIncomeComparisons()
    {
        Map("HouseholdEconomyIncomeComparisonsFacts.gini", "householdEconomy.incomeComparisonsGini", "coefficient");
        Map("HouseholdEconomyIncomeComparisonsFacts.parity", "householdEconomy.incomeComparisonsParity", "%");

        Map("HouseholdEconomyHardshipTrendsFacts.adults", "householdEconomy.hardshipTrendsAdults", "%");
        Map("HouseholdEconomyHardshipTrendsFacts.young", "householdEconomy.hardshipTrendsYoung", "%");
    }

    private void BindDispensingAndMortality()
    {
        Map("HealthDispensingTrendsFacts.antibiotics", "health.dispensingTrendsAntibiotics", "prescriptions per 1,000 residents");
        Map("HealthDispensingTrendsFacts.penicillin", "health.dispensingTrendsPenicillin", "prescriptions per 1,000 residents");

        Map("HealthSeasonalMortalityFacts.covid", "health.seasonalMortalityCovid", "persons per 100,000 residents");
        Map("HealthSeasonalMortalityFacts.influenza", "health.seasonalMortalityInfluenza", "persons per 100,000 residents");
    }

    private void BindLifeExpectancyByAge()
    {
        Map("LifeExpectancyRemainingLifeFacts.atBirth", "lifeExpectancy.remainingLifeAtBirth", "years");
        Map("LifeExpectancyRemainingLifeFacts.atAgeSixtyFive", "lifeExpectancy.remainingLifeAtAgeSixtyFive", "years");
    }

    private void BindEarlyPregnancy()
    {
        Map("MaternalHealthEarlyPregnancyFacts.registration", "maternalHealth.earlyPregnancyRegistration", "%");
        Map("MaternalHealthEarlyPregnancyFacts.tobacco", "maternalHealth.earlyPregnancyTobacco", "%");
    }

    private void BindGeneralElections()
    {
        Map("ElectionsGeneralElectionsFacts.parliament", "elections.generalElectionsParliament", "%");
        Map("ElectionsGeneralElectionsFacts.regional", "elections.generalElectionsRegional", "%");
        Map("ElectionsGeneralElectionsFacts.municipal", "elections.generalElectionsMunicipal", "%");
    }

    private void BindJanuaryDemand()
    {
        Map("EnergyJanuaryDemandFacts.electricity", "energy.januaryDemandElectricity", "kWh");
        Map("EnergyJanuaryDemandFacts.heat", "energy.januaryDemandHeat", "kWh");
    }

    private void BindMigrationBalance()
    {
        Map("DemographyMigrationBalanceFacts.arrivals", "demography.migrationBalanceArrivals", "persons");
        Map("DemographyMigrationBalanceFacts.departures", "demography.migrationBalanceDepartures", "persons");
        Map("DemographyMigrationBalanceFacts.net", "demography.migrationBalanceNet", "persons");
    }

    private void BindGrossRegionalProduct()
    {
        Map("EconomyProductionPerResidentFacts.regional", "economy.productionPerResidentRegional", "thousand SEK per resident");
        Map("EconomyProductionPerResidentFacts.municipal", "economy.productionPerResidentMunicipal", "thousand SEK per resident");
    }

    private void BindSchoolFunding()
    {
        Map("EducationFinanceSchoolFundingFacts.compulsory", "educationFinance.schoolFundingCompulsory", "SEK per pupil");
        Map("EducationFinanceSchoolFundingFacts.upperSecondary", "educationFinance.schoolFundingUpperSecondary", "SEK per resident");
    }

    private void BindNationalOutlook()
    {
        Map("WorkNationalOutlookFacts.rising", "work.nationalOutlookRising", "occupations");
        Map("WorkNationalOutlookFacts.stable", "work.nationalOutlookStable", "occupations");
        Map("WorkNationalOutlookFacts.falling", "work.nationalOutlookFalling", "occupations");
    }

    private void BindDecemberConstruction()
    {
        Map("HousingDecemberConstructionFacts.apartments", "housing.decemberConstructionApartments", "index");
        Map("HousingDecemberConstructionFacts.houses", "housing.decemberConstructionHouses", "index");
    }

    private void BindDecemberPayroll()
    {
        Map("WorkDecemberPayrollFacts.payroll", "work.decemberPayrollPayroll", "thousand SEK");
        Map("WorkDecemberPayrollFacts.benefits", "work.decemberPayrollBenefits", "thousand SEK");
        Map("WorkDecemberPayrollFacts.withheld", "work.decemberPayrollWithheld", "thousand SEK");
    }

    private void BindDecemberAbsence()
    {
        Map("WorkDecemberAbsenceFacts.share", "work.decemberAbsenceShare", "%");
        Map("WorkDecemberAbsenceFacts.days", "work.decemberAbsenceDays", "days");
    }

    private void BindDecemberLending()
    {
        Map("FinanceDecemberLendingFacts.households", "finance.decemberLendingHouseholds", "million SEK");
        Map("FinanceDecemberLendingFacts.companies", "finance.decemberLendingCompanies", "million SEK");
    }

    private void BindDecemberVehicleGas()
    {
        Map("EnergyDecemberVehicleGasFacts.compressed", "energy.decemberVehicleGasCompressed", "thousand normal cubic metres");
        Map("EnergyDecemberVehicleGasFacts.compressedBiogas", "energy.decemberVehicleGasCompressedBiogas", "thousand normal cubic metres");
        Map("EnergyDecemberVehicleGasFacts.liquefied", "energy.decemberVehicleGasLiquefied", "thousand kg");
        Map("EnergyDecemberVehicleGasFacts.liquefiedBiogas", "energy.decemberVehicleGasLiquefiedBiogas", "thousand kg");
    }

    private void BindDecemberTradeVolumes()
    {
        Map("CommerceDecemberTradeVolumesFacts.imports", "commerce.decemberTradeVolumesImports", "index");
        Map("CommerceDecemberTradeVolumesFacts.exports", "commerce.decemberTradeVolumesExports", "index");
    }

    private void BindDecemberOutput()
    {
        Map("EconomyDecemberOutputFacts.monthly", "economy.decemberOutputMonthly", "%");
        Map("EconomyDecemberOutputFacts.annual", "economy.decemberOutputAnnual", "%");
    }

    private void BindDecemberInflation()
    {
        Map("EconomyDecemberInflationFacts.headline", "economy.decemberInflationHeadline", "%");
        Map("EconomyDecemberInflationFacts.fixedRates", "economy.decemberInflationFixedRates", "%");
        Map("EconomyDecemberInflationFacts.excludingEnergy", "economy.decemberInflationExcludingEnergy", "%");
    }

    private void BindDecemberCare()
    {
        Map("FamilySupportDecemberCareFacts.children", "familySupport.decemberCareChildren", "persons");
        Map("FamilySupportDecemberCareFacts.recipients", "familySupport.decemberCareRecipients", "persons");
    }

    private void BindDecemberAssistance()
    {
        Map("PersonalAssistanceDecemberAssistanceFacts.granted", "personalAssistance.decemberAssistanceGranted", "decisions");
        Map("PersonalAssistanceDecemberAssistanceFacts.declined", "personalAssistance.decemberAssistanceDeclined", "decisions");
    }

    private void BindSchoolPolicies()
    {
        Map("PreventionSchoolPoliciesFacts.compulsory", "prevention.schoolPoliciesCompulsory", "reporting authorities");
        Map("PreventionSchoolPoliciesFacts.upperSecondary", "prevention.schoolPoliciesUpperSecondary", "reporting authorities");
    }

    private void BindRetailChecks()
    {
        Map("PreventionRetailChecksFacts.outlets", "prevention.retailChecksOutlets", "outlets");
        Map("PreventionRetailChecksFacts.purchases", "prevention.retailChecksPurchases", "test purchases");
    }

    private void BindSupervisionStaff()
    {
        Map("PreventionSupervisionStaffFacts.beer", "prevention.supervisionStaffBeer", "full-time equivalents");
        Map("PreventionSupervisionStaffFacts.tobacco", "prevention.supervisionStaffTobacco", "full-time equivalents");
    }

    private void BindGreenSpaceByArea()
    {
        Map("EnvironmentalHealthGreenSpaceByAreaFacts.metropolitan", "environmentalHealth.greenSpaceByAreaMetropolitan", "%");
        Map("EnvironmentalHealthGreenSpaceByAreaFacts.largerCities", "environmentalHealth.greenSpaceByAreaLargerCities", "%");
        Map("EnvironmentalHealthGreenSpaceByAreaFacts.smallerTownsAndRural", "environmentalHealth.greenSpaceByAreaSmallerTownsAndRural", "%");
    }

    private void BindSummerHeatByArea()
    {
        Map("EnvironmentalHealthSummerHeatByAreaFacts.metropolitan", "environmentalHealth.summerHeatByAreaMetropolitan", "%");
        Map("EnvironmentalHealthSummerHeatByAreaFacts.largerCities", "environmentalHealth.summerHeatByAreaLargerCities", "%");
        Map("EnvironmentalHealthSummerHeatByAreaFacts.smallerTownsAndRural", "environmentalHealth.summerHeatByAreaSmallerTownsAndRural", "%");
    }

    private void BindYearEndFundSaving()
    {
        Map("FinanceYearEndFundSavingFacts.purchases", "finance.yearEndFundSavingPurchases", "million SEK");
        Map("FinanceYearEndFundSavingFacts.redemptions", "finance.yearEndFundSavingRedemptions", "million SEK");
        Map("FinanceYearEndFundSavingFacts.net", "finance.yearEndFundSavingNet", "million SEK");
        Map("FinanceYearEndFundSavingFacts.holdings", "finance.yearEndFundSavingHoldings", "million SEK");
    }

    private void BindFourthQuarterCurrentAccount()
    {
        Map("FinanceFourthQuarterCurrentAccountFacts.exports", "finance.fourthQuarterCurrentAccountExports", "billion SEK");
        Map("FinanceFourthQuarterCurrentAccountFacts.imports", "finance.fourthQuarterCurrentAccountImports", "billion SEK");
        Map("FinanceFourthQuarterCurrentAccountFacts.balance", "finance.fourthQuarterCurrentAccountBalance", "billion SEK");
    }

    private void BindYearEndPosition()
    {
        Map("FinanceYearEndPositionFacts.net", "finance.yearEndPositionNet", "billion SEK");
        Map("FinanceYearEndPositionFacts.assets", "finance.yearEndPositionAssets", "billion SEK");
        Map("FinanceYearEndPositionFacts.liabilities", "finance.yearEndPositionLiabilities", "billion SEK");
    }

    private void BindFourthQuarterPremiums()
    {
        Map("FinanceFourthQuarterPremiumsFacts.life", "finance.fourthQuarterPremiumsLife", "million SEK");
        Map("FinanceFourthQuarterPremiumsFacts.nonLife", "finance.fourthQuarterPremiumsNonLife", "million SEK");
    }

    private void BindFourthQuarterProductivity()
    {
        Map("EconomyFourthQuarterProductivityFacts.total", "economy.fourthQuarterProductivityTotal", "%");
        Map("EconomyFourthQuarterProductivityFacts.goods", "economy.fourthQuarterProductivityGoods", "%");
        Map("EconomyFourthQuarterProductivityFacts.services", "economy.fourthQuarterProductivityServices", "%");
    }

    private void BindDecemberProducerPrices()
    {
        Map("EconomyDecemberProducerPricesFacts.producer", "economy.decemberProducerPricesProducer", "%");
        Map("EconomyDecemberProducerPricesFacts.imports", "economy.decemberProducerPricesImports", "%");
        Map("EconomyDecemberProducerPricesFacts.exports", "economy.decemberProducerPricesExports", "%");
    }

    private void BindFourthQuarterEnergy()
    {
        Map("EnergyFourthQuarterEnergyFacts.coal", "energy.fourthQuarterEnergyCoal", "TJ");
        Map("EnergyFourthQuarterEnergyFacts.coke", "energy.fourthQuarterEnergyCoke", "TJ");
        Map("EnergyFourthQuarterEnergyFacts.gas", "energy.fourthQuarterEnergyGas", "TJ");
    }

    private void BindFourthQuarterHeat()
    {
        Map("EnergyFourthQuarterHeatFacts.wasteHeat", "energy.fourthQuarterHeatWasteHeat", "GWh");
        Map("EnergyFourthQuarterHeatFacts.heatPumps", "energy.fourthQuarterHeatHeatPumps", "GWh");
        Map("EnergyFourthQuarterHeatFacts.electricBoilers", "energy.fourthQuarterHeatElectricBoilers", "GWh");
    }

    private void BindHouseholdAirEmissions()
    {
        Map("ClimateHouseholdAirEmissionsFacts.greenhouse", "climate.householdAirEmissionsGreenhouse", "kilotonnes CO2e");
        Map("ClimateHouseholdAirEmissionsFacts.fossil", "climate.householdAirEmissionsFossil", "kilotonnes");
        Map("ClimateHouseholdAirEmissionsFacts.fineParticles", "climate.householdAirEmissionsFineParticles", "tonnes");
    }

    private void BindSpringStaffing()
    {
        Map("WorkSpringStaffingFacts.increase", "work.springStaffingIncrease", "%");
        Map("WorkSpringStaffingFacts.decrease", "work.springStaffingDecrease", "%");
        Map("WorkSpringStaffingFacts.stable", "work.springStaffingStable", "%");
    }

    private void BindMayTurnoutPlans()
    {
        Map("PublicOpinionMayTurnoutPlansFacts.yes", "publicOpinion.mayTurnoutPlansYes", "%");
        Map("PublicOpinionMayTurnoutPlansFacts.maybe", "publicOpinion.mayTurnoutPlansMaybe", "%");
        Map("PublicOpinionMayTurnoutPlansFacts.no", "publicOpinion.mayTurnoutPlansNo", "%");
    }

    private void BindCountyStudyAid()
    {
        Map("StudentFinanceCountyStudyAidFacts.stockholm", "studentFinance.countyStudyAidStockholm", "persons");
        Map("StudentFinanceCountyStudyAidFacts.skane", "studentFinance.countyStudyAidSkane", "persons");
        Map("StudentFinanceCountyStudyAidFacts.vasterbotten", "studentFinance.countyStudyAidVasterbotten", "persons");
    }

    private void BindCountyBorrowers()
    {
        Map("StudentDebtCountyBorrowersFacts.stockholm", "studentDebt.countyBorrowersStockholm", "persons");
        Map("StudentDebtCountyBorrowersFacts.skane", "studentDebt.countyBorrowersSkane", "persons");
        Map("StudentDebtCountyBorrowersFacts.vasterbotten", "studentDebt.countyBorrowersVasterbotten", "persons");
    }

    private void BindSchoolStressByArea()
    {
        Map("SchoolLifeSchoolStressByAreaFacts.stockholm", "schoolLife.schoolStressByAreaStockholm", "%");
        Map("SchoolLifeSchoolStressByAreaFacts.skane", "schoolLife.schoolStressByAreaSkane", "%");
        Map("SchoolLifeSchoolStressByAreaFacts.vasterbotten", "schoolLife.schoolStressByAreaVasterbotten", "%");
    }

    private void BindChildGreenSpaceByCounty()
    {
        Map("EnvironmentalHealthChildGreenSpaceFacts.stockholm", "environmentalHealth.childGreenSpaceStockholm", "%");
        Map("EnvironmentalHealthChildGreenSpaceFacts.skane", "environmentalHealth.childGreenSpaceSkane", "%");
        Map("EnvironmentalHealthChildGreenSpaceFacts.vasterbotten", "environmentalHealth.childGreenSpaceVasterbotten", "%");
    }

    private void BindLandskronaInvoices()
    {
        Map("PublicAdministrationLandskronaInvoicesFacts.amount", "publicAdministration.landskronaInvoicesAmount", "SEK");
        Map("PublicAdministrationLandskronaInvoicesFacts.lines", "publicAdministration.landskronaInvoicesLines", "lines");
        Map("PublicAdministrationLandskronaInvoicesFacts.negative", "publicAdministration.landskronaInvoicesNegative", "lines");
        Map("PublicAdministrationLandskronaInvoicesFacts.outside", "publicAdministration.landskronaInvoicesOutside", "lines");
    }

    private void BindWorkplaceAi()
    {
        Map("DigitalWorkplaceAiFacts.small", "digital.workplaceAiSmall", "%");
        Map("DigitalWorkplaceAiFacts.medium", "digital.workplaceAiMedium", "%");
        Map("DigitalWorkplaceAiFacts.large", "digital.workplaceAiLarge", "%");
    }

    private void BindWorkplaceCloud()
    {
        Map("DigitalWorkplaceCloudFacts.small", "digital.workplaceCloudSmall", "%");
        Map("DigitalWorkplaceCloudFacts.medium", "digital.workplaceCloudMedium", "%");
        Map("DigitalWorkplaceCloudFacts.large", "digital.workplaceCloudLarge", "%");
    }

    private void BindGradeNineLanguages()
    {
        Map("EducationGradeNineLanguagesFacts.frenchGirls", "education.gradeNineLanguagesFrenchGirls", "pupils");
        Map("EducationGradeNineLanguagesFacts.spanishGirls", "education.gradeNineLanguagesSpanishGirls", "pupils");
        Map("EducationGradeNineLanguagesFacts.germanGirls", "education.gradeNineLanguagesGermanGirls", "pupils");
    }

    private void BindComprehensiveSchoolRoll()
    {
        Map("EducationComprehensiveSchoolRollFacts.total", "education.comprehensiveSchoolRollTotal", "pupils");
        Map("EducationComprehensiveSchoolRollFacts.girls", "education.comprehensiveSchoolRollGirls", "pupils");
        Map("EducationComprehensiveSchoolRollFacts.boys", "education.comprehensiveSchoolRollBoys", "pupils");
    }

    private void BindSchoolMap()
    {
        Map("EducationSchoolMapFacts.malmo", "education.schoolMapMalmo", "listings");
        Map("EducationSchoolMapFacts.skovde", "education.schoolMapSkovde", "listings");
    }

    private void BindParkingMap()
    {
        Map("TransportParkingMapFacts.listed", "transport.parkingMapListed", "listings");
        Map("TransportParkingMapFacts.accessible", "transport.parkingMapAccessible", "listings");
    }

    private void BindCountyExercise()
    {
        Map("LivingHabitsCountyExerciseFacts.stockholm", "livingHabits.countyExerciseStockholm", "%");
        Map("LivingHabitsCountyExerciseFacts.skane", "livingHabits.countyExerciseSkane", "%");
        Map("LivingHabitsCountyExerciseFacts.vasterbotten", "livingHabits.countyExerciseVasterbotten", "%");
    }

    private void BindCountyStress()
    {
        Map("HealthCountyStressFacts.stockholm", "health.countyStressStockholm", "%");
        Map("HealthCountyStressFacts.skane", "health.countyStressSkane", "%");
        Map("HealthCountyStressFacts.vasterbotten", "health.countyStressVasterbotten", "%");
    }

    private void BindCountyDentalCosts()
    {
        Map("DentalCareCountyDentalCostsFacts.stockholm", "dentalCare.countyDentalCostsStockholm", "%");
        Map("DentalCareCountyDentalCostsFacts.skane", "dentalCare.countyDentalCostsSkane", "%");
        Map("DentalCareCountyDentalCostsFacts.vasterbotten", "dentalCare.countyDentalCostsVasterbotten", "%");
    }

    private void BindDailyDifficulties()
    {
        Map("HealthEquityDailyDifficultiesFacts.hearing", "healthEquity.dailyDifficultiesHearing", "%");
        Map("HealthEquityDailyDifficultiesFacts.seeing", "healthEquity.dailyDifficultiesSeeing", "%");
        Map("HealthEquityDailyDifficultiesFacts.walking", "healthEquity.dailyDifficultiesWalking", "%");
    }

    private void BindAnnualRentMovement()
    {
        Map("HousingAnnualRentMovementFacts.change", "housing.annualRentMovementChange", "%");
        Map("HousingAnnualRentMovementFacts.margin", "housing.annualRentMovementMargin", "percentage points");
    }

    private void BindYearEndConstruction()
    {
        Map("HousingYearEndConstructionFacts.starts", "housing.yearEndConstructionStarts", "dwellings");
        Map("HousingYearEndConstructionFacts.completions", "housing.yearEndConstructionCompletions", "dwellings");
    }

    private void BindYearEndHousePrices()
    {
        Map("PropertyMarketYearEndHousePricesFacts.permanent", "propertyMarket.yearEndHousePricesPermanent", "thousand SEK");
        Map("PropertyMarketYearEndHousePricesFacts.holiday", "propertyMarket.yearEndHousePricesHoliday", "thousand SEK");
    }

    private void BindHistoricPriceLevels()
    {
        Map("EconomyHistoricPriceLevelsFacts.fixed", "economy.historicPriceLevelsFixed", "index (1987 = 100)");
        Map("EconomyHistoricPriceLevelsFacts.excludingEnergy", "economy.historicPriceLevelsExcludingEnergy", "index (1987 = 100)");
        Map("EconomyHistoricPriceLevelsFacts.constantTaxes", "economy.historicPriceLevelsConstantTaxes", "index (1987 = 100)");
    }

    private void BindCountyReadmissions()
    {
        Map("HospitalCareCountyReadmissionsFacts.stockholm", "hospitalCare.countyReadmissionsStockholm", "%");
        Map("HospitalCareCountyReadmissionsFacts.skane", "hospitalCare.countyReadmissionsSkane", "%");
    }

    private void BindLocalAudit()
    {
        Map("PublicAdministrationLocalAuditFacts.cost", "publicAdministration.localAuditCost", "per mille");
    }

    private void BindOatComposition()
    {
        Map("OatCompositionFacts.protein", "food.oatProtein", "g");
        Map("OatCompositionFacts.fibre", "food.oatFibre", "g");
        Map("OatCompositionFacts.energy", "food.oatEnergy", "kcal");
    }

    private void BindLakeFish()
    {
        Map("LakeFishFacts.assessed", "water.surveyedFishLakes", "lakes");
        Map("LakeFishFacts.high", "water.highFishStatus", "lakes");
        Map("LakeFishFacts.good", "water.goodFishStatus", "lakes");
    }

    private void BindFamiliesWithChildren()
    {
        Map("FamiliesWithChildrenFacts.one", "childhood.oneChildFamilies", "families");
        Map("FamiliesWithChildrenFacts.two", "childhood.twoChildFamilies", "families");
    }

    private void BindAgencyBoards()
    {
        Map("AgencyBoardFacts.members", "leadership.womenAgencyMembers", "%");
        Map("AgencyBoardFacts.chairs", "leadership.womenAgencyChairs", "%");
    }

    private void BindSecurityFunds()
    {
        Map("SecurityFundFacts.inflows", "governmentAccounts.securityFundInflows", "million SEK");
        Map("SecurityFundFacts.outflows", "governmentAccounts.securityFundOutflows", "million SEK");
        Map("SecurityFundFacts.balance", "governmentAccounts.securityFundBalance", "million SEK");
    }

    private void BindProtectionBudget()
    {
        Map("ProtectionBudgetFacts.receipts", "governmentAccounts.protectionReceipts", "million SEK");
        Map("ProtectionBudgetFacts.spending", "governmentAccounts.protectionSpending", "million SEK");
    }

    private void BindSchoolBudget()
    {
        Map("SchoolBudgetFacts.compulsory", "educationFinance.compulsoryOperatingShare", "%");
        Map("SchoolBudgetFacts.secondary", "educationFinance.secondaryOperatingShare", "%");
    }

    private void BindTreatmentCosts()
    {
        Map("TreatmentCostFacts.housing", "socialWork.addictionHousingDay", "SEK per day");
        Map("TreatmentCostFacts.institution", "socialWork.addictionInstitutionDay", "SEK per day");
    }

    private void BindRegionalMargins()
    {
        Map("RegionalMarginFacts.region", "regionalFinance.regionCostMargin", "%");
        Map("RegionalMarginFacts.group", "regionalFinance.regionalGroupCostMargin", "%");
    }

    private void BindContactExperience()
    {
        Map("ContactExperienceFacts.phone", "publicOpinion.easeByPhone", "index");
        Map("ContactExperienceFacts.email", "publicOpinion.easeByEmail", "index");
    }

    private void BindDigitalBorrowing()
    {
        Map("DigitalBorrowingFacts.ebooks", "culture.hebyEbookLoans", "loans");
        Map("DigitalBorrowingFacts.audiobooks", "culture.hebyAudioLoans", "loans");
    }

    private void BindOverseasAid()
    {
        Map("OverseasAidFacts.firstHalf", "studentFinance.abroadFirstHalf", "persons");
        Map("OverseasAidFacts.secondHalf", "studentFinance.abroadSecondHalf", "persons");
    }

    private void BindCountyAntibiotics()
    {
        Map("CountyAntibioticFacts.stockholm", "elderCare.stockholmAntibioticShare", "%");
        Map("CountyAntibioticFacts.skane", "elderCare.skaneAntibioticShare", "%");
        Map("CountyAntibioticFacts.vasterbotten", "elderCare.vasterbottenAntibioticShare", "%");
    }

    private void BindBerryHarvest()
    {
        Map("BerryHarvestFacts.strawberries", "agriculture.strawberryHarvest", "tonnes");
        Map("BerryHarvestFacts.raspberries", "agriculture.raspberryHarvest", "tonnes");
    }

    private void BindFarmOutput()
    {
        Map("FarmOutputFacts.contribution", "agriculture.agriculturalContribution", "million SEK");
        Map("FarmOutputFacts.share", "agriculture.agriculturalOutputShare", "%");
    }

    private void BindIncomeShares()
    {
        Map("IncomeSharesFacts.wages", "business.annualWageShare", "%");
        Map("IncomeSharesFacts.profits", "business.annualProfitShare", "%");
    }

    private void BindJobQuality()
    {
        Map("JobQualityFacts.satisfied", "work.jobSatisfaction", "%");
        Map("JobQualityFacts.meaningful", "work.meaningfulWork", "%");
    }

    private void BindGuardianship()
    {
        Map("GuardianshipFacts.represented", "justice.legalRepresentatives", "per 1,000 residents");
        Map("GuardianshipFacts.cost", "justice.guardianSupervisionCost", "SEK per assignment");
    }

    private void BindVoterGroups()
    {
        Map("VoterGroupFacts.youngAdults", "elections.youngMunicipalVoters", "%");
        Map("VoterGroupFacts.olderAdults", "elections.olderMunicipalVoters", "%");
    }

    private void BindCountyTransitionAid()
    {
        Map("CountyTransitionAidFacts.stockholm", "studentFinance.transitionStockholm", "persons");
        Map("CountyTransitionAidFacts.skane", "studentFinance.transitionSkane", "persons");
    }

    private void BindCountyCareSurvey()
    {
        Map("CountyCareSurveyFacts.stockholm", "elderCare.careCoverageStockholm", "%");
        Map("CountyCareSurveyFacts.skane", "elderCare.careCoverageSkane", "%");
        Map("CountyCareSurveyFacts.vasterbotten", "elderCare.careCoverageVasterbotten", "%");
    }

    private void BindHistoricalEnergySupply()
    {
        Map("HistoricalEnergySupplyFacts.imports", "energy.historicalPowerImports", "TJ");
        Map("HistoricalEnergySupplyFacts.exports", "energy.historicalPowerExports", "TJ");
    }

    private void BindHeatSources()
    {
        Map("HeatSourceFacts.combinedPlants", "energy.cogenerationHeat", "MWh");
        Map("HeatSourceFacts.heatPumps", "energy.pumpedHeat", "MWh");
        Map("HeatSourceFacts.wasteHeat", "energy.recoveredHeat", "MWh");
    }

    private void BindStudyCircles()
    {
        Map("StudyCircleFacts.distance", "adultEducation.distanceCircles", "events");
        Map("StudyCircleFacts.inPerson", "adultEducation.inPersonCircles", "events");
        Map("StudyCircleFacts.blended", "adultEducation.blendedCircles", "events");
    }

    private void BindResearchFundingShare()
    {
        Map("ResearchFundingShareFacts.civilian", "researchAndDevelopment.civilResearchFunds", "million SEK");
        Map("ResearchFundingShareFacts.share", "researchAndDevelopment.researchAppropriationShare", "%");
    }

    private void BindLodging()
    {
        Map("LodgingCapacityFacts.beds", "tourism.lodgingBeds", "beds");
        Map("LodgingCapacityFacts.nights", "tourism.lodgingNights", "guest nights");
        Map("LodgingCapacityFacts.occupancy", "tourism.lodgingOccupancy", "%");
    }

    private void BindLibraryRatings()
    {
        Map("LibraryRatingFacts.books", "publicOpinion.libraryBookRating", "%");
        Map("LibraryRatingFacts.digital", "publicOpinion.digitalCollectionRating", "%");
    }

    private void BindRepaymentReductions()
    {
        Map("RepaymentReductionFacts.total", "studentDebt.reducedPaymentRecipients", "persons");
        Map("RepaymentReductionFacts.income", "studentDebt.incomeBasedReductions", "persons");
        Map("RepaymentReductionFacts.studies", "studentDebt.studyBasedReductions", "persons");
    }

    private void BindQuarterlyDentalRates()
    {
        Map("DentalAntibioticFacts.all", "medicineSupply.fourthQuarterDentalPrescriptions", "prescriptions per 1,000 residents");
        Map("DentalAntibioticFacts.amoxicillin", "medicineSupply.fourthQuarterDentalAmoxicillin", "prescriptions per 1,000 residents");
    }

    private void BindInfantMortalityRates()
    {
        Map("InfantMortalityRateFacts.firstDay", "maternalHealth.firstDayMortalityRate", "deaths per 1,000 live births");
        Map("InfantMortalityRateFacts.firstWeek", "maternalHealth.firstWeekMortalityRate", "deaths per 1,000 live births");
        Map("InfantMortalityRateFacts.firstYear", "maternalHealth.firstYearMortalityRate", "deaths per 1,000 live births");
    }

    private void BindYouthExclusion()
    {
        Map("YouthExclusionFacts.people", "work.youthSurveyCount", "thousand persons");
        Map("YouthExclusionFacts.share", "work.youthSurveyShare", "%");
        Map("YouthExclusionFacts.change", "work.youthShareChange", "percentage points");
    }

    private void BindFoodTrade()
    {
        Map("FoodTradeFacts.imports", "commerce.foodImportValue", "thousand SEK");
        Map("FoodTradeFacts.exports", "commerce.foodExportValue", "thousand SEK");
    }

    private void BindPublicCompanyTurnover()
    {
        Map("PublicCompanyTurnoverFacts.municipal", "business.municipalCompanyTurnover", "million SEK");
        Map("PublicCompanyTurnoverFacts.regional", "business.regionalCompanyTurnover", "million SEK");
        Map("PublicCompanyTurnoverFacts.state", "business.stateCompanyTurnover", "million SEK");
    }

    private void BindIndustryProduction()
    {
        Map("IndustryProductionFacts.output", "economy.marketOutput", "million SEK");
        Map("IndustryProductionFacts.inputs", "economy.marketInputs", "million SEK");
        Map("IndustryProductionFacts.valueAdded", "economy.marketValueAdded", "million SEK");
    }

    private void BindHouseholdPowerCosts()
    {
        Map("HouseholdPowerCostFacts.firstHalf", "energy.firstHalfHouseholdPowerPrice", "öre per kWh");
        Map("HouseholdPowerCostFacts.secondHalf", "energy.secondHalfHouseholdPowerPrice", "öre per kWh");
    }

    private void BindPortfolioHoldings()
    {
        Map("ForeignPortfolioFacts.total", "finance.foreignPortfolioTotal", "billion SEK");
        Map("ForeignPortfolioFacts.shares", "finance.foreignPortfolioShares", "billion SEK");
    }

    private void BindNutrientRemoval()
    {
        Map("NutrientRemovalFacts.phosphorus", "water.phosphorusRemovalRate", "%");
        Map("NutrientRemovalFacts.nitrogen", "water.nitrogenRemovalRate", "%");
    }

    private void BindPovertyRiskByBirthplace()
    {
        Map("PovertyRiskFacts.bornInSweden", "householdEconomy.povertyRiskSwedishBorn", "%");
        Map("PovertyRiskFacts.bornAbroad", "householdEconomy.povertyRiskForeignBorn", "%");
    }

    private void BindSchoolExpenditure()
    {
        Map("CompulsorySchoolExpenditureFacts.teaching", "educationFinance.compulsoryTeachingCosts", "thousand SEK");
        Map("CompulsorySchoolExpenditureFacts.meals", "educationFinance.compulsoryMealCosts", "thousand SEK");
    }

    private void BindRegionalExpenditure()
    {
        Map("RegionalExpenditureFacts.primary", "publicAdministration.primaryCareGrossCosts", "million SEK");
        Map("RegionalExpenditureFacts.psychiatric", "publicAdministration.psychiatricGrossCosts", "million SEK");
    }

    private void BindApartmentProduction()
    {
        Map("ApartmentProductionFacts.land", "housing.apartmentLandCost", "SEK per dwelling");
        Map("ApartmentProductionFacts.building", "housing.apartmentBuildingCost", "SEK per dwelling");
    }

    private void BindOpeningDebtByRegistration()
    {
        Map("OpeningDebtRegistrationFacts.registered", "studentDebt.registeredBorrowers", "persons");
        Map("OpeningDebtRegistrationFacts.unregistered", "studentDebt.borrowersOutsideRegister", "persons");
    }

    private void BindStudyRegistration()
    {
        Map("StudyRegistrationFacts.registered", "studentFinance.registeredStudyRecipients", "persons");
        Map("StudyRegistrationFacts.unregistered", "studentFinance.studyRecipientsOutsideRegister", "persons");
    }

    private void BindDecemberRegistrations()
    {
        Map("DecemberRegistrationFacts.cars", "transport.decemberPassengerCars", "cars");
        Map("DecemberRegistrationFacts.annualChange", "transport.decemberRegistrationChange", "%");
    }

    private void BindHolidayHomesSold()
    {
        Map("HolidayHomeSalesFacts.sales", "propertyMarket.holidayHomePurchases", "sales");
        Map("HolidayHomeSalesFacts.meanPrice", "propertyMarket.holidayHomeMeanPrice", "thousand SEK");
    }

    private void BindTransportFootprint()
    {
        Map("TransportFootprintFacts.roads", "landUse.roadLandArea", "hectares");
        Map("TransportFootprintFacts.railways", "landUse.railwayLandArea", "hectares");
    }

    private void BindDecemberDebtHoldings()
    {
        Map("DecemberDebtHoldingsFacts.marketValue", "finance.nonresidentMarketValue", "million SEK");
        Map("DecemberDebtHoldingsFacts.nominalValue", "finance.nonresidentNominalValue", "million SEK");
    }

    private void BindEuropeanParticipation()
    {
        Map("EuropeanParticipationFacts.youngAdults", "elections.europeanYoungTurnout", "%");
        Map("EuropeanParticipationFacts.olderAdults", "elections.europeanOlderTurnout", "%");
    }

    private void BindHousingReviews()
    {
        Map("HousingReviewFacts.households", "incomeSupport.reviewedHousingHouseholds", "households");
        Map("HousingReviewFacts.repaymentShare", "incomeSupport.housingRepaymentShare", "%");
    }

    private void BindOccupationalAbsence()
    {
        Map("OccupationalAbsenceFacts.newSpells", "incomeSupport.sicknessSpellRate", "per 1,000 workers");
        Map("OccupationalAbsenceFacts.meanDays", "incomeSupport.workerSicknessDays", "days per worker");
    }

    private void BindDecemberAnnuities()
    {
        Map("DecemberAnnuitiesFacts.recipients", "incomeSupport.priorCohortAnnuityRecipients", "persons");
        Map("DecemberAnnuitiesFacts.payments", "incomeSupport.priorCohortAnnuityPayments", "SEK thousand");
    }

    private void BindFirstAwardsBySex()
    {
        Map("FirstAwardsBySexFacts.women", "personalAssistance.firstAssistanceWomen", "awards");
        Map("FirstAwardsBySexFacts.men", "personalAssistance.firstAssistanceMen", "awards");
    }

    private void BindDecemberCareAllowance()
    {
        Map("DecemberCareAllowanceFacts.children", "incomeSupport.decemberAllowanceChildren", "children");
        Map("DecemberCareAllowanceFacts.recipients", "incomeSupport.decemberAllowanceRecipients", "persons");
    }

    private void BindDecemberFuelDeliveries()
    {
        Map("DecemberFuelDeliveriesFacts.petrol", "energy.decemberPetrolDeliveries", "m³");
        Map("DecemberFuelDeliveriesFacts.diesel", "energy.decemberDieselDeliveries", "m³");
    }

    private void BindDisposableIncomeShares()
    {
        Map("DisposableIncomeSharesFacts.topTen", "householdEconomy.topDecileDisposableShare", "%");
        Map("DisposableIncomeSharesFacts.topOne", "householdEconomy.topPercentileDisposableShare", "%");
    }

    private void BindBoardProduction()
    {
        Map("BoardProductionFacts.typical", "environment.particleBoardTypical", "kg CO₂e/kg");
        Map("BoardProductionFacts.conservative", "environment.particleBoardConservative", "kg CO₂e/kg");
    }

    private void BindSealSamples()
    {
        Map("SealSampleFacts.grey", "marineWildlife.greySealSamples", "records");
        Map("SealSampleFacts.harbour", "marineWildlife.harbourSealSamples", "records");
        Map("SealSampleFacts.ringed", "marineWildlife.ringedSealSamples", "records");
    }

    private void BindGraduateEmployment()
    {
        Map("VocationalEmploymentFacts.graduates", "adultEducation.vocationalFollowUpCount", "graduates");
        Map("VocationalEmploymentFacts.before", "adultEducation.workingBeforeTraining", "%");
        Map("VocationalEmploymentFacts.after", "adultEducation.workingAfterTraining", "%");
    }

    private void BindSettlementPopulation()
    {
        Map("SettlementPopulationFacts.urban", "landUse.urbanResidents", "persons");
        Map("SettlementPopulationFacts.rural", "landUse.ruralResidents", "persons");
    }

    private void BindOnlineForms()
    {
        Map("OnlineFormsFacts.share", "digitalInclusion.downloadedPublicForms", "%");
        Map("OnlineFormsFacts.margin", "digitalInclusion.publicFormsMargin", "percentage points");
    }

    private void BindServiceMargins()
    {
        Map("ServiceMarginFacts.lowerQuartile", "business.serviceMarginLowerQuartile", "%");
        Map("ServiceMarginFacts.median", "business.serviceMarginMedian", "%");
        Map("ServiceMarginFacts.upperQuartile", "business.serviceMarginUpperQuartile", "%");
    }

    private void BindLivestockTotals()
    {
        Map("LivestockTotalFacts.cattle", "agriculture.historicalCattle", "animals");
        Map("LivestockTotalFacts.sheep", "agriculture.historicalSheep", "animals");
        Map("LivestockTotalFacts.pigs", "agriculture.historicalPigs", "animals");
    }

    private void BindHotelSeason()
    {
        Map("HotelSeasonFacts.january", "tourism.januaryHotelNights", "nights");
        Map("HotelSeasonFacts.july", "tourism.julyHotelNights", "nights");
    }

    private void BindChildSeparation()
    {
        Map("ChildSeparationFacts.affected", "childhood.childrenExperiencingSeparation", "children");
        Map("ChildSeparationFacts.population", "childhood.childrenAtRiskOfSeparation", "children");
        Map("ChildSeparationFacts.share", "childhood.childSeparationShare", "%");
    }

    private void BindHouseholdEmployment()
    {
        Map("HouseholdEmploymentFacts.withChildren", "work.employmentWithChildren", "%");
        Map("HouseholdEmploymentFacts.withoutChildren", "work.employmentWithoutChildren", "%");
    }

    private void BindSettlementWork()
    {
        Map("SettlementWorkFacts.belowUpperSecondary", "migration.settledBasicEducationEmployment", "%");
        Map("SettlementWorkFacts.upperSecondary", "migration.settledUpperSecondaryEmployment", "%");
        Map("SettlementWorkFacts.postSecondary", "migration.settledPostSecondaryEmployment", "%");
    }

    private void BindDwellingSize()
    {
        Map("NewDwellingSizeFacts.apartments", "housing.newApartmentArea", "m²");
        Map("NewDwellingSizeFacts.houses", "housing.groupBuiltHouseArea", "m²");
    }

    private void BindDoctoralWork()
    {
        Map("DoctoralWorkFacts.women", "higherEducation.womenWorkingAfterMedicalDoctorate", "persons");
        Map("DoctoralWorkFacts.men", "higherEducation.menWorkingAfterMedicalDoctorate", "persons");
    }

    private void BindHistoricalGoodsTrade()
    {
        Map("HistoricalGoodsTradeFacts.imports", "commerce.historicalGoodsImports", "thousand SEK");
        Map("HistoricalGoodsTradeFacts.exports", "commerce.historicalGoodsExports", "thousand SEK");
    }

    private void BindSafetyLetters()
    {
        Map("MedicineSafetyLetterFacts.letters", "medicineSupply.listedSafetyLetters", "documents");
        Map("MedicineSafetyLetterFacts.products", "medicineSupply.productsWithSafetyLetters", "products");
        Map("MedicineSafetyLetterFacts.links", "medicineSupply.safetyLetterLinks", "links");
    }

    private void BindCampylobacterOrigins()
    {
        Map("CampylobacterCaseFacts.total", "health.reportedCampylobacterCases", "cases");
        Map("CampylobacterCaseFacts.domestic", "health.domesticCampylobacterCases", "cases");
        Map("CampylobacterCaseFacts.imported", "health.importedCampylobacterCases", "cases");
    }

    private void BindHouseholdBudget()
    {
        Map("HouseholdBudgetFacts.spending", "householdEconomy.meanHouseholdSpending", "SEK per household");
        Map("HouseholdBudgetFacts.income", "householdEconomy.meanHouseholdDisposableIncome", "SEK per household");
    }

    private void BindPersonalTaxes()
    {
        Map("PersonalTaxFacts.finalTax", "taxation.finalPersonalTax", "million SEK");
        Map("PersonalTaxFacts.capitalIncomeTax", "taxation.nationalCapitalIncomeTax", "million SEK");
    }

    private void BindRegionalFinances()
    {
        Map("RegionalFinanceFacts.taxRevenue", "governmentAccounts.combinedRegionalTaxRevenue", "million SEK");
        Map("RegionalFinanceFacts.result", "governmentAccounts.combinedRegionalAnnualResult", "million SEK");
    }

    private void BindNationalPayroll()
    {
        Map("NationalPayrollFacts.payroll", "work.totalAnnualPayroll", "billion SEK");
        Map("NationalPayrollFacts.taxWithheld", "work.annualTaxWithheld", "billion SEK");
    }

    private void BindPublicBasePay()
    {
        Map("PublicBasePayFacts.basePay", "work.centralGovernmentBasePay", "SEK per month");
        Map("PublicBasePayFacts.salary", "work.centralGovernmentMonthlySalary", "SEK per month");
    }

    private void BindPrivatePay()
    {
        Map("PrivatePayFacts.monthlySalary", "work.privateMedianMonthlySalary", "SEK per month");
        Map("PrivatePayFacts.hourlyPay", "work.privateMedianHourlyPay", "SEK per hour");
    }

    private void BindReserveEnergy()
    {
        Map("ReserveEnergyFacts.up", "energy.restorationUpInCentralSweden", "MWh");
        Map("ReserveEnergyFacts.down", "energy.restorationDownInCentralSweden", "MWh");
    }

    private void BindDentalAllowance()
    {
        Map("DentalAllowanceFacts.recipients", "health.generalDentalAllowanceRecipients", "persons");
        Map("DentalAllowanceFacts.share", "health.generalDentalAllowanceShare", "%");
    }

    private void BindChildAllowanceChange()
    {
        Map("ChildAllowanceChangeFacts.shared", "familySupport.decemberSharedAllowance", "children");
        Map("ChildAllowanceChangeFacts.changed", "familySupport.decemberAllowanceChanges", "children");
        Map("ChildAllowanceChangeFacts.share", "familySupport.decemberAllowanceChangeShare", "%");
    }

    private void BindTradePrices()
    {
        Map("TradePricesFacts.imports", "economy.decemberImportPriceChange", "%");
        Map("TradePricesFacts.exports", "economy.decemberExportPriceChange", "%");
    }

    private void BindTradeVolume()
    {
        Map("TradeVolumeFacts.imports", "commerce.fourthQuarterImportVolume", "index");
        Map("TradeVolumeFacts.exports", "commerce.fourthQuarterExportVolume", "index");
    }

    private void BindOnlineTurnoverShare()
    {
        Map("OnlineTurnoverShareFacts.share", "digital.electronicTurnoverShare", "%");
        Map("OnlineTurnoverShareFacts.margin", "digital.electronicTurnoverMargin", "percentage points");
    }

    private void BindDesignatedInterests()
    {
        Map("DesignatedInterestsFacts.chapterThree", "landUse.chapterThreeInterestLand", "hectares");
        Map("DesignatedInterestsFacts.chapterFour", "landUse.chapterFourInterestLand", "hectares");
    }

    private void BindUniversitySpending()
    {
        Map("UniversitySpendingFacts.total", "researchAndDevelopment.universityResearchTotal", "million SEK");
        Map("UniversitySpendingFacts.operations", "researchAndDevelopment.universityResearchOperations", "million SEK");
        Map("UniversitySpendingFacts.investment", "researchAndDevelopment.universityResearchInvestment", "million SEK");
    }

    private void BindUniversityResearchTime()
    {
        Map("UniversityResearchTimeFacts.work", "researchAndDevelopment.academicResearchEquivalents", "full-time equivalents");
        Map("UniversityResearchTimeFacts.margin", "researchAndDevelopment.academicResearchMargin", "full-time equivalents");
    }

    private void BindHouseholdBreakdown()
    {
        Map("HouseholdBreakdownFacts.total", "housing.householdRegisterTotal", "households");
        Map("HouseholdBreakdownFacts.couples", "housing.coupleHouseholdsWithChildren", "households");
        Map("HouseholdBreakdownFacts.single", "housing.singleHouseholdsWithChildren", "households");
    }

    private void BindApartmentMeasurements()
    {
        Map("ApartmentMeasurementsFacts.dwellings", "housing.surveyedNewApartments", "dwellings");
        Map("ApartmentMeasurementsFacts.livingArea", "housing.surveyedApartmentLivingArea", "m² per dwelling");
    }

    private void BindNewCitizens()
    {
        Map("NewCitizensFacts.total", "migration.citizenshipAcquisitionsTotal", "persons");
        Map("NewCitizensFacts.women", "migration.citizenshipAcquisitionsWomen", "persons");
        Map("NewCitizensFacts.men", "migration.citizenshipAcquisitionsMen", "persons");
    }

    private void BindHeritageCoverage()
    {
        Map("HeritageCoverageFacts.sites", "culture.worldHeritageSites", "sites");
        Map("HeritageCoverageFacts.parts", "culture.worldHeritageParts", "parts");
    }

    private void BindRegionalArt()
    {
        Map("RegionalArtFacts.works", "culture.regionalArtWorks", "works");
        Map("RegionalArtFacts.prints", "culture.regionalArtPrints", "works");
        Map("RegionalArtFacts.paintings", "culture.regionalArtPaintings", "works");
    }

    private void BindCareLocations()
    {
        Map("CareLocationsFacts.hospitals", "health.listedRegionalHospitals", "listings");
        Map("CareLocationsFacts.centres", "health.listedRegionalCareCentres", "listings");
    }

    private void BindInnovationLocations()
    {
        Map("InnovationLocationsFacts.incubators", "business.listedIncubators", "listings");
        Map("InnovationLocationsFacts.parks", "business.listedScienceParks", "listings");
    }

    private void BindFlatConstruction()
    {
        Map("FlatConstructionFacts.total", "housing.multiDwellingFlats", "flats");
        Map("FlatConstructionFacts.cohort", "housing.flatsBuiltInExpansion", "flats");
        Map("FlatConstructionFacts.share", "housing.expansionCohortShare", "%");
    }

    private void BindSectorBalanceSummary()
    {
        Map("SectorBalanceSummaryFacts.transactions", "finance.domesticNetTransactions", "million SEK");
        Map("SectorBalanceSummaryFacts.position", "finance.domesticNetPosition", "million SEK");
    }

    private void BindPriceBaseAmounts()
    {
        Map("PriceBaseAmountsFacts.ordinary", "economy.ordinaryPriceBase", "SEK");
        Map("PriceBaseAmountsFacts.enhanced", "economy.enhancedPriceBase", "SEK");
    }

    private void BindInnovationPractice()
    {
        Map("InnovationPracticeFacts.organisations", "publicAdministration.systematicInnovators", "organisations");
        Map("InnovationPracticeFacts.workplaces", "publicAdministration.activeInnovationWorkplaces", "workplaces");
        Map("InnovationPracticeFacts.share", "publicAdministration.activeInnovationShare", "%");
        Map("InnovationPracticeFacts.margin", "publicAdministration.activeInnovationMargin", "percentage points");
    }

    private void BindVitalRates()
    {
        Map("VitalRatesFacts.births", "demography.birthsPerThousand", "births per 1,000 people");
        Map("VitalRatesFacts.deaths", "demography.deathsPerThousand", "deaths per 1,000 people");
    }

    private void BindInquiryDocuments()
    {
        Map("InquiryDocumentFacts.published", "publicAdministration.publishedInquiryDirectives", "documents");
        Map("InquiryDocumentFacts.supplementary", "publicAdministration.supplementaryInquiryDirectives", "documents");
    }

    private void BindMaritimeCredentials()
    {
        Map("MaritimeCredentialFacts.seafarers", "transport.validMerchantCertificates", "certificates");
        Map("MaritimeCredentialFacts.watercraft", "transport.issuedWatercraftPermits", "permits");
    }

    private void BindRestructuringDecisions()
    {
        Map("RestructuringDecisionFacts.women", "debtEnforcement.grantsForWomen", "decisions");
        Map("RestructuringDecisionFacts.men", "debtEnforcement.grantsForMen", "decisions");
    }

    private void BindAttachmentAllowances()
    {
        Map("AttachmentAllowanceFacts.single", "debtEnforcement.singleMonthlyAllowance", "SEK");
        Map("AttachmentAllowanceFacts.couple", "debtEnforcement.coupleMonthlyAllowance", "SEK");
    }

    private void BindSicknessAtWork()
    {
        Map("SicknessAtWorkFacts.population", "incomeSupport.sicknessReferencePopulation", "persons");
        Map("SicknessAtWorkFacts.rate", "incomeSupport.newSicknessSpellsPerThousand", "cases per 1,000 people");
        Map("SicknessAtWorkFacts.days", "incomeSupport.averageSicknessDays", "days");
    }

    private void BindParliamentarySurvey()
    {
        Map("ParliamentarySurveyFacts.turnout", "elections.surveyYoungVoters", "%");
        Map("ParliamentarySurveyFacts.margin", "elections.surveyYoungVoterMargin", "percentage points");
        Map("ParliamentarySurveyFacts.sample", "elections.surveyYoungVoterSample", "observations");
    }

    private void BindQuarterlySickness()
    {
        Map("QuarterlySicknessFacts.days", "work.fourthQuarterSickDays", "days per employee");
        Map("QuarterlySicknessFacts.cases", "work.fourthQuarterSickCases", "cases per employee");
    }

    private void BindIndustrialOrderBook()
    {
        Map("IndustrialOrderBookFacts.orders", "business.decemberIndustrialOrders", "index");
        Map("IndustrialOrderBookFacts.turnover", "business.decemberIndustrialTurnover", "index");
    }

    private void BindSummerLodging()
    {
        Map("SummerLodgingFacts.beds", "tourism.julyAvailableBeds", "beds");
        Map("SummerLodgingFacts.nights", "tourism.julyHistoricalGuestNights", "nights");
        Map("SummerLodgingFacts.occupancy", "tourism.julyBedOccupancy", "%");
    }

    private void BindSocialFundBudget()
    {
        Map("SocialFundBudgetFacts.inflows", "governmentAccounts.decemberSocialFundInflows", "million SEK");
        Map("SocialFundBudgetFacts.outflows", "governmentAccounts.decemberSocialFundOutflows", "million SEK");
        Map("SocialFundBudgetFacts.balance", "governmentAccounts.decemberSocialFundBalance", "million SEK");
    }

    private void BindRegistrationEvents()
    {
        Map("RegistrationEventFacts.scrapped", "transport.vehiclesScrapped", "vehicles");
        Map("RegistrationEventFacts.plateRights", "transport.personalisedPlateRights", "rights");
    }

    private void BindVehicleTaxDebt()
    {
        Map("VehicleTaxDebtFacts.cases", "debtEnforcement.vehicleTaxCases", "cases");
        Map("VehicleTaxDebtFacts.amount", "debtEnforcement.vehicleTaxAmount", "SEK");
    }

    private void BindPreferenceParticipation()
    {
        Map("PreferenceParticipationFacts.women", "publicOpinion.youngWomenWithPreference", "%");
        Map("PreferenceParticipationFacts.men", "publicOpinion.youngMenWithPreference", "%");
    }

    private void BindParliamentComposition()
    {
        Map("ParliamentCompositionFacts.women", "elections.womenInNewParliament", "%");
        Map("ParliamentCompositionFacts.men", "elections.menInNewParliament", "%");
    }

    private void BindSouthernPlainsEquipment()
    {
        Map("SouthernPlainsEquipmentFacts.tractors", "agriculture.southernPlainsTractors", "machines");
        Map("SouthernPlainsEquipmentFacts.harvesters", "agriculture.southernPlainsHarvesters", "machines");
    }

    private void BindHistoricalFarmOutput()
    {
        Map("HistoricalFarmOutputFacts.crops", "agriculture.cropOutputValue", "million SEK");
        Map("HistoricalFarmOutputFacts.livestock", "agriculture.animalOutputValue", "million SEK");
    }

    private void BindDataTransactions()
    {
        Map("DataTransactionFacts.buyers", "digital.bigDataBuyers", "%");
        Map("DataTransactionFacts.sellers", "digital.bigDataSellers", "%");
    }

    private void BindDecemberLoanRates()
    {
        Map("DecemberLoanRateFacts.households", "finance.householdDecemberRate", "%");
        Map("DecemberLoanRateFacts.companies", "finance.companyDecemberRate", "%");
    }

    private void BindFirstQuarterServices()
    {
        Map("FirstQuarterServiceFacts.exports", "commerce.firstQuarterServiceExports", "million SEK");
        Map("FirstQuarterServiceFacts.imports", "commerce.firstQuarterServiceImports", "million SEK");
        Map("FirstQuarterServiceFacts.balance", "commerce.firstQuarterServiceBalance", "million SEK");
    }

    private void BindUnusedCapacity()
    {
        Map("UnusedCapacityFacts.people", "work.underemployedPeopleTotal", "thousand persons");
        Map("UnusedCapacityFacts.hours", "work.underemployedWeeklyHours", "million hours");
    }

    private void BindOvertimeAtWork()
    {
        Map("OvertimeAtWorkFacts.compensated", "work.compensatedHours", "thousand hours");
        Map("OvertimeAtWorkFacts.uncompensated", "work.uncompensatedHours", "thousand hours");
    }

    private void BindFirstQuarterHiring()
    {
        Map("FirstQuarterHiringFacts.recruitment", "work.firstQuarterRecruitment", "%");
        Map("FirstQuarterHiringFacts.vacancies", "work.firstQuarterVacancies", "%");
    }

    private void BindProfessionalDegrees()
    {
        Map("ProfessionalDegreeFacts.medicine", "higherEducation.medicalDegrees", "degrees");
        Map("ProfessionalDegreeFacts.engineering", "higherEducation.engineeringDegrees", "degrees");
    }

    private void BindGraduateSurvey()
    {
        Map("GraduateSurveyFacts.graduates", "adultEducation.surveyedGraduatePopulation", "graduates");
        Map("GraduateSurveyFacts.employed", "adultEducation.employedGraduateShare", "%");
        Map("GraduateSurveyFacts.margin", "adultEducation.employedGraduateMargin", "percentage points");
    }

    private void BindEmploymentConditions()
    {
        Map("EmploymentConditionFacts.permanent", "work.permanentWorkShare", "%");
        Map("EmploymentConditionFacts.temporary", "work.temporaryWorkShare", "%");
    }

    private void BindWeeklyFoodSpending()
    {
        Map("WeeklyFoodSpendingFacts.currentPrices", "householdEconomy.firstWeekFoodCurrent", "million SEK");
        Map("WeeklyFoodSpendingFacts.constantPrices", "householdEconomy.firstWeekFoodConstant", "million SEK");
    }

    private void BindIncomeTotals()
    {
        Map("HouseholdIncomeTotalFacts.wages", "householdEconomy.aggregateWageIncome", "million SEK");
        Map("HouseholdIncomeTotalFacts.disposable", "householdEconomy.aggregateDisposableIncome", "million SEK");
    }

    private void BindBirthplaceTotals()
    {
        Map("BirthplaceTotalFacts.sweden", "demography.bornInSwedenResidents", "persons");
        Map("BirthplaceTotalFacts.otherNordic", "demography.otherNordicResidents", "persons");
    }

    private void BindDecemberJobs()
    {
        Map("DecemberJobFacts.jobs", "work.activeDecemberJobs", "jobs");
        Map("DecemberJobFacts.growth", "work.decemberJobGrowth", "%");
    }

    private void BindIndustrySalaries()
    {
        Map("IndustrySalaryFacts.women", "work.industryPayWomen", "SEK/month");
        Map("IndustrySalaryFacts.men", "work.industryPayMen", "SEK/month");
    }

    private void BindDecemberCredit()
    {
        Map("DecemberCreditFacts.householdGrowth", "finance.decemberHouseholdLending", "%");
        Map("DecemberCreditFacts.businessGrowth", "finance.decemberBusinessLending", "%");
        Map("DecemberCreditFacts.mortgageRate", "finance.decemberMortgageRate", "%");
    }

    private void BindDecemberPortfolios()
    {
        Map("DecemberPortfolioFacts.owners", "finance.decemberShareOwners", "owners");
        Map("DecemberPortfolioFacts.meanValue", "finance.decemberPortfolioMean", "SEK");
    }

    private void BindHousingCostPressure()
    {
        Map("HousingCostPressureFacts.share", "housing.highHousingCostShare", "%");
        Map("HousingCostPressureFacts.margin", "housing.highHousingCostMargin", "percentage points");
    }

    private void BindFolkSchoolTransitions()
    {
        Map("FolkSchoolTransitionFacts.qualified", "adultEducation.folkSchoolQualified", "participants");
        Map("FolkSchoolTransitionFacts.established", "adultEducation.folkSchoolEstablished", "%");
        Map("FolkSchoolTransitionFacts.higherEducation", "adultEducation.folkSchoolFurtherStudy", "%");
    }

    private void BindTechnologyPurchases()
    {
        Map("TechnologyPurchaseFacts.services", "digital.enterpriseServicePurchases", "million SEK");
        Map("TechnologyPurchaseFacts.equipmentAndSoftware", "digital.enterpriseEquipmentCosts", "million SEK");
    }

    private void BindCompensationBySex()
    {
        Map("CompensationSexFacts.women", "incomeSupport.womenReceivingCompensation", "persons");
        Map("CompensationSexFacts.men", "incomeSupport.menReceivingCompensation", "persons");
    }

    private void BindWeightPrevalence()
    {
        Map("WeightPrevalenceFacts.overweightOrObese", "healthEquity.overweightOrObeseShare", "%");
        Map("WeightPrevalenceFacts.obesity", "healthEquity.obesitySurveyShare", "%");
    }

    private void BindDentalAntibioticYear()
    {
        Map("DentalAntibioticYearFacts.total", "medicineSupply.dentalYearPrescriptions", "prescriptions per 1,000 residents");
        Map("DentalAntibioticYearFacts.penicillin", "medicineSupply.dentalYearPenicillin", "prescriptions per 1,000 residents");
    }

    private void BindDecemberAntibiotics()
    {
        Map("DecemberAntibioticFacts.prescriptions", "health.decemberPrescriptionRate", "prescriptions per 1,000 residents");
        Map("DecemberAntibioticFacts.childPenicillin", "health.decemberChildPenicillin", "%");
    }

    private void BindNewPassengerCars()
    {
        Map("NewPassengerCarFacts.registrations", "transport.newCarRegistrations", "cars");
        Map("NewPassengerCarFacts.electric", "transport.newElectricCars", "cars");
        Map("NewPassengerCarFacts.meanEmissions", "transport.newCarMeanEmissions", "g CO₂/km");
    }

    private void BindDailyMeanThresholds()
    {
        Map("DailyMeanThresholdFacts.kiruna", "weather.kirunaColdMeanDays", "days");
        Map("DailyMeanThresholdFacts.gothenburg", "weather.gothenburgColdMeanDays", "days");
        Map("DailyMeanThresholdFacts.lund", "weather.lundColdMeanDays", "days");
    }

    private void BindDecemberAwardRates()
    {
        Map("DecemberAwardRateFacts.women", "incomeSupport.decemberAwardRateWomen", "per 1,000 insured");
        Map("DecemberAwardRateFacts.men", "incomeSupport.decemberAwardRateMen", "per 1,000 insured");
    }

    private void BindDecemberParentalBenefit()
    {
        Map("DecemberParentalBenefitFacts.recipients", "familySupport.decemberParentalRecipients", "persons");
        Map("DecemberParentalBenefitFacts.days", "familySupport.decemberParentalDays", "days");
    }

    private void BindShorelinePressure()
    {
        Map("ShorelinePressureFacts.buildings", "landUse.newShoreBuildingCount", "buildings");
        Map("ShorelinePressureFacts.developed", "landUse.builtShorelineLength", "km");
        Map("ShorelinePressureFacts.newDevelopment", "landUse.newShorelineLength", "km");
    }

    private void BindApartmentChanges()
    {
        Map("ApartmentChangeFacts.converted", "housing.convertedPremisesNet", "dwellings");
        Map("ApartmentChangeFacts.demolishedRentals", "housing.demolishedRentalCount", "dwellings");
    }

    private void BindNewApartmentPrices()
    {
        Map("NewApartmentPriceFacts.perDwelling", "housing.apartmentGrossPerDwelling", "SEK/dwelling");
        Map("NewApartmentPriceFacts.perSquareMetre", "housing.apartmentGrossPerArea", "SEK/m²");
    }

    private void BindResidentsByHousing()
    {
        Map("ResidentTenureFacts.renting", "housing.rentalResidents", "persons");
        Map("ResidentTenureFacts.tenantOwned", "housing.cooperativeResidents", "persons");
    }

    private void BindDecemberIndustry()
    {
        Map("DecemberIndustryFacts.unadjusted", "business.decemberIndustryUnadjusted", "index (2021 = 100)");
        Map("DecemberIndustryFacts.adjusted", "business.decemberIndustryAdjusted", "index (2021 = 100)");
    }

    private void BindProducerPriceBenchmarks()
    {
        Map("ProducerPriceBenchmarkFacts.goods", "economy.decemberGoodsPrices", "index (2020 = 100)");
        Map("ProducerPriceBenchmarkFacts.services", "economy.fourthQuarterServicePrices", "index (2020 = 100)");
    }

    private void BindDecemberGoodsTrade()
    {
        Map("DecemberGoodsTradeFacts.imports", "economy.decemberGoodsImports", "thousand SEK");
        Map("DecemberGoodsTradeFacts.exports", "economy.decemberGoodsExports", "thousand SEK");
    }

    private void BindDecemberBusinessCredit()
    {
        Map("DecemberBusinessCreditFacts.outstanding", "finance.decemberCorporateBalance", "million SEK");
        Map("DecemberBusinessCreditFacts.borrowers", "finance.decemberCorporateBorrowers", "enterprises");
        Map("DecemberBusinessCreditFacts.medianRate", "finance.decemberFirmMedianRate", "%");
    }

    private void BindCentralEmployment()
    {
        Map("CentralEmploymentFacts.employees", "work.stateEmployeeCount", "persons");
        Map("CentralEmploymentFacts.fullTime", "work.stateFullTimeCount", "full-time equivalents");
    }

    private void BindStaffShortageEstimate()
    {
        Map("StaffShortageEstimateFacts.workers", "work.estimatedMissingWorkers", "persons");
        Map("StaffShortageEstimateFacts.margin", "work.missingWorkerUncertainty", "persons");
    }

    private void BindReceptionEmployment()
    {
        Map("ReceptionEmploymentFacts.people", "migration.fiveYearsAfterReception", "persons");
        Map("ReceptionEmploymentFacts.share", "migration.fiveYearReceptionShare", "%");
    }

    private void BindNewResidentOutcomes()
    {
        Map("NewResidentOutcomeFacts.arrivals", "migration.firstRegistrationCohort", "persons");
        Map("NewResidentOutcomeFacts.remaining", "migration.remainingAfterArrival", "persons");
        Map("NewResidentOutcomeFacts.employed", "migration.employedAfterArrival", "persons");
    }

    private void BindArtsCourseOutcomes()
    {
        Map("ArtsCourseOutcomeFacts.entrants", "artsEducation.artsProgrammeEntrants", "students");
        Map("ArtsCourseOutcomeFacts.completions", "artsEducation.artsProgrammeCompletions", "students");
    }

    private void BindDecemberDisabilityPayments()
    {
        Map("DecemberDisabilityPaymentsFacts.allowance", "incomeSupport.decemberDisabilityAllowanceRecipients", "persons");
        Map("DecemberDisabilityPaymentsFacts.additionalCosts", "incomeSupport.decemberAdultCostRecipients", "persons");
    }

    private void BindGrossSicknessBySex()
    {
        Map("GrossSicknessBySexFacts.women", "incomeSupport.grossSicknessDaysWomen", "gross days per insured person");
        Map("GrossSicknessBySexFacts.men", "incomeSupport.grossSicknessDaysMen", "gross days per insured person");
    }

    private void BindWinterReports()
    {
        Map("WinterReportFacts.influenza", "health.firstWeekInfluenza", "cases");
        Map("WinterReportFacts.rsv", "health.firstWeekRsv", "cases");
        Map("WinterReportFacts.covid", "health.firstWeekCovid", "cases");
    }

    private void BindChristmasFoodSpending()
    {
        Map("ChristmasFoodSpendingFacts.currentPrices", "householdEconomy.christmasFoodCurrent", "million SEK");
        Map("ChristmasFoodSpendingFacts.constantPrices", "householdEconomy.christmasFoodConstant", "million SEK");
    }

    private void BindTwoYearInequality()
    {
        Map("TwoYearInequalityFacts.includingGains", "householdEconomy.twoYearGiniWithGains", "coefficient");
        Map("TwoYearInequalityFacts.excludingGains", "householdEconomy.twoYearGiniWithoutGains", "coefficient");
    }

    private void BindRecreationLand()
    {
        Map("RecreationLandFacts.golf", "landUse.golfCourseHectares", "hectares");
        Map("RecreationLandFacts.winterSports", "landUse.winterSportsHectares", "hectares");
    }

    private void BindSatisfactionScores()
    {
        Map("SatisfactionScoresFacts.life", "health.meanLifeSatisfaction", "mean score");
        Map("SatisfactionScoresFacts.job", "health.meanJobSatisfaction", "mean score");
    }

    private void BindNationalPay()
    {
        Map("NationalPayFacts.women", "work.monthlyPayWomenAllEducation", "SEK/month");
        Map("NationalPayFacts.men", "work.monthlyPayMenAllEducation", "SEK/month");
    }

    private void BindParliamentaryTurnover()
    {
        Map("ParliamentaryTurnoverFacts.resigned", "elections.parliamentaryResignations", "persons");
        Map("ParliamentaryTurnoverFacts.completed", "elections.parliamentaryCompletions", "persons");
    }

    private void BindContractedWeek()
    {
        Map("ContractedWeekFacts.women", "work.agreedWeekWomen", "hours/week");
        Map("ContractedWeekFacts.men", "work.agreedWeekMen", "hours/week");
    }

    private void BindJoblessWeeks()
    {
        Map("JoblessWeeksFacts.domestic", "work.joblessWeeksDomestic", "weeks");
        Map("JoblessWeeksFacts.foreign", "work.joblessWeeksForeign", "weeks");
    }

    private void BindAnnualSunshine()
    {
        Map("AnnualSunshineFacts.stockholm", "weather.stockholmSunshineHours", "hours");
        Map("AnnualSunshineFacts.gothenburg", "weather.gothenburgSunshineHours", "hours");
        Map("AnnualSunshineFacts.lund", "weather.lundSunshineHours", "hours");
    }

    private void BindActivityPlanning()
    {
        Map("DailyActivityPlanningFacts.current", "disabilitySupport.currentDailyActivityPlan", "%");
        Map("DailyActivityPlanningFacts.participation", "disabilitySupport.dailyActivityPlanParticipation", "%");
        Map("DailyActivityPlanningFacts.goals", "disabilitySupport.dailyActivityPlanGoals", "%");
    }

    private void BindPurchasedCare()
    {
        Map("PurchasedCareFacts.familyCare", "governmentAccounts.purchasedFamilyCareShare", "%");
        Map("PurchasedCareFacts.childcare", "governmentAccounts.purchasedChildcareShare", "%");
    }

    private void BindDecemberPriceChanges()
    {
        Map("DecemberPriceChangesFacts.food", "economy.decemberFoodPriceChange", "%");
        Map("DecemberPriceChangesFacts.transport", "economy.decemberTransportPriceChange", "%");
    }

    private void BindHistoricalTradePrices()
    {
        Map("HistoricalTradePricesFacts.imports", "economy.importPricesBase1968", "index (1968 = 100)");
        Map("HistoricalTradePricesFacts.exports", "economy.exportPricesBase1968", "index (1968 = 100)");
    }

    private void BindProducerInvestment()
    {
        Map("ProducerInvestmentFacts.goods", "economy.goodsProducerInvestment", "million SEK");
        Map("ProducerInvestmentFacts.services", "economy.serviceProducerInvestment", "million SEK");
    }

    private void BindHouseReassessment()
    {
        Map("HouseReassessmentFacts.before", "housing.houseAssessmentBeforeRevision", "million SEK");
        Map("HouseReassessmentFacts.after", "housing.houseAssessmentAfterRevision", "million SEK");
    }

    private void BindSelfSufficiency()
    {
        Map("EconomicSelfSufficiencyFacts.qualifying", "householdEconomy.selfSufficientResidents", "persons");
        Map("EconomicSelfSufficiencyFacts.share", "householdEconomy.selfSufficientResidentShare", "%");
    }

    private void BindGraduateTransitions()
    {
        Map("GraduateTransitionsFacts.oneYear", "education.higherEducationWithinOneYear", "%");
        Map("GraduateTransitionsFacts.threeYears", "education.higherEducationWithinThreeYears", "%");
    }

    private void BindPopulationAndArea()
    {
        Map("PopulationAndAreaFacts.residents", "demography.populationForDensity", "persons");
        Map("PopulationAndAreaFacts.area", "demography.landAreaForDensity", "km²");
        Map("PopulationAndAreaFacts.density", "demography.residentsPerSquareKilometre", "persons per km²");
    }

    private void BindAsylumByHalf()
    {
        Map("HalfYearAsylumFacts.firstHalf", "migration.firstHalfAsylumApplicants", "persons");
        Map("HalfYearAsylumFacts.secondHalf", "migration.secondHalfAsylumApplicants", "persons");
    }

    private void BindSpringDischarge()
    {
        Map("SpringDischargeFacts.niemisel", "water.mayFlowNiemisel", "m³/s");
        Map("SpringDischargeFacts.morrum", "water.mayFlowMorrum", "m³/s");
        Map("SpringDischargeFacts.kukkola", "water.mayFlowKukkola", "m³/s");
    }

    private void BindWaterMonitoringNetwork()
    {
        Map("WaterMonitoringNetworkFacts.groundwater", "environment.registeredGroundwaterSites", "sites");
        Map("WaterMonitoringNetworkFacts.marine", "environment.registeredMarineSites", "sites");
        Map("WaterMonitoringNetworkFacts.fish", "environment.registeredFishSurveySites", "sites");
        Map("WaterMonitoringNetworkFacts.inland", "environment.registeredInlandWaterSites", "sites");
    }

    private void BindLibraryUncertainty()
    {
        Map("LibraryUncertaintyFacts.print", "publicOpinion.printCollectionUncertainty", "percentage points");
        Map("LibraryUncertaintyFacts.digital", "publicOpinion.digitalCollectionUncertainty", "percentage points");
    }

    private void BindRecruitmentResults()
    {
        Map("RecruitmentResultsFacts.met", "work.thirdQuarterHiringMet", "%");
        Map("RecruitmentResultsFacts.missed", "work.thirdQuarterHiringMissed", "%");
    }

    private void BindOpeningsByAvailability()
    {
        Map("OpeningsByAvailabilityFacts.total", "work.fourthQuarterOpenings", "jobs");
        Map("OpeningsByAvailabilityFacts.immediate", "work.fourthQuarterImmediateOpenings", "jobs");
    }

    private void BindResearchWorkBySex()
    {
        Map("ResearchWorkBySexFacts.women", "researchAndDevelopment.universityResearchWorkWomen", "full-time equivalents");
        Map("ResearchWorkBySexFacts.men", "researchAndDevelopment.universityResearchWorkMen", "full-time equivalents");
    }

    private void BindPublicResearchOrders()
    {
        Map("PublicResearchOrdersFacts.health", "researchAndDevelopment.externalResearchHealth", "million SEK");
        Map("PublicResearchOrdersFacts.environment", "researchAndDevelopment.externalResearchEnvironment", "million SEK");
        Map("PublicResearchOrdersFacts.energy", "researchAndDevelopment.externalResearchEnergy", "million SEK");
    }

    private void BindHistoricalResearchByPerformer()
    {
        Map("HistoricalResearchByPerformerFacts.business", "researchAndDevelopment.historicalBusinessResearchSpending", "million SEK");
        Map("HistoricalResearchByPerformerFacts.universities", "researchAndDevelopment.historicalAcademicResearchSpending", "million SEK");
    }

    private void BindApartmentOperatingCosts()
    {
        Map("ApartmentOperatingCostsFacts.cooperatives", "housing.cooperativeOperatingCosts", "SEK per m²");
        Map("ApartmentOperatingCostsFacts.privateOwners", "housing.privateApartmentOperatingCosts", "SEK per m²");
    }

    private void BindProductivityContributions()
    {
        Map("ProductivityContributionsFacts.output", "economy.productivityInGrossOutput", "percentage points");
        Map("ProductivityContributionsFacts.valueAdded", "economy.productivityInValueAdded", "percentage points");
    }

    private void BindIndustryWorkVolume()
    {
        Map("IndustryWorkVolumeFacts.women", "work.historicalWeeklyHoursWomen", "10,000 hours");
        Map("IndustryWorkVolumeFacts.men", "work.historicalWeeklyHoursMen", "10,000 hours");
    }

    private void BindRegionalAssignments()
    {
        Map("RegionalAssignmentsFacts.assembly", "elections.regionalAssemblyAssignments", "positions");
        Map("RegionalAssignmentsFacts.executive", "elections.regionalExecutiveAssignments", "positions");
    }

    private void BindYoungMemberTerms()
    {
        Map("YoungMemberTermFacts.completed", "elections.youngMembersCompletingTerm", "persons");
        Map("YoungMemberTermFacts.resigned", "elections.youngMembersResigning", "persons");
    }

    private void BindJulyTemperatures()
    {
        Map("JulyTemperatureFacts.lund", "weather.julyMeanLund", "°C");
        Map("JulyTemperatureFacts.gallivare", "weather.julyMeanGallivare", "°C");
        Map("JulyTemperatureFacts.lulea", "weather.julyMeanLulea", "°C");
    }

    private void BindFoodServiceEntries()
    {
        Map("FoodServiceEntryFacts.restaurants", "business.registeredRestaurantEntries", "entries");
        Map("FoodServiceEntryFacts.cafes", "business.registeredCafeEntries", "entries");
        Map("FoodServiceEntryFacts.publicOnly", "business.publicAlcoholServiceEntries", "entries");
    }

    private void BindEvictionActivity()
    {
        Map("EvictionActivityFacts.applications", "housing.stockholmEvictionApplications", "applications");
        Map("EvictionActivityFacts.completed", "housing.stockholmCompletedEvictions", "evictions");
        Map("EvictionActivityFacts.atRisk", "housing.stockholmEvictionRisk", "persons");
    }

    private void BindDecemberInjuryRecipients()
    {
        Map("DecemberInjuryRecipientFacts.total", "incomeSupport.injuryRecipientsDecember", "persons");
        Map("DecemberInjuryRecipientFacts.women", "incomeSupport.womenInjuryRecipientsDecember", "persons");
        Map("DecemberInjuryRecipientFacts.men", "incomeSupport.menInjuryRecipientsDecember", "persons");
    }

    private void BindCourseEntrants()
    {
        Map("CourseEntrantFacts.itSecurity", "adultEducation.securityCourseStarts", "persons");
        Map("CourseEntrantFacts.marketing", "adultEducation.marketingCourseStarts", "persons");
    }

    private void BindDrivingInstructorOutcomes()
    {
        Map("DrivingInstructorOutcomeFacts.graduates", "adultEducation.drivingInstructorGraduates", "persons");
        Map("DrivingInstructorOutcomeFacts.working", "adultEducation.drivingInstructorsWorking", "persons");
        Map("DrivingInstructorOutcomeFacts.income", "adultEducation.drivingInstructorGraduateIncome", "SEK");
    }

    private void BindSchoolSupport()
    {
        Map("SchoolSupportFacts.women", "education.womenRatingPupilHealthAccess", "%");
        Map("SchoolSupportFacts.men", "education.menRatingPupilHealthAccess", "%");
    }

    private void BindTrainingSchedule()
    {
        Map("TrainingScheduleFacts.women", "adultEducation.womenTrainingDuringWork", "%");
        Map("TrainingScheduleFacts.men", "adultEducation.menTrainingDuringWork", "%");
    }

    private void BindPayByQualification()
    {
        Map("PayByQualificationFacts.upperSecondary", "work.upperSecondaryMedianPay", "SEK");
        Map("PayByQualificationFacts.doctoral", "work.doctoralMedianPay", "SEK");
    }

    private void BindTaxCapacity()
    {
        Map("TaxCapacityFacts.total", "taxation.nationalTaxBase", "SEK");
        Map("TaxCapacityFacts.perResident", "taxation.taxCapacityPerResident", "SEK per resident");
    }

    private void BindRentRevision()
    {
        Map("RentRevisionFacts.monthly", "housing.revisedMonthlyRent", "SEK");
        Map("RentRevisionFacts.margin", "housing.revisedRentMargin", "SEK");
    }

    private void BindHouseholdPurchases()
    {
        Map("HouseholdPurchaseFacts.food", "householdEconomy.historicFoodSpending", "million SEK");
        Map("HouseholdPurchaseFacts.cars", "householdEconomy.historicCarSpending", "million SEK");
    }

    private void BindHousingInvestment()
    {
        Map("HousingInvestmentFacts.current", "economy.firstQuarterHousingInvestment", "million SEK");
        Map("HousingInvestmentFacts.constant", "economy.realFirstQuarterHousingInvestment", "million SEK");
    }

    private void BindHistoricExpenditure()
    {
        Map("HistoricExpenditureFacts.total", "economy.historicRealOutput", "million SEK");
        Map("HistoricExpenditureFacts.perPerson", "economy.historicRealOutputPerPerson", "thousand SEK per person");
    }

    private void BindStudentUnemployment()
    {
        Map("StudentUnemploymentFacts.total", "work.fourthQuarterUnemployed", "thousand persons");
        Map("StudentUnemploymentFacts.students", "work.fourthQuarterUnemployedStudents", "thousand persons");
    }

    private void BindAvailableWorkers()
    {
        Map("AvailableWorkerFacts.women", "work.availableWomenOutsideWorkforce", "thousand persons");
        Map("AvailableWorkerFacts.men", "work.availableMenOutsideWorkforce", "thousand persons");
    }

    private void BindWeeklyAbsence()
    {
        Map("WeeklyAbsenceFacts.wholeWeek", "work.wholeWeekIllness", "thousand persons");
        Map("WeeklyAbsenceFacts.hours", "work.weeklyIllnessHours", "thousand hours");
    }

    private void BindRefundSeizures()
    {
        Map("RefundSeizureFacts.decisions", "debtEnforcement.aprilRefundDecisions", "decisions");
        Map("RefundSeizureFacts.amount", "debtEnforcement.aprilRefundAmount", "SEK");
    }

    private void BindLocalFleet()
    {
        Map("LocalVehicleFacts.electric", "transport.umeaBatteryCars", "vehicles");
        Map("LocalVehicleFacts.petrol", "transport.umeaPetrolCars", "vehicles");
    }

    private void BindLocalDwellingStock()
    {
        Map("LocalDwellingFacts.rental", "housing.umeaRentalStock", "dwellings");
        Map("LocalDwellingFacts.cooperative", "housing.umeaCooperativeStock", "dwellings");
    }

    private void BindBuildingPermits()
    {
        Map("BuildingPermitFacts.registered", "housing.umeaPermitRegistrations", "cases");
        Map("BuildingPermitFacts.medianDays", "housing.umeaPermitDays", "days");
        Map("BuildingPermitFacts.sample", "housing.umeaPermitSample", "cases");
    }

    private void BindDairyAndEggs()
    {
        Map("DairyAndEggFacts.milk", "agriculture.milkWeighedAtDairies", "thousand tonnes");
        Map("DairyAndEggFacts.eggs", "agriculture.estimatedEggOutput", "tonnes");
        Map("DairyAndEggFacts.wholesale", "agriculture.wholesaleEggReceipts", "tonnes");
    }

    private void BindHistoricalOutput()
    {
        Map("HistoricalOutputFacts.currentPrices", "economy.historicalMarketOutput", "million SEK");
        Map("HistoricalOutputFacts.volume", "economy.historicalOutputVolume", "index (2005 = 100)");
        Map("HistoricalOutputFacts.growth", "economy.historicalOutputGrowth", "%");
    }

    private void BindResearchResources()
    {
        Map("ResearchResourceFacts.staff", "researchAndDevelopment.historicalResearchStaffCount", "persons");
        Map("ResearchResourceFacts.equivalents", "researchAndDevelopment.universityResearchYears", "full-time equivalents");
    }

    private void BindMayResponses()
    {
        Map("MayResponseFacts.preference", "publicOpinion.mayPreferenceShare", "%");
        Map("MayResponseFacts.unreachable", "publicOpinion.mayUnreachableShare", "%");
    }

    private void BindStatePay()
    {
        Map("StateMonthlyPayFacts.salary", "work.januaryGovernmentSalary", "SEK");
        Map("StateMonthlyPayFacts.employed", "work.januaryGovernmentEmployment", "persons");
    }

    private void BindHistoricalPaySpread()
    {
        Map("HistoricalPaySpreadFacts.median", "work.occupationMedianHistory", "SEK");
        Map("HistoricalPaySpreadFacts.upper", "work.occupationUpperHistory", "SEK");
    }

    private void BindContractMembership()
    {
        Map("ContractMembershipFacts.permanent", "work.permanentWithoutUnion", "%");
        Map("ContractMembershipFacts.temporary", "work.temporaryWithoutUnion", "%");
    }

    private void BindExtraWork()
    {
        Map("ExtraWorkFacts.paid", "work.paidMainJobHours", "thousand hours");
        Map("ExtraWorkFacts.unpaid", "work.unpaidMainJobHours", "thousand hours");
    }

    private void BindAbsenceProfile()
    {
        Map("MainJobAbsenceFacts.absent", "work.mainJobAbsentees", "thousand persons");
        Map("MainJobAbsenceFacts.hours", "work.mainJobHoursMissed", "thousand hours");
    }

    private void BindYouthExperience()
    {
        Map("YouthExperienceFacts.previous", "work.youthWithExperience", "thousand persons");
        Map("YouthExperienceFacts.never", "work.youthWithoutExperience", "thousand persons");
    }

    private void BindReportedPayroll()
    {
        Map("ReportedPayrollFacts.pay", "taxation.centralGovernmentWageBill", "billion SEK");
        Map("ReportedPayrollFacts.withheld", "taxation.centralGovernmentWithheld", "billion SEK");
    }

    private void BindGradeNineSupport()
    {
        Map("GradeNineSupportFacts.swedish", "education.gradeNineSecondLanguage", "pupils");
        Map("GradeNineSupportFacts.motherTongue", "education.gradeNineMotherTongue", "pupils");
        Map("GradeNineSupportFacts.support", "education.gradeNineLearningSupport", "pupils");
    }

    private void BindStaffCourseTiming()
    {
        Map("StaffCourseTimingFacts.atWork", "work.privateSectorAtWorkTraining", "thousand persons");
        Map("StaffCourseTimingFacts.leisure", "work.privateSectorLeisureTraining", "thousand persons");
    }

    private void BindLongCourseFollowUp()
    {
        Map("LongCourseFollowUpFacts.satisfied", "adultEducation.longCourseTopRating", "%");
        Map("LongCourseFollowUpFacts.match", "adultEducation.longCourseMatchShare", "%");
    }

    private void BindAdultStudyMotives()
    {
        Map("AdultStudyMotiveFacts.extraCourses", "adultEducation.adultExtraCourseShare", "%");
        Map("AdultStudyMotiveFacts.qualification", "adultEducation.adultQualificationShare", "%");
    }

    private void BindGraduateJobFit()
    {
        Map("GraduateJobFitFacts.domestic", "work.domesticGraduateJobFit", "%");
        Map("GraduateJobFitFacts.abroad", "work.foreignGraduateJobFit", "%");
    }

    private void BindStudentPressures()
    {
        Map("StudentPressureFacts.financial", "higherEducation.financialStudyPressure", "%");
        Map("StudentPressureFacts.social", "higherEducation.socialStudyPressure", "%");
    }

    private void BindCourseCredits()
    {
        Map("CourseCreditFacts.distance", "higherEducation.distanceCompletionShare", "%");
        Map("CourseCreditFacts.campus", "higherEducation.campusCompletionShare", "%");
    }

    private void BindMotalaLevels()
    {
        Map("MotalaLevelFacts.mean", "water.motalaMeanLevel", "cm");
        Map("MotalaLevelFacts.low", "water.motalaLowLevel", "cm");
        Map("MotalaLevelFacts.high", "water.motalaHighLevel", "cm");
    }

    private void BindWinterContracts()
    {
        Map("WinterContractFacts.variable", "energy.januaryVariableContract", "öre/kWh");
        Map("WinterContractFacts.fixed", "energy.januaryFixedContract", "öre/kWh");
    }

    private void BindFirstYearLeave()
    {
        Map("FirstYearLeaveFacts.women", "familySupport.firstBirthdayWomen", "days per child");
        Map("FirstYearLeaveFacts.men", "familySupport.firstBirthdayMen", "days per child");
        Map("FirstYearLeaveFacts.total", "familySupport.firstBirthdayDays", "days per child");
    }

    private void BindNordicTravel()
    {
        Map("NordicTravelFacts.norway", "taxation.norwayTravelRate", "SEK per day");
        Map("NordicTravelFacts.denmark", "taxation.denmarkTravelRate", "SEK per day");
    }

    private void BindCountySickness()
    {
        Map("CountySicknessFacts.days", "incomeSupport.stockholmSicknessDays", "days");
        Map("CountySicknessFacts.share", "incomeSupport.stockholmSicknessShare", "%");
    }

    private void BindCountyMobility()
    {
        Map("CountyMobilityFacts.domestic", "demography.stockholmDomesticNet", "%");
        Map("CountyMobilityFacts.international", "demography.stockholmInternationalNet", "%");
    }

    private void BindCountyEligibility()
    {
        Map("CountyEligibilityFacts.secondary", "education.stockholmSecondaryEligibility", "%");
        Map("CountyEligibilityFacts.higher", "education.stockholmHigherEligibility", "%");
    }

    private void BindCountyLifeAtBirth()
    {
        Map("CountyLifeAtBirthFacts.women", "lifeExpectancy.stockholmFemaleLifeExpectancy", "years");
        Map("CountyLifeAtBirthFacts.men", "lifeExpectancy.stockholmMaleLifeExpectancy", "years");
    }

    private void BindCountyCommuting()
    {
        Map("CountyCommutingFacts.inward", "work.stockholmCommutersIn", "persons");
        Map("CountyCommutingFacts.outward", "work.stockholmCommutersOut", "persons");
    }

    private void BindCountyAssociations()
    {
        Map("CountyAssociationFacts.organisations", "civilSociety.stockholmCivicOrganisations", "organisations");
        Map("CountyAssociationFacts.employed", "civilSociety.stockholmCivicEmployees", "persons");
    }

    private void BindFarmLandValues()
    {
        Map("FarmLandValueFacts.arable", "propertyMarket.skaneArableValue", "SEK per hectare");
        Map("FarmLandValueFacts.pasture", "propertyMarket.skanePastureValue", "SEK per hectare");
    }

    private void BindCropAreaHistory()
    {
        Map("CropAreaHistoryFacts.cereals", "agriculture.historicalCerealArea", "hectares");
        Map("CropAreaHistoryFacts.total", "agriculture.historicalArableArea", "hectares");
    }

    private void BindCountyTitles()
    {
        Map("CountyTitleFacts.registrations", "propertyMarket.stockholmGrantedTitles", "registrations");
        Map("CountyTitleFacts.price", "propertyMarket.stockholmTitlePrice", "thousand SEK");
    }

    private void BindCountyCoasts()
    {
        Map("CountyCoastFacts.mainland", "landUse.stockholmMainlandCoast", "km");
        Map("CountyCoastFacts.islands", "landUse.stockholmIslandCoast", "km");
    }

    private void BindCountyBallots()
    {
        Map("CountyBallotFacts.early", "elections.stockholmEarlyBallots", "%");
        Map("CountyBallotFacts.pollingStation", "elections.stockholmStationBallots", "%");
    }

    private void BindIncomeByResidence()
    {
        Map("ResidenceIncomeFacts.domestic", "householdEconomy.residentIncomeDomestic", "thousand SEK");
        Map("ResidenceIncomeFacts.foreign", "householdEconomy.residentIncomeForeign", "thousand SEK");
    }

    private void BindHistoricalEarnings()
    {
        Map("HistoricalEarningsFacts.mean", "work.historicalEarnedIncome", "thousand SEK");
        Map("HistoricalEarningsFacts.margin", "work.historicalEarnedMargin", "thousand SEK");
    }

    private void BindEnterpriseScale()
    {
        Map("EnterpriseScaleFacts.enterprises", "business.smallEnterpriseCount", "enterprises");
        Map("EnterpriseScaleFacts.employees", "business.smallEnterpriseEmployees", "employees");
    }

    private void BindBusinessVacancyCounts()
    {
        Map("BusinessVacancyCountFacts.openings", "work.businessFirstQuarterOpenings", "jobs");
        Map("BusinessVacancyCountFacts.vacancies", "work.businessFirstQuarterVacancies", "jobs");
    }

    private void BindUniversityHours()
    {
        Map("UniversityHourFacts.hours", "higherEducation.weeklyAcademicHours", "hours");
        Map("UniversityHourFacts.margin", "higherEducation.weeklyAcademicMargin", "hours");
    }

    private void BindNoticeProcessing()
    {
        Map("NoticeProcessingFacts.funds", "incomeSupport.fundNoticeMedian", "days");
        Map("NoticeProcessingFacts.review", "incomeSupport.reviewNoticeMedian", "days");
    }

    private void BindHousingTransfers()
    {
        Map("HousingTransferFacts.total", "housing.publicHousingValueTransferred", "thousand SEK");
        Map("HousingTransferFacts.disallowed", "housing.disallowedHousingTransfers", "thousand SEK");
        Map("HousingTransferFacts.exempt", "housing.exemptHousingTransfers", "thousand SEK");
    }

    private void BindTaxBaseComparison()
    {
        Map("TaxBaseComparisonFacts.forecast", "taxation.thirdTaxForecast", "SEK");
        Map("TaxBaseComparisonFacts.assessed", "taxation.nationalTaxOutcome", "SEK");
    }

    private void BindLocalityGreenAccess()
    {
        Map("LocalityGreenAccessFacts.uppsala", "landUse.uppsalaGreenAccess", "%");
        Map("LocalityGreenAccessFacts.lund", "landUse.lundGreenAccess", "%");
    }

    private void BindUrbanProtection()
    {
        Map("UrbanProtectionFacts.area", "nature.uppsalaProtectedLand", "hectares");
        Map("UrbanProtectionFacts.share", "nature.uppsalaProtectedShare", "%");
    }

    private void BindUppsalaFloorAreas()
    {
        Map("UrbanFloorSpaceFacts.housing", "landUse.uppsalaResidentialFloor", "thousand m²");
        Map("UrbanFloorSpaceFacts.premises", "landUse.uppsalaPremisesFloor", "thousand m²");
    }

    private void BindCompareLocalityDensity()
    {
        Map("LocalityDensityFacts.uppsala", "landUse.uppsalaLocalityDensity", "persons per km²");
        Map("LocalityDensityFacts.lund", "landUse.lundLocalityDensity", "persons per km²");
    }

    private void BindUrbanAgeGroups()
    {
        Map("UrbanAgeGroupFacts.young", "demography.uppsalaYoungResidents", "persons");
        Map("UrbanAgeGroupFacts.workingAge", "demography.uppsalaWorkingAgeResidents", "persons");
        Map("UrbanAgeGroupFacts.older", "demography.uppsalaOlderResidents", "persons");
    }

    private void BindUrbanWorkplaces()
    {
        Map("UrbanWorkplaceFacts.workers", "work.uppsalaLocalWorkers", "persons");
        Map("UrbanWorkplaceFacts.residents", "work.uppsalaLocalResidents", "persons");
    }

    private void BindRetailDistricts()
    {
        Map("RetailDistrictFacts.workplaces", "commerce.uppsalaRetailWorkplaces", "workplaces");
        Map("RetailDistrictFacts.employees", "commerce.uppsalaRetailEmployees", "employees");
    }

    private void BindEnterpriseAssets()
    {
        Map("EnterpriseAssetFacts.assets", "business.coveredEnterpriseAssets", "million SEK");
        Map("EnterpriseAssetFacts.equity", "business.coveredEnterpriseEquity", "million SEK");
    }

    private void BindEnterpriseProduction()
    {
        Map("EnterpriseProductionFacts.output", "business.coveredEnterpriseOutput", "million SEK");
        Map("EnterpriseProductionFacts.valueAdded", "business.coveredEnterpriseValueAdded", "million SEK");
    }

    private void BindCountyEndUse()
    {
        Map("CountyEndUseFacts.electricity", "energy.skaneElectricEndUse", "MWh");
        Map("CountyEndUseFacts.heat", "energy.skaneHeatEndUse", "MWh");
    }

    private void BindCountyActivity()
    {
        Map("CountyActivityFacts.studying", "work.skaneYoungStudying", "%");
        Map("CountyActivityFacts.neither", "work.skaneYoungNeither", "%");
    }

    private void BindIncomeThresholds()
    {
        Map("IncomeThresholdFacts.lower", "householdEconomy.lowerIncomeQuartile", "thousand SEK");
        Map("IncomeThresholdFacts.median", "householdEconomy.medianIncomeCutoff", "thousand SEK");
        Map("IncomeThresholdFacts.upper", "householdEconomy.upperIncomeQuartile", "thousand SEK");
    }

    private void BindLaterLife()
    {
        Map("LaterLifeFacts.women", "lifeExpectancy.skaneWomenRemainingYears", "years");
        Map("LaterLifeFacts.men", "lifeExpectancy.skaneMenRemainingYears", "years");
    }

    private void BindAssistedJourneys()
    {
        Map("AssistedJourneyFacts.local", "transport.localSpecialTrips", "journeys");
        Map("AssistedJourneyFacts.national", "transport.nationalSpecialTrips", "journeys");
    }

    private void BindResearchWorkforce()
    {
        Map("ResearchWorkforceFacts.people", "researchAndDevelopment.westernResearchStaff", "persons");
        Map("ResearchWorkforceFacts.equivalents", "researchAndDevelopment.westernResearchEffort", "full-time equivalents");
    }

    private void BindHousePurchases()
    {
        Map("HousePurchaseFacts.sales", "propertyMarket.westernHomeTransactions", "sales");
        Map("HousePurchaseFacts.price", "propertyMarket.westernHomePrice", "thousand SEK");
    }

    private void BindPayAcrossOccupations()
    {
        Map("PayAcrossOccupationsFacts.women", "work.occupationPayWomen", "SEK per month");
        Map("PayAcrossOccupationsFacts.men", "work.occupationPayMen", "SEK per month");
    }

    private void BindGraduateFirstYear()
    {
        Map("GraduateFirstYearFacts.working", "higherEducation.graduatesWorkingOnly", "persons");
        Map("GraduateFirstYearFacts.studying", "higherEducation.graduatesStudyingOnly", "persons");
    }

    private void BindCouncilPreferenceVotes()
    {
        Map("CouncilPreferenceVoteFacts.regional", "elections.regionalPersonalVotes", "votes");
        Map("CouncilPreferenceVoteFacts.municipal", "elections.municipalPersonalVotes", "votes");
    }

    private void BindReserveCapacity()
    {
        Map("ReserveCapacityFacts.hours", "energy.downwardReserveHours", "hours");
        Map("ReserveCapacityFacts.price", "energy.downwardReservePrice", "EUR/MW");
        Map("ReserveCapacityFacts.capacity", "energy.meanDownwardReserve", "MW");
    }

    private void BindSicknessStarts()
    {
        Map("SicknessStartsFacts.women", "incomeSupport.decemberCasesWomen", "cases");
        Map("SicknessStartsFacts.men", "incomeSupport.decemberCasesMen", "cases");
    }

    private void BindHousingPayments()
    {
        Map("HousingPaymentsFacts.households", "incomeSupport.housingRecipientHouseholds", "households");
        Map("HousingPaymentsFacts.mean", "incomeSupport.meanHousingAllowance", "SEK");
        Map("HousingPaymentsFacts.paid", "incomeSupport.housingAllowancePaid", "thousand SEK");
    }

    private void BindTravelAllowances()
    {
        Map("DomesticTravelFacts.day", "taxation.domesticFullDay", "SEK");
        Map("DomesticTravelFacts.night", "taxation.domesticOvernight", "SEK");
    }

    private void BindConsumerPriceLevels()
    {
        Map("ConsumerPriceLevelFacts.headline", "economy.decemberConsumerLevel", "index (2020 = 100)");
        Map("ConsumerPriceLevelFacts.fixed", "economy.decemberFixedLevel", "index (2020 = 100)");
    }

    private void BindFoodPrices()
    {
        Map("FoodInflationFacts.annual", "economy.decemberFoodInflation", "%");
        Map("FoodInflationFacts.monthly", "economy.decemberFoodChange", "%");
    }

    private void BindCerealTrade()
    {
        Map("CerealTradeFacts.imports", "commerce.decemberCerealImports", "tonnes");
        Map("CerealTradeFacts.exports", "commerce.decemberCerealExports", "tonnes");
    }

    private void BindFinancialPositions()
    {
        Map("HistoricalFinancialPositionFacts.flows", "finance.domesticFinancialFlows", "million SEK");
        Map("HistoricalFinancialPositionFacts.stock", "finance.domesticFinancialPosition", "million SEK");
    }

    private void BindNationalSaving()
    {
        Map("NationalHouseholdSavingFacts.total", "economy.netHouseholdSaving", "million SEK");
        Map("NationalHouseholdSavingFacts.perPerson", "economy.netHouseholdSavingPerPerson", "thousand SEK");
    }

    private void BindRegionalGrowth()
    {
        Map("RegionalGrowthFacts.stockholm", "economy.stockholmOutputGrowth", "%");
        Map("RegionalGrowthFacts.skane", "economy.skaneOutputGrowth", "%");
    }

    private void BindCountyIncome()
    {
        Map("CountyIncomeFacts.stockholm", "householdEconomy.stockholmDisposableIncome", "thousand SEK");
        Map("CountyIncomeFacts.skane", "householdEconomy.skaneDisposableIncome", "thousand SEK");
    }

    private void BindTransportIndustryEmissions()
    {
        Map("TransportIndustryEmissionFacts.total", "environmentalEconomy.stockholmTransportIndustry", "kilotonnes CO₂e");
        Map("TransportIndustryEmissionFacts.transport", "environmentalEconomy.stockholmTransportActivity", "kilotonnes CO₂e");
    }

    private void BindHouseholdBudgets()
    {
        Map("HouseholdExpenditureFacts.single", "householdEconomy.singleAdultExpenses", "SEK");
        Map("HouseholdExpenditureFacts.family", "householdEconomy.twoChildCoupleExpenses", "SEK");
    }

    private void BindApartmentRents()
    {
        Map("AnnualRentFacts.dwelling", "housing.annualRentPerDwelling", "SEK/dwelling/year");
        Map("AnnualRentFacts.area", "housing.meanAnnualApartmentRentPerArea", "SEK/m²/year");
    }

    private void BindFirstMoves()
    {
        Map("FirstMoveFacts.science", "migration.firstArrivalsScience", "persons");
        Map("FirstMoveFacts.health", "migration.firstArrivalsHealth", "persons");
    }

    private void BindAfterUpperSecondary()
    {
        Map("UpperSecondaryDestinationFacts.vocational", "education.earlyVocationalStudy", "%");
        Map("UpperSecondaryDestinationFacts.folk", "education.earlyFolkStudy", "%");
    }

    private void BindVocationalDemand()
    {
        Map("VocationalDemandFacts.applicants", "adultEducation.vocationalProgrammeDemand", "persons");
        Map("VocationalDemandFacts.places", "adultEducation.vocationalPlacesOffered", "places");
        Map("VocationalDemandFacts.ratio", "adultEducation.vocationalApplicantsPerPlace", "applicants per place");
    }

    private void BindHiringDelays()
    {
        Map("RegionalHiringFacts.stockholm", "work.firstQuarterHiringStockholm", "months");
        Map("RegionalHiringFacts.west", "work.firstQuarterHiringWest", "months");
    }

    private void BindTrainingDays()
    {
        Map("StaffTrainingDaysFacts.days", "work.staffCourseDays", "days");
        Map("StaffTrainingDaysFacts.participation", "work.staffCourseShare", "%");
    }

    private void BindFoodDeliveries()
    {
        Map("FoodDeliveryFacts.milk", "food.milkDeliveries", "litres per person");
        Map("FoodDeliveryFacts.flour", "food.flourDeliveries", "kg per person");
    }

    private void BindFarmWorkforce()
    {
        Map("FarmWorkforceFacts.total", "agriculture.farmWorkersTotal", "persons");
        Map("FarmWorkforceFacts.family", "agriculture.farmFamilyWorkers", "persons");
    }

    private void BindMeatTrade()
    {
        Map("MeatTradeFacts.imports", "economy.importedMeatWeight", "tonnes");
        Map("MeatTradeFacts.exports", "economy.exportedMeatWeight", "tonnes");
    }

    private void BindFixedAssetValues()
    {
        Map("FixedAssetValueFacts.current", "nationalWealth.openingAssetStock", "million SEK");
        Map("FixedAssetValueFacts.constant", "nationalWealth.realOpeningAssetStock", "million SEK");
    }

    private void BindCivilSocietyFlows()
    {
        Map("CivilSocietyFlowFacts.revenue", "civilSociety.publicFlowRevenue", "million SEK");
        Map("CivilSocietyFlowFacts.costs", "civilSociety.publicFlowCosts", "million SEK");
    }

    private void BindTaxableEarnings()
    {
        Map("TaxableEarningsFacts.mean", "taxation.meanAssessedEarnings", "thousand SEK");
        Map("TaxableEarningsFacts.median", "taxation.medianAssessedEarnings", "thousand SEK");
    }

    private void BindYearEndBalances()
    {
        Map("YearEndBalanceFacts.surplus", "taxation.accountSurplus", "SEK");
        Map("YearEndBalanceFacts.deficit", "taxation.accountDeficit", "SEK");
        Map("YearEndBalanceFacts.net", "taxation.netTaxBalance", "SEK");
    }

    private void BindSicknessCaseload()
    {
        Map("SicknessCaseloadFacts.ongoing", "incomeSupport.ongoingDecemberCases", "cases");
        Map("SicknessCaseloadFacts.starts", "incomeSupport.newDecemberCases", "cases");
        Map("SicknessCaseloadFacts.mentalHealth", "incomeSupport.mentalHealthStarts", "cases");
    }

    private void BindHousingAwards()
    {
        Map("HousingAwardFacts.households", "incomeSupport.decemberAwardHouseholds", "households");
        Map("HousingAwardFacts.allowance", "incomeSupport.decemberAwardAmount", "SEK");
        Map("HousingAwardFacts.housingCost", "incomeSupport.decemberHousingCost", "SEK");
    }

    private void BindRegionalTurnout()
    {
        Map("RegionalTurnoutFacts.swedish", "elections.swedishRegionalTurnout", "%");
        Map("RegionalTurnoutFacts.foreign", "elections.foreignRegionalTurnout", "%");
    }

    private void BindChildAsylum()
    {
        Map("ChildAsylumFacts.boys", "migration.unaccompaniedBoys", "persons");
        Map("ChildAsylumFacts.girls", "migration.unaccompaniedGirls", "persons");
    }

    private void BindPrivateSectorPay()
    {
        Map("PrivateSectorPayFacts.hourly", "work.manualHourlyTotal", "SEK");
        Map("PrivateSectorPayFacts.monthly", "work.nonManualMonthlyTotal", "SEK");
    }

    private void BindGovernmentPayByOccupation()
    {
        Map("GovernmentOccupationFacts.pay", "work.stateMonthlyAverage", "SEK");
        Map("GovernmentOccupationFacts.employees", "work.statePayEmployees", "employees");
    }

    private void BindSicknessAbsence()
    {
        Map("SicknessAbsenceFacts.people", "work.absentThroughIllness", "thousand persons");
        Map("SicknessAbsenceFacts.hours", "work.lostSicknessHours", "thousand hours");
    }

    private void BindHiringRates()
    {
        Map("HiringRateFacts.recruitment", "work.businessRecruitmentRate", "%");
        Map("HiringRateFacts.vacancy", "work.businessVacancyRate", "%");
    }

    private void BindLabourByOrigin()
    {
        Map("LabourOriginFacts.domestic", "work.domesticEmploymentShare", "%");
        Map("LabourOriginFacts.foreign", "work.foreignEmploymentShare", "%");
    }

    private void BindRetirementExposure()
    {
        Map("RetirementExposureFacts.older", "work.olderWorkingResidents", "persons");
        Map("RetirementExposureFacts.share", "work.olderWorkforceShare", "%");
    }

    private void BindWeeklyHousework()
    {
        Map("WeeklyHouseworkFacts.women", "socialConditions.houseworkWomen", "hours per week");
        Map("WeeklyHouseworkFacts.men", "socialConditions.houseworkMen", "hours per week");
    }

    private void BindCountyExchange()
    {
        Map("CountyExchangeFacts.toStockholm", "demography.uppsalaToStockholm", "persons");
        Map("CountyExchangeFacts.toUppsala", "demography.stockholmToUppsala", "persons");
    }

    private void BindSicknessFrequency()
    {
        Map("SicknessFrequencyFacts.women", "incomeSupport.decemberFemaleSicknessRate", "cases per 1,000 insured");
        Map("SicknessFrequencyFacts.men", "incomeSupport.decemberMaleSicknessRate", "cases per 1,000 insured");
    }

    private void BindContributionSavings()
    {
        Map("ContributionSavingsFacts.general", "taxation.generalLevyRelief", "SEK");
        Map("ContributionSavingsFacts.regional", "taxation.regionalLevyRelief", "SEK");
    }

    private void BindCapitalIncomeTax()
    {
        Map("CapitalIncomeTaxFacts.tax", "taxation.capitalSurplusTax", "thousand SEK");
        Map("CapitalIncomeTaxFacts.reduction", "taxation.capitalDeficitCredit", "thousand SEK");
    }

    private void BindEquivalisedIncome()
    {
        Map("EquivalisedIncomeFacts.mean", "householdEconomy.equivalisedMean", "thousand SEK");
        Map("EquivalisedIncomeFacts.median", "householdEconomy.equivalisedMedian", "thousand SEK");
    }

    private void BindPrivateSaving()
    {
        Map("PrivateSavingFacts.earners", "pensions.pensionIncomeEarners", "persons");
        Map("PrivateSavingFacts.share", "pensions.privatePensionShare", "%");
    }

    private void BindHistoricalRentLevels()
    {
        Map("HistoricalRentLevelFacts.annual", "housing.twoRoomAnnualRent", "SEK");
        Map("HistoricalRentLevelFacts.area", "housing.twoRoomFloorArea", "m²");
    }

    private void BindHistoricDwellingSize()
    {
        Map("HistoricDwellingSizeFacts.apartments", "housing.newBuildApartmentSize", "m² per dwelling");
        Map("HistoricDwellingSizeFacts.houses", "housing.newGroupedHouseArea", "m² per dwelling");
    }

    private void BindRoadFootprint()
    {
        Map("RoadFootprintFacts.corridor", "transport.roadCorridorArea", "hectares");
        Map("RoadFootprintFacts.carriageway", "transport.carriagewayArea", "hectares");
    }

    private void BindFarmLandUse()
    {
        Map("FarmLandUseFacts.arable", "agriculture.historicArableLand", "hectares");
        Map("FarmLandUseFacts.pasture", "agriculture.historicPasture", "hectares");
    }

    private void BindMonthlyGoods()
    {
        Map("JanuaryGoodsFacts.imports", "commerce.januaryImportValue", "thousand SEK");
        Map("JanuaryGoodsFacts.exports", "commerce.januaryExportValue", "thousand SEK");
    }

    private void BindRegionalEmployeePay()
    {
        Map("RegionalEmployeePayFacts.monthly", "work.regionalMeanMonthlyPay", "SEK");
        Map("RegionalEmployeePayFacts.basic", "work.regionalMeanBasicPay", "SEK");
    }

    private void BindPublicStaffing()
    {
        Map("PublicStaffingFacts.employees", "work.regionHeadcount", "employees");
        Map("PublicStaffingFacts.equivalents", "work.regionFullTimeEquivalents", "full-time equivalents");
    }

    private void BindManualHourlyEstimate()
    {
        Map("ManualHourlyEstimateFacts.hourly", "work.manualScheduleHourlyPay", "SEK");
        Map("ManualHourlyEstimateFacts.margin", "work.manualHourlyMargin", "SEK");
    }

    private void BindYouthDisconnection()
    {
        Map("YouthDisconnectionFacts.people", "work.neitherWorkingNorStudying", "thousand persons");
        Map("YouthDisconnectionFacts.share", "work.neitherWorkingNorStudyingShare", "%");
    }

    private void BindMunicipalElectorate()
    {
        Map("MunicipalElectorateFacts.swedish", "elections.swedishMunicipalVoters", "persons");
        Map("MunicipalElectorateFacts.foreign", "elections.foreignMunicipalVoters", "persons");
    }

    private void BindHigherEducationEntry()
    {
        Map("HigherEducationEntryFacts.leavers", "higherEducation.secondaryCohortSize", "persons");
        Map("HigherEducationEntryFacts.entrants", "higherEducation.cohortUniversityEntrants", "persons");
        Map("HigherEducationEntryFacts.rate", "higherEducation.cohortUniversityRate", "%");
    }

    private void BindPopulationPeriods()
    {
        Map("PopulationPeriodFacts.firstHalf", "demography.birthsFirstHalfYear", "persons");
        Map("PopulationPeriodFacts.secondHalf", "demography.birthsSecondHalfYear", "persons");
    }

    private void BindDisposableIncomeSources()
    {
        Map("DisposableIncomeSourceFacts.work", "householdEconomy.incomeFromWorkAndBusiness", "thousand SEK");
        Map("DisposableIncomeSourceFacts.capital", "householdEconomy.capitalPerConsumptionUnit", "thousand SEK");
    }

    private void BindPermanentHolidayHomes()
    {
        Map("PermanentHolidayHomeFacts.homes", "housing.convertedHolidayHomes", "dwellings");
        Map("PermanentHolidayHomeFacts.residents", "housing.convertedHomeResidents", "persons");
    }

    private void BindMaritimeJobs()
    {
        Map("MaritimeJobFacts.transport", "work.maritimeTransportWorkers", "persons");
        Map("MaritimeJobFacts.technology", "work.marineTechnologyWorkers", "persons");
    }

    private void BindLongTermJoblessness()
    {
        Map("LongTermJoblessnessFacts.unemployed", "work.decemberSurveyUnemployed", "thousand persons");
        Map("LongTermJoblessnessFacts.longTerm", "work.decemberLongTermUnemployed", "thousand persons");
    }

    private void BindFinalLabourRates()
    {
        Map("FinalMonthlyLabourFacts.employment", "work.decemberRegisterEmploymentRate", "%");
        Map("FinalMonthlyLabourFacts.participation", "work.decemberRegisterParticipationRate", "%");
    }

    private void BindPrivatePayQuartiles()
    {
        Map("PrivatePayQuartileFacts.lower", "work.manualHourlyLowerQuartile", "SEK");
        Map("PrivatePayQuartileFacts.median", "work.manualHourlyMedian", "SEK");
        Map("PrivatePayQuartileFacts.upper", "work.manualHourlyUpperQuartile", "SEK");
    }

    private void BindStatePayroll()
    {
        Map("StatePayrollFacts.employees", "work.decemberStateEmployees", "employees");
        Map("StatePayrollFacts.pay", "work.decemberStateMonthlyPay", "SEK");
    }

    private void BindElectionEstimates()
    {
        Map("ElectionEstimateFacts.share", "publicOpinion.maySocialDemocraticVote", "%");
        Map("ElectionEstimateFacts.margin", "publicOpinion.maySocialDemocraticVoteMargin", "percentage points");
    }

    private void BindEnergyBasket()
    {
        Map("HouseholdEnergyBasketFacts.electricity", "energy.januaryElectricityIndex", "index");
        Map("HouseholdEnergyBasketFacts.fuels", "energy.januaryHouseholdFuelIndex", "index");
    }

    private void BindFoodBasket()
    {
        Map("FoodBasketFacts.milk", "economy.januaryMilkInflation", "%");
        Map("FoodBasketFacts.coffee", "economy.januaryCoffeeInflation", "%");
    }

    private void BindEarlyPriceChanges()
    {
        Map("EarlyPriceChangeFacts.all", "economy.januaryFlashInflation", "%");
        Map("EarlyPriceChangeFacts.food", "economy.januaryFlashFoodInflation", "%");
    }

    private void BindServiceInvestment()
    {
        Map("ServiceInvestmentFacts.water", "governmentAccounts.waterAndSewerInvestment", "thousand SEK");
        Map("ServiceInvestmentFacts.waste", "governmentAccounts.wasteManagementInvestment", "thousand SEK");
    }

    private void BindGoodsByChapter()
    {
        Map("GoodsByChapterFacts.exports", "commerce.roadVehicleGoodsExports", "thousand SEK");
        Map("GoodsByChapterFacts.imports", "commerce.roadVehicleGoodsImports", "thousand SEK");
    }

    private void BindRespiratorySeason()
    {
        Map("FirstWeekInfluenzaFacts.influenzaA", "health.firstWeekInfluenzaA", "cases");
        Map("FirstWeekInfluenzaFacts.influenzaB", "health.firstWeekInfluenzaB", "cases");
    }

    private void BindSeasonalCare()
    {
        Map("SeasonalCareFacts.influenza", "health.firstWeekInfluenzaIntensiveCare", "cases");
        Map("SeasonalCareFacts.covid", "health.firstWeekCovidIntensiveCare", "cases");
    }

    private void BindSicknessCaseloadByAge()
    {
        Map("SicknessCaseloadAgeFacts.underThirty", "incomeSupport.decemberSicknessUnderThirty", "cases");
        Map("SicknessCaseloadAgeFacts.thirties", "incomeSupport.decemberSicknessInThirties", "cases");
    }

    private void BindSicknessByCondition()
    {
        Map("SicknessConditionFacts.starts", "incomeSupport.annualSicknessStarts", "cases");
        Map("SicknessConditionFacts.recipients", "incomeSupport.annualSicknessBenefitRecipients", "persons");
        Map("SicknessConditionFacts.netDays", "incomeSupport.annualSicknessBenefitDays", "days");
    }

    private void BindHousingSupplement()
    {
        Map("HousingSupplementFacts.recipients", "incomeSupport.decemberSupplementRecipients", "persons");
        Map("HousingSupplementFacts.paid", "incomeSupport.decemberSupplementPaid", "thousand SEK");
    }

    private void BindDecileMovement()
    {
        Map("DecileMovementFacts.sameAtEnd", "householdEconomy.lowestDecileAtBothEnds", "persons");
        Map("DecileMovementFacts.continuous", "householdEconomy.lowestDecileThroughout", "persons");
    }

    private void BindTaxReturnEarnings()
    {
        Map("TaxReturnEarningsFacts.assessed", "taxation.individualAssessedEarnings", "thousand SEK");
        Map("TaxReturnEarningsFacts.taxable", "taxation.individualTaxableEarnings", "thousand SEK");
    }

    private void BindIslandBuildings()
    {
        Map("IslandBuildingFacts.residents", "landUse.adelsoResidents", "persons");
        Map("IslandBuildingFacts.homes", "landUse.adelsoResidentialBuildings", "buildings");
    }

    private void BindNovemberResidents()
    {
        Map("NovemberResidentFacts.women", "demography.novemberWomen", "persons");
        Map("NovemberResidentFacts.men", "demography.novemberMen", "persons");
    }

    private void BindRetailFootprint()
    {
        Map("RetailFootprintFacts.inside", "business.retailHectaresInsideLocalities", "hectares");
        Map("RetailFootprintFacts.outside", "business.retailHectaresOutsideLocalities", "hectares");
    }

    private void BindSchoolLeaverDestinations()
    {
        Map("SchoolLeaverDestinationFacts.working", "education.leaversWorkingOnly", "persons");
        Map("SchoolLeaverDestinationFacts.studying", "education.leaversStudyingOnly", "persons");
        Map("SchoolLeaverDestinationFacts.both", "education.leaversCombiningWorkAndStudy", "persons");
    }

    private void BindVocationalPaySpread()
    {
        Map("VocationalPaySpreadFacts.lower", "adultEducation.vocationalIncomeLowerQuartile", "SEK");
        Map("VocationalPaySpreadFacts.median", "adultEducation.vocationalGraduateMedian", "SEK");
        Map("VocationalPaySpreadFacts.upper", "adultEducation.vocationalIncomeUpperQuartile", "SEK");
    }

    private void BindVocationalParticipation()
    {
        Map("VocationalParticipationFacts.distance", "adultEducation.vocationalDistanceEntrants", "persons");
        Map("VocationalParticipationFacts.onSite", "adultEducation.vocationalCampusEntrants", "persons");
    }

    private void BindStudyCircleParticipation()
    {
        Map("StudyCircleParticipationFacts.women", "adultEducation.studyCircleWomen", "persons");
        Map("StudyCircleParticipationFacts.men", "adultEducation.studyCircleMen", "persons");
    }

    private void BindSupervisedCourses()
    {
        Map("SupervisedCourseFacts.entrants", "adultEducation.supervisedCourseEntrants", "persons");
        Map("SupervisedCourseFacts.students", "adultEducation.supervisedCourseStudents", "persons");
    }

    private void BindVacantApartments()
    {
        Map("VacantApartmentFacts.publicHousing", "housing.publicApartmentVacancyRate", "%");
        Map("VacantApartmentFacts.privateHousing", "housing.privateApartmentVacancyRate", "%");
    }

    private void BindCrowdingByHousingForm()
    {
        Map("CrowdingByHousingFormFacts.rent", "housing.crowdingAmongRenters", "%");
        Map("CrowdingByHousingFormFacts.cooperative", "housing.crowdingInCooperatives", "%");
    }

    private void BindHouseRevaluation()
    {
        Map("HouseRevaluationFacts.plots", "housing.unbuiltPlotValueRatio", "ratio");
        Map("HouseRevaluationFacts.developed", "housing.developedHouseValueRatio", "ratio");
    }

    private void BindParticipationHistory()
    {
        Map("ParticipationHistoryFacts.domesticBorn", "work.historicalDomesticEmploymentRate", "%");
        Map("ParticipationHistoryFacts.foreignBorn", "work.historicalForeignEmploymentRate", "%");
    }

    private void BindPermanentEmployment()
    {
        Map("PermanentEmploymentFacts.employees", "work.domesticEmployeesHistory", "thousand persons");
        Map("PermanentEmploymentFacts.permanent", "work.permanentEmployeesHistory", "thousand persons");
    }

    private void BindIntestinalReports()
    {
        Map("IntestinalReportFacts.salmonella", "health.firstWeekSalmonella", "cases");
        Map("IntestinalReportFacts.shigella", "health.firstWeekShigella", "cases");
    }

    private void BindWeeklyTestActivity()
    {
        Map("WeeklyTestActivityFacts.tests", "health.weekFortyPcrTests", "tests");
        Map("WeeklyTestActivityFacts.testedPerHundredThousand", "health.weekFortyTestingReach", "persons per 100,000 residents");
    }

    private void BindAutumnVaccination()
    {
        Map("AutumnVaccinationFacts.age65To74", "immunisation.autumnCovidCoverage65To74", "%");
        Map("AutumnVaccinationFacts.age75Plus", "immunisation.autumnCovidCoverage75Plus", "%");
    }

    private void BindDecemberMaintenance()
    {
        Map("DecemberMaintenanceFacts.regular", "familySupport.regularMaintenanceChildren", "persons");
        Map("DecemberMaintenanceFacts.extended", "familySupport.extendedMaintenanceChildren", "persons");
    }

    private void BindShareFlows()
    {
        Map("ForeignShareFlowFacts.purchases", "finance.januaryVolvoPurchases", "million SEK");
        Map("ForeignShareFlowFacts.sales", "finance.januaryVolvoSales", "million SEK");
        Map("ForeignShareFlowFacts.net", "finance.januaryVolvoNetTrading", "million SEK");
    }

    private void BindOctoberPay()
    {
        Map("OctoberPayFacts.monthly", "work.nonManualOctoberSalary", "SEK/month");
        Map("OctoberPayFacts.hourly", "work.manualOctoberHourlyPay", "SEK/hour");
    }

    private void BindRegionalPay()
    {
        Map("RegionalFullTimePayFacts.women", "work.regionalFullTimeWomen", "SEK/month");
        Map("RegionalFullTimePayFacts.men", "work.regionalFullTimeMen", "SEK/month");
    }

    private void BindHolidayAreas()
    {
        Map("HolidayAreaBuildingFacts.holidayHomes", "landUse.vallentunaHolidayHomes", "buildings");
        Map("HolidayAreaBuildingFacts.buildings", "landUse.vallentunaAreaBuildings", "buildings");
    }

    private void BindMonthlyDisposableIncome()
    {
        Map("MonthlyPersonalIncomeFacts.women", "householdEconomy.januaryIncomeWomen", "thousand SEK");
        Map("MonthlyPersonalIncomeFacts.men", "householdEconomy.januaryIncomeMen", "thousand SEK");
    }

    private void BindRankByBirthplace()
    {
        Map("IncomeRankByBirthplaceFacts.domesticBorn", "householdEconomy.lowestRankDomesticBorn", "persons");
        Map("IncomeRankByBirthplaceFacts.foreignBorn", "householdEconomy.lowestRankForeignBorn", "persons");
    }

    private void BindGraduateIncomeSpread()
    {
        Map("UniversityGraduateIncomeFacts.lower", "higherEducation.universityGraduateLowerQuartile", "SEK");
        Map("UniversityGraduateIncomeFacts.median", "higherEducation.universityGraduateMedian", "SEK");
        Map("UniversityGraduateIncomeFacts.upper", "higherEducation.universityGraduateUpperQuartile", "SEK");
    }

    private void BindSupervisedStudentAges()
    {
        Map("SupervisedStudentAgeFacts.entrants", "adultEducation.supervisedEntrantAge", "years");
        Map("SupervisedStudentAgeFacts.students", "adultEducation.supervisedStudentAge", "years");
    }

    private void BindVocationalFollowUp()
    {
        Map("VocationalSurveyFacts.working", "adultEducation.vocationalSurveyWorking", "%");
        Map("VocationalSurveyFacts.satisfied", "adultEducation.vocationalSurveySatisfied", "%");
    }

    private void BindLifeAtBirth()
    {
        Map("AnnualLifeAtBirthFacts.women", "lifeExpectancy.annualFemaleLifeAtBirth", "years");
        Map("AnnualLifeAtBirthFacts.men", "lifeExpectancy.annualMaleLifeAtBirth", "years");
    }

    private void BindLongevityByEducation()
    {
        Map("EducationalLongevityFacts.preSecondary", "healthEquity.lifeAtThirtyPreSecondary", "years");
        Map("EducationalLongevityFacts.postSecondary", "healthEquity.lifeAtThirtyPostSecondary", "years");
    }

    private void BindFertilityByAge()
    {
        Map("MaternalAgeFertilityFacts.age25To29", "demography.rollingFertility25To29", "births per 1,000 women");
        Map("MaternalAgeFertilityFacts.age30To34", "demography.rollingFertility30To34", "births per 1,000 women");
    }

    private void BindBusinessOwners()
    {
        Map("BusinessOwnerEmploymentFacts.businessOnly", "work.youngConstructionOwners", "persons");
        Map("BusinessOwnerEmploymentFacts.combined", "work.youngConstructionOwnersWithJobs", "persons");
    }

    private void BindJobSearchDuration()
    {
        Map("JobSearchDurationFacts.all", "work.allJobSeekersSurvey", "thousand persons");
        Map("JobSearchDurationFacts.longTerm", "work.longJobSeekersSurvey", "thousand persons");
    }

    private void BindAgreedWorkWeek()
    {
        Map("AgreedWorkWeekFacts.short", "work.shortAgreedWeek", "thousand persons");
        Map("AgreedWorkWeekFacts.long", "work.longAgreedWeek", "thousand persons");
    }

    private void BindWorkAndStudyTime()
    {
        Map("WorkAndStudyTimeFacts.work", "work.studentWorkHoursHistory", "hours");
        Map("WorkAndStudyTimeFacts.study", "work.studentStudyHoursHistory", "hours");
    }

    private void BindTrainingByFirmSize()
    {
        Map("TrainingFirmSizeFacts.small", "work.untrainedSmallEmployer", "thousand persons");
        Map("TrainingFirmSizeFacts.large", "work.untrainedLargeEmployer", "thousand persons");
    }

    private void BindCompensationPayments()
    {
        Map("CompensationPaymentFacts.activity", "incomeSupport.decemberActivityRecipients", "persons");
        Map("CompensationPaymentFacts.sickness", "incomeSupport.decemberSicknessRecipients", "persons");
    }

    private void BindStressCases()
    {
        Map("StressCaseFacts.cases", "incomeSupport.decemberStressCaseCount", "cases");
        Map("StressCaseFacts.share", "incomeSupport.decemberStressCaseShare", "%");
    }

    private void BindDentalSubscriptions()
    {
        Map("DentalSubscriptionFacts.women", "dentalCare.dentalPlansWomen", "subscriptions");
        Map("DentalSubscriptionFacts.men", "dentalCare.dentalPlansMen", "subscriptions");
    }

    private void BindDentalPrices()
    {
        Map("DentalPriceFacts.regional", "dentalCare.regionalDentalExamPrice", "SEK");
        Map("DentalPriceFacts.privateProvider", "dentalCare.privateDentalExamPrice", "SEK");
    }

    private void BindCareApplications()
    {
        Map("CareApplicationFacts.weekOne", "familySupport.firstWeekCareApplications", "applications");
        Map("CareApplicationFacts.weekTwo", "familySupport.secondWeekCareApplications", "applications");
    }

    private void BindDeclaredPay()
    {
        Map("DeclaredPayFacts.before", "taxation.payBeforeDeductions", "SEK");
        Map("DeclaredPayFacts.deductions", "taxation.declaredPayDeductions", "SEK");
        Map("DeclaredPayFacts.after", "taxation.payAfterDeductions", "SEK");
    }

    private void BindIncomeTaxCharges()
    {
        Map("IncomeTaxChargeFacts.earnedIncomeCredit", "taxation.personalEarnedIncomeCredit", "SEK");
        Map("IncomeTaxChargeFacts.homeServicesCredit", "taxation.personalHomeServicesCredit", "SEK");
        Map("IncomeTaxChargeFacts.finalTax", "taxation.personalFinalTax", "SEK");
    }

    private void BindLocalSupply()
    {
        Map("LocalSupplyFacts.customers", "energy.localNetworkCustomers", "customers");
        Map("LocalSupplyFacts.uninterrupted", "energy.localUninterruptedCustomers", "customers");
        Map("LocalSupplyFacts.longOutage", "energy.localLongOutageCustomers", "customers");
    }

    private void BindPublicFilings()
    {
        Map("PublicFilingFacts.cases", "debtEnforcement.decemberPublicClaims", "cases");
        Map("PublicFilingFacts.claimed", "debtEnforcement.decemberPublicClaimAmount", "SEK");
        Map("PublicFilingFacts.principal", "debtEnforcement.decemberPublicPrincipal", "SEK");
    }

    private void BindAuctionResults()
    {
        Map("MovableAuctionFacts.sales", "debtEnforcement.juneAuctionSales", "sales");
        Map("MovableAuctionFacts.paid", "debtEnforcement.juneAuctionPayments", "SEK");
    }

    private void BindHistoricalRents()
    {
        Map("HistoricalRentFacts.rent", "housing.twoRoomJanuaryRent", "SEK");
        Map("HistoricalRentFacts.annualChange", "housing.twoRoomRentChange", "%");
    }

    private void BindApartmentSizes()
    {
        Map("ApartmentSizeFacts.dwellings", "housing.ordinaryNewApartments", "dwellings");
        Map("ApartmentSizeFacts.area", "housing.newApartmentLivingArea", "square metres per dwelling");
    }

    private void BindDisposableIncomeLevels()
    {
        Map("DisposableLevelFacts.lower", "householdEconomy.septemberLowerIncome", "thousand SEK");
        Map("DisposableLevelFacts.median", "householdEconomy.septemberMedianIncome", "thousand SEK");
        Map("DisposableLevelFacts.upper", "householdEconomy.septemberUpperIncome", "thousand SEK");
    }

    private void BindResidentAges()
    {
        Map("ResidentAgeFacts.youngest", "demography.residentsUnderFive", "persons");
        Map("ResidentAgeFacts.oldest", "demography.residentsEightyPlus", "persons");
    }

    private void BindStudyTravel()
    {
        Map("StudyTravelFacts.local", "education.womenStudyingLocally", "persons");
        Map("StudyTravelFacts.elsewhere", "education.womenStudyingOutsideCounty", "persons");
    }

    private void BindIndustryBenchmarks()
    {
        Map("IndustryBenchmarkFacts.lower", "business.manufacturingLowerMargin", "%");
        Map("IndustryBenchmarkFacts.median", "business.manufacturingMedianMargin", "%");
        Map("IndustryBenchmarkFacts.upper", "business.manufacturingUpperMargin", "%");
    }

    private void BindNewJobs()
    {
        Map("JobInflowFacts.entrants", "work.newWorkerInflow", "persons");
        Map("JobInflowFacts.changers", "work.jobChangerInflow", "persons");
    }

    private void BindSectorEmployment()
    {
        Map("SectorEmployeeFacts.permanent", "work.novemberPermanentEmployees", "thousand persons");
        Map("SectorEmployeeFacts.employees", "work.novemberPrivateEmployees", "thousand persons");
    }

    private void BindIndustryHours()
    {
        Map("IndustryHourFacts.construction", "work.constructionHoursThirdQuarter", "million hours");
        Map("IndustryHourFacts.education", "work.educationHoursThirdQuarter", "million hours");
    }

    private void BindLabourByBirth()
    {
        Map("LabourByBirthFacts.domestic", "work.domesticBirthEmploymentRate", "%");
        Map("LabourByBirthFacts.abroad", "work.foreignBirthEmploymentRate", "%");
    }

    private void BindFarmLandBenchmarks()
    {
        Map("FarmLandBenchmarkFacts.median", "propertyMarket.medianFarmLandLevel", "valuation level");
        Map("FarmLandBenchmarkFacts.areas", "propertyMarket.farmLandValuationAreas", "areas");
    }

    private void BindStandardPlots()
    {
        Map("StandardPlotFacts.detached", "propertyMarket.detachedStandardPlot", "square metres");
        Map("StandardPlotFacts.linked", "propertyMarket.linkedStandardPlot", "square metres");
        Map("StandardPlotFacts.terraced", "propertyMarket.terracedStandardPlot", "square metres");
    }

    private void BindIndustrialLand()
    {
        Map("IndustrialLandFacts.minimum", "propertyMarket.minimumIndustrialLandLevel", "SEK per square metre");
        Map("IndustrialLandFacts.median", "propertyMarket.medianIndustrialLandLevel", "SEK per square metre");
        Map("IndustrialLandFacts.maximum", "propertyMarket.maximumIndustrialLandLevel", "SEK per square metre");
    }

    private void BindForestValuationStock()
    {
        Map("ForestValuationStockFacts.conifers", "forestry.medianConiferStock", "forest cubic metres per hectare");
        Map("ForestValuationStockFacts.broadleaves", "forestry.medianBroadleafStock", "forest cubic metres per hectare");
    }

    private void BindSmartNetworks()
    {
        Map("SmartNetworkFacts.reporting", "energy.lineRatingRespondents", "reporting units");
        Map("SmartNetworkFacts.positive", "energy.positiveLineRatings", "reporting units");
    }

    private void BindSchoolAidAbroadBySex()
    {
        Map("SchoolAidAbroadBySexFacts.women", "studentFinance.schoolAidAbroadWomen", "persons");
        Map("SchoolAidAbroadBySexFacts.men", "studentFinance.schoolAidAbroadMen", "persons");
        Map("SchoolAidAbroadBySexFacts.total", "studentFinance.schoolAidAbroadTotal", "persons");
    }

    private void BindOverseasDebt()
    {
        Map("OverseasDebtFacts.women", "studentDebt.overseasDebtWomen", "SEK million");
        Map("OverseasDebtFacts.men", "studentDebt.overseasDebtMen", "SEK million");
        Map("OverseasDebtFacts.total", "studentDebt.overseasDebtTotal", "SEK million");
    }

    private void BindUniversityStaffing()
    {
        Map("UniversityStaffingFacts.women", "higherEducation.uppsalaProfessorsWomen", "full-time equivalents");
        Map("UniversityStaffingFacts.men", "higherEducation.uppsalaProfessorsMen", "full-time equivalents");
    }

    private void BindClinicalDegrees()
    {
        Map("ClinicalDegreeFacts.women", "higherEducation.karolinskaMedicalDegreesWomen", "degrees");
        Map("ClinicalDegreeFacts.men", "higherEducation.karolinskaMedicalDegreesMen", "degrees");
    }

    private void BindMainJobAbsence()
    {
        Map("NovemberAbsenceFacts.wholeWeek", "work.wholeWeekAbsenceNovember", "thousand persons");
        Map("NovemberAbsenceFacts.partWeek", "work.partWeekAbsenceNovember", "thousand persons");
    }

    private void BindHistoricalParticipation()
    {
        Map("HistoricalParticipationFacts.employed", "work.legacyEmployed", "thousand persons");
        Map("HistoricalParticipationFacts.unemployed", "work.legacyUnemployed", "thousand persons");
        Map("HistoricalParticipationFacts.labourForce", "work.legacyLabourForce", "thousand persons");
    }

    private void BindLocalTaxHistory()
    {
        Map("LocalTaxHistoryFacts.total", "taxation.totalLocalTaxRate", "%");
        Map("LocalTaxHistoryFacts.municipality", "taxation.municipalLocalTaxRate", "%");
        Map("LocalTaxHistoryFacts.region", "taxation.regionalLocalTaxRate", "%");
    }

    private void BindGovernmentFlows()
    {
        Map("GovernmentFlowFacts.income", "governmentAccounts.localGovernmentIncome", "million SEK");
        Map("GovernmentFlowFacts.expenditure", "governmentAccounts.localGovernmentExpenditure", "million SEK");
        Map("GovernmentFlowFacts.balance", "governmentAccounts.localGovernmentBalance", "million SEK");
    }

    private void BindGdpReleases()
    {
        Map("GdpReleaseFacts.may2025", "economy.firstQuarterOutputMay2025", "million SEK");
        Map("GdpReleaseFacts.november2025", "economy.firstQuarterOutputNovember2025", "million SEK");
        Map("GdpReleaseFacts.november2026", "economy.firstQuarterOutputNovember2026", "million SEK");
    }

    private void BindCouncilPartyProfile()
    {
        Map("CouncilPartyProfileFacts.women", "elections.municipalOfficeholdersWomen", "persons");
        Map("CouncilPartyProfileFacts.men", "elections.municipalOfficeholdersMen", "persons");
        Map("CouncilPartyProfileFacts.total", "elections.municipalOfficeholdersTotal", "persons");
    }

    private void BindArchivedOutlook()
    {
        Map("ArchivedOutlookFacts.edition2015", "demography.populationOutlook2015", "persons");
        Map("ArchivedOutlookFacts.edition2020", "demography.populationOutlook2020", "persons");
        Map("ArchivedOutlookFacts.edition2024", "demography.populationOutlook2024", "persons");
    }

    private void BindReferenceRents()
    {
        Map("ReferenceRentFacts.residential", "propertyMarket.residentialReferenceRent", "SEK per square metre per year");
        Map("ReferenceRentFacts.shop", "propertyMarket.shopReferenceRent", "SEK per square metre per year");
        Map("ReferenceRentFacts.premises", "propertyMarket.premisesReferenceRent", "SEK per square metre per year");
    }

    private void BindBloodCultureResults()
    {
        Map("BloodCultureFacts.positive", "health.positiveBloodCultureCount", "cultures");
        Map("BloodCultureFacts.negative", "health.negativeBloodCultureCount", "cultures");
        Map("BloodCultureFacts.total", "health.totalBloodCultureCount", "cultures");
    }

    private void BindTurnoutByBallot()
    {
        Map("BallotTurnoutFacts.parliament", "elections.residentParliamentTurnout", "%");
        Map("BallotTurnoutFacts.region", "elections.residentRegionTurnout", "%");
        Map("BallotTurnoutFacts.municipality", "elections.residentMunicipalTurnout", "%");
    }

    private void BindPaidOffices()
    {
        Map("PaidOfficeFacts.fullTime", "elections.fullTimePaidOffices", "persons");
        Map("PaidOfficeFacts.partTime", "elections.partTimePaidOffices", "persons");
        Map("PaidOfficeFacts.total", "elections.paidOfficeholders", "persons");
    }

    private void BindHousingDefects()
    {
        Map("HousingDefectFacts.highCosts", "housing.highCostHousingShare", "%");
        Map("HousingDefectFacts.damage", "housing.housingDamageShare", "%");
        Map("HousingDefectFacts.darkness", "housing.darkHousingShare", "%");
    }

    private void BindResidencePeriodIncome()
    {
        Map("ResidencePeriodIncomeFacts.yearEnd", "householdEconomy.medianYearEndResidentIncome", "thousand SEK");
        Map("ResidencePeriodIncomeFacts.fullYear", "householdEconomy.medianFullYearResidentIncome", "thousand SEK");
    }

    private void BindIncomeAtAge()
    {
        Map("IncomeAtAgeFacts.age25", "householdEconomy.medianPersonalIncomeAt25", "thousand SEK");
        Map("IncomeAtAgeFacts.age45", "householdEconomy.medianPersonalIncomeAt45", "thousand SEK");
        Map("IncomeAtAgeFacts.age65", "householdEconomy.medianPersonalIncomeAt65", "thousand SEK");
    }

    private void BindPayBySector()
    {
        Map("MonthlySectorPayFacts.publicSector", "work.monthlyPublicSectorPay", "SEK/month");
        Map("MonthlySectorPayFacts.privateSector", "work.monthlyPrivateSectorPay", "SEK/month");
        Map("MonthlySectorPayFacts.allSectors", "work.monthlyAllSectorPay", "SEK/month");
    }

    private void BindMonthlyPaySpread()
    {
        Map("MonthlyPaySpreadFacts.lowerDecile", "work.monthlyPayLowerDecile", "SEK/month");
        Map("MonthlyPaySpreadFacts.median", "work.monthlyPayMiddle", "SEK/month");
        Map("MonthlyPaySpreadFacts.upperDecile", "work.monthlyPayUpperDecile", "SEK/month");
    }

    private void BindPayByEducation()
    {
        Map("EducationPayFacts.secondary", "work.secondaryMonthlyPay", "SEK/month");
        Map("EducationPayFacts.tertiary", "work.tertiaryMonthlyPay", "SEK/month");
        Map("EducationPayFacts.research", "work.researchDegreeMonthlyPay", "SEK/month");
    }

    private void BindEmployeesByBirth()
    {
        Map("EmployeesByBirthFacts.women", "work.swedishBornWomenDoctors", "persons");
        Map("EmployeesByBirthFacts.men", "work.swedishBornMenDoctors", "persons");
    }

    private void BindActualWeek()
    {
        Map("ActualWeekFacts.permanent", "work.permanentActualHours", "hours per week");
        Map("ActualWeekFacts.temporary", "work.temporaryActualHours", "hours per week");
    }

    private void BindAgreedWeek()
    {
        Map("AgreedWeekFacts.women", "work.legacyAgreedHoursWomen", "hours per week");
        Map("AgreedWeekFacts.men", "work.legacyAgreedHoursMen", "hours per week");
        Map("AgreedWeekFacts.total", "work.legacyAgreedHoursAll", "hours per week");
    }

    private void BindParentalHours()
    {
        Map("ParentalHoursFacts.women", "work.parentHoursWomen", "hours per week");
        Map("ParentalHoursFacts.men", "work.parentHoursMen", "hours per week");
    }

    private void BindAbsenceHours()
    {
        Map("AbsenceHourFacts.illness", "work.firstQuarterSickHours", "thousand hours");
        Map("AbsenceHourFacts.holiday", "work.firstQuarterHolidayHours", "thousand hours");
        Map("AbsenceHourFacts.total", "work.firstQuarterAbsentHours", "thousand hours");
    }

    private void BindForeignResidents()
    {
        Map("ForeignResidentFacts.women", "demography.foreignCitizenWomen", "persons");
        Map("ForeignResidentFacts.men", "demography.foreignCitizenMen", "persons");
    }

    private void BindKarolinskaNursingAtTwentyThree()
    {
        Map("ProfessionalAwardFacts.women", "higherEducation.nursingAwardsWomenAtTwentyThree", "degrees");
        Map("ProfessionalAwardFacts.men", "higherEducation.nursingAwardsMenAtTwentyThree", "degrees");
    }

    private void BindMatchedEmployment()
    {
        Map("MatchedEmploymentFacts.employed", "work.adjustedEmploymentShare", "%");
        Map("MatchedEmploymentFacts.matched", "work.matchedEmploymentShare", "%");
        Map("MatchedEmploymentFacts.gap", "work.employmentMatchGap", "percentage points");
    }

    private void BindSalariedPay()
    {
        Map("SalariedPayFacts.women", "work.privateSalariedWomen", "SEK/month");
        Map("SalariedPayFacts.men", "work.privateSalariedMen", "SEK/month");
        Map("SalariedPayFacts.all", "work.privateSalariedAll", "SEK/month");
    }

    private void BindJobSearchByEducation()
    {
        Map("JobSearchEducationFacts.basic", "work.basicEducationSearchWeeks", "weeks");
        Map("JobSearchEducationFacts.secondary", "work.secondaryEducationSearchWeeks", "weeks");
        Map("JobSearchEducationFacts.further", "work.furtherEducationSearchWeeks", "weeks");
    }

    private void BindFiveYearMobility()
    {
        Map("FiveYearMobilityFacts.includingGains", "householdEconomy.mobilityWithGains", "%");
        Map("FiveYearMobilityFacts.excludingGains", "householdEconomy.mobilityWithoutGains", "%");
    }

    private void BindFootballPitches()
    {
        Map("FootballPitchFacts.reported", "sport.reportedFootballPitches", "facilities");
        Map("FootballPitchFacts.median", "sport.medianFootballPitches", "facilities");
        Map("FootballPitchFacts.reporting", "sport.footballPitchRespondents", "municipalities");
    }

    private void BindDanceClasses()
    {
        Map("DanceClassFacts.offering", "artsEducation.danceClassProviders", "municipalities");
        Map("DanceClassFacts.reporting", "artsEducation.danceClassRespondents", "municipalities");
    }

    private void BindPreschoolEngagement()
    {
        Map("PreschoolEngagementFacts.median", "work.medianPreschoolEngagement", "index");
        Map("PreschoolEngagementFacts.reporting", "work.preschoolEngagementRespondents", "municipalities");
    }

    private void BindEcosystems()
    {
        Map("MarineExaminations.seals", "marineWildlife.sealRecords", "records");
        Map("MarineExaminations.cetaceans", "marineWildlife.cetaceanRecords", "records");
        Map("MarineExaminations.porpoises", "marineWildlife.porpoiseRecords", "records");

        Map("WildBerryProduction.bilberries", "forestEcology.bilberryMass", "thousand tonnes");
        Map("WildBerryProduction.lingonberries", "forestEcology.lingonberryMass", "thousand tonnes");

        Map("ConiferDefoliation.pine", "forestEcology.pineCrownLoss", "%");
        Map("ConiferDefoliation.spruce", "forestEcology.spruceCrownLoss", "%");

        Map("ForestOwnershipArea.all", "forestry.forestLand", "thousand hectares");
        Map("ForestOwnershipArea.individual", "forestry.individualForestLand", "thousand hectares");
    }

    private void BindEnvironmentalAccounts()
    {
        Map("DomesticConsumptionFootprint.food", "climate.domesticFoodFootprint", "tonnes CO₂e");
        Map("DomesticConsumptionFootprint.transport", "climate.domesticTransportFootprint", "tonnes CO₂e");

        Map("NationalWaterResources.used", "water.totalWaterUse", "thousand m³");
        Map("NationalWaterResources.households", "water.householdDemand", "thousand m³");
        Map("NationalWaterResources.industry", "water.industryDemand", "thousand m³");
        Map("NationalWaterResources.withdrawn", "water.waterWithdrawn", "thousand m³");

        Map("EnvironmentalSector.employed", "environmentalEconomy.greenJobs", "persons");
        Map("EnvironmentalSector.valueAdded", "environmentalEconomy.greenValueAdded", "SEK million");

        Map("IndustrialEnergyDemand.energy", "energy.miningAndManufacturing", "TWh");
        Map("IndustrialEnergyDemand.electricity", "energy.factoryElectricity", "GWh");
        Map("IndustrialEnergyDemand.perEmployee", "energy.industrialIntensity", "MWh per employee");

        Map("ProtectedAreaShares.land", "nature.parkReserveHabitatLandShare", "%");
        Map("ProtectedAreaShares.sea", "nature.parkReserveHabitatSeaShare", "%");
    }

    private void BindConnectivity()
    {
        Map("BroadbandAvailability.national", "connectivity.fastBroadband", "%");
        Map("BroadbandAvailability.sparse", "connectivity.ruralBroadband", "%");
        Map("BroadbandAvailability.dense", "connectivity.denseBroadband", "%");
        Map("BroadbandAvailability.fibre", "connectivity.householdFibre", "%");

        Map("MobileAvailability.voice", "connectivity.mobileVoiceArea", "%");
        Bind("MobileAvailability.fiveG", Exact("mobileCoverage", "5G", "0 dB"), "%");
        Bind("MobileAvailability.data", Exact("mobileCoverage", "100 Mbit/s", "0 dB"), "%");

        Map("DigitalParticipation.asksForHelp", "digitalInclusion.onlineHelp", "responses");
        Map("DigitalParticipation.helpAnswers", "digitalInclusion.onlineHelpAnswers", "responses");
        Map("DigitalParticipation.included", "digitalInclusion.feelsIncluded", "responses");
        Bind("DigitalParticipation.inclusionAnswers", Exact("onlineParticipation", "Feels digitally included", "All", "Answered"), "responses");
    }

    private void BindHealthInequalities()
    {
        Map("IncomeHealthGradient.lowest", "healthEquity.lowIncomeHealth", "%");
        Map("IncomeHealthGradient.highest", "healthEquity.highIncomeHealth", "%");
        Bind("IncomeHealthGradient.lowestLower", Exact("perceivedHealth", "Good or very good health", "Economic circumstances", "Income quintile 1", "16\u201384", "All", "Lower confidence limit"), "%");
        Bind("IncomeHealthGradient.lowestUpper", Exact("perceivedHealth", "Good or very good health", "Economic circumstances", "Income quintile 1", "16\u201384", "All", "Upper confidence limit"), "%");
        Bind("IncomeHealthGradient.highestLower", Exact("perceivedHealth", "Good or very good health", "Economic circumstances", "Income quintile 5", "16\u201384", "All", "Lower confidence limit"), "%");
        Bind("IncomeHealthGradient.highestUpper", Exact("perceivedHealth", "Good or very good health", "Economic circumstances", "Income quintile 5", "16\u201384", "All", "Upper confidence limit"), "%");
        Bind("IncomeHealthGradient.lowestResponses", Exact("perceivedHealth", "Good or very good health", "Economic circumstances", "Income quintile 1", "16\u201384", "All", "Responses"), "responses");
        Bind("IncomeHealthGradient.highestResponses", Exact("perceivedHealth", "Good or very good health", "Economic circumstances", "Income quintile 5", "16\u201384", "All", "Responses"), "responses");

        Map("WellbeingByEmployment.employed", "healthEquity.employedWellbeing", "%");
        Map("WellbeingByEmployment.unemployed", "healthEquity.unemployedWellbeing", "%");

        Map("DietIndicators.fruitAndVegetables", "livingHabits.frequentProduce", "%");
        Map("DietIndicators.seafood", "livingHabits.frequentSeafood", "%");

        Map("ActivityByIncome.lowest", "livingHabits.lowIncomeActivity", "%");
        Map("ActivityByIncome.highest", "livingHabits.highIncomeActivity", "%");

        Map("NicotineIndicators.vaping", "livingHabits.dailyVaping", "%");
        Bind("NicotineIndicators.smoking", Exact("tobaccoUse", "Daily smoking", "Economic circumstances", "All", "16\u201384", "All", "Estimate"), "%");
    }

    private void BindSocialConditions()
    {
        Map("SocialSecurityIndicators.jobLossConcern", "socialConditions.fearOfJobLoss", "%");
        Map("SocialSecurityIndicators.crisis", "socialConditions.financialCrisis", "%");

        Map("SocialSupportIndicators.loneliness", "socialConditions.frequentLoneliness", "%");
        Bind("SocialSupportIndicators.lacksSupport", Exact("socialSupport", "Lack of emotional support", "Economic circumstances", "All", "16\u201384", "All", "Estimate"), "%");
    }

    private void BindMigration()
    {
        Bind("InternationalFlows.arrivals", Exact("internationalMoves", "All countries", "All", "All", "Immigration"), "moves");
        Bind("InternationalFlows.departures", Exact("internationalMoves", "All countries", "All", "All", "Emigration"), "moves");
        Map("InternationalFlows.net", "migration.netMoves", "moves");

        Bind("ResidenceReasons.all", Exact("residenceGrounds", "All grounds for residency", "All", "All"), "moves");
        Map("ResidenceReasons.work", "migration.workMoves", "moves");
        Bind("ResidenceReasons.studies", Exact("residenceGrounds", "Studies", "All", "All"), "moves");
    }

    private void BindWaste()
    {
        Map("WasteEmissions.nitrogenOxides", "environment.wasteNitrogenOxides", "Device varies with the subject");
        Bind("WasteEmissions.fineParticles", Exact("wasteAirPollution", "PM2.5 (t)", "WASTE, TOTAL"), "Device varies with the subject");
    }

    private void BindAssessment()
    {
        Map("SchoolAssessment.mathPoints", "education.gradeNineMathPoints", "grade points");
        Map("SchoolAssessment.mathTest", "education.gradeNineMathTest", "grade points");
        Bind("SchoolAssessment.gradeSixMath", Exact("subjectGrades", "6", "Mathematics", "All", "All"), "grade points");
    }

    private void BindHealthcare()
    {
        Map("InpatientActivity.admissionRate", "hospitalCare.admissionRate", "admissions per 100,000 residents");
        Map("InpatientActivity.meanStay", "hospitalCare.meanStay", "days");
        Bind("InpatientActivity.days", Exact("hospitalActivity", "All", "Inpatient days", "All"), "days per 100,000 residents");

        Map("ClinicalStaffing.nurses", "hospitalCare.employedNurses", "persons");
        Bind("ClinicalStaffing.nurseEquivalents", Exact("clinicalStaff", "Nurses", "Full-time equivalents"), "full-time equivalents");

        Map("HospitalExperience.overallImpression", "hospitalCare.inpatientImpression", "index points");
        Bind("HospitalExperience.participation", Exact("patientSurveyParticipation", "Inpatient hospital"), "%");

        Map("TreatmentIndicators.postnatalVisitShare", "hospitalCare.postnatalVisitShare", "%");
        Bind("TreatmentIndicators.breastScreeningDetection", Exact("cancerCare", "Breast", "Detected at screening"), "%");
        Bind("TreatmentIndicators.bloodPressureTarget", Exact("heartAttackCare", "Blood pressure target attained"), "%");

        Map("HospitalCosts.costPerPoint", "hospitalCare.hospitalCostPerPoint", "SEK per DRG point");
    }

    private void BindHouseholdFinances()
    {
        Map("HouseholdIncome.medianDisposableIncome", "householdEconomy.medianDisposableIncome", "SEK thousands");
        Map("HouseholdIncome.povertyRisk", "householdEconomy.povertyRisk", "%");
        Map("HouseholdIncome.highIncomeShare", "householdEconomy.highIncomeShare", "%");

        Map("HouseholdConsumption.total", "householdEconomy.consumptionTotal", "SEK million");
        Map("HouseholdConsumption.foodAndNonAlcoholicDrinks", "householdEconomy.foodSpending", "SEK million");

        Map("ChildLivingConditions.withAssistance", "childhood.childrenWithAssistance", "persons");
        Map("ChildLivingConditions.withLowIncome", "childhood.childrenWithLowIncome", "persons");

        Map("PensionEntitlements.opening", "pensions.openingRights", "SEK million");
        Map("PensionEntitlements.closing", "pensions.closingRights", "SEK million");

        Bind("PensionInsurance.netPremiums", Exact("insuranceContracts", "1.1.1 Occupational pensions insurance", "1 Net premiums written"), "SEK million");
        Bind("PensionInsurance.fundIncome", Exact("retirementFunds", "income"), "SEK million");
        Bind("PensionInsurance.fundCosts", Exact("retirementFunds", "costs"), "SEK million");
    }

    private void BindFishingAndFarming()
    {
        Map("AnglingActivity.fishers", "recreationalFishing.fishers", "thousand persons");
        Map("AnglingActivity.days", "recreationalFishing.daysFished", "thousand days");
        Map("AnglingActivity.spending", "recreationalFishing.anglerExpenditure", "SEK million");

        Bind("AnglingCatch.inland", Exact("recreationalCatch", "All", "Inland", "Total"), "tonnes");
        Bind("AnglingCatch.inlandMargin", Exact("recreationalCatch", "All", "Inland", "Total margin of error"), "tonnes");
        Bind("AnglingCatch.marine", Exact("recreationalCatch", "All", "Marine and coastal", "Total"), "tonnes");
        Bind("AnglingCatch.marineMargin", Exact("recreationalCatch", "All", "Marine and coastal", "Total margin of error"), "tonnes");

        Map("FarmResources.irrigation", "agriculture.irrigationWater", "thousand m³");

        Map("FarmPressures.nitrogen", "agriculture.nitrogenBalance", "kg per hectare");
        Map("FarmPressures.phosphorus", "agriculture.phosphorusBalance", "kg per hectare");
    }

    private void BindPublicSpending()
    {
        Map("ResearchDecisions.applications", "researchFunding.grantApplicationsDecided", "applications");
        Bind("ResearchDecisions.approved", Exact("grantDecisions", "All", "Approved"), "applications");
        Bind("ResearchDecisions.declined", Exact("grantDecisions", "All", "Declined"), "applications");
        Map("ResearchDecisions.approvalRate", "researchFunding.grantApprovalRate", "%");

        Map("ResearchAllocations.amount", "researchFunding.allocatedFunding", "SEK");
        Bind("ResearchAllocations.projects", Exact("grantCommitments", "All", "Projects"), "projects");

        Map("FundingOpportunities.calls", "researchFunding.innovationCalls", "calls");
        Bind("FundingOpportunities.publicCalls", Exact("fundingCalls", "Public"), "calls");

        Map("AgencyPurchasing.respondents", "publicAdministration.respondingAgencies", "agencies");
        Bind("AgencyPurchasing.supplierInvoices", Exact("electronicPurchasing", "Supplier invoices"), "invoices");
        Map("AgencyPurchasing.electronicInvoices", "publicAdministration.electronicInvoices", "invoices");
        Map("AgencyPurchasing.electronicOrders", "publicAdministration.electronicOrders", "orders");
    }

    private void BindElectricityPrices()
    {
        Map("ElectricityMarketPrices.north", "energy.northernPrice", "EUR/MWh");
        Map("ElectricityMarketPrices.northCentral", "energy.northCentralPrice", "EUR/MWh");
        Map("ElectricityMarketPrices.central", "energy.centralPrice", "EUR/MWh");
        Map("ElectricityMarketPrices.south", "energy.southernPrice", "EUR/MWh");
        Bind("ElectricityMarketPrices.northCoverage", Exact("electricityPrices", "Lule\u00e5 (SE1)", "Coverage"), "%");
        Bind("ElectricityMarketPrices.northCentralCoverage", Exact("electricityPrices", "Sundsvall (SE2)", "Coverage"), "%");
        Bind("ElectricityMarketPrices.centralCoverage", Exact("electricityPrices", "Stockholm (SE3)", "Coverage"), "%");
        Bind("ElectricityMarketPrices.southCoverage", Exact("electricityPrices", "Malm\u00f6 (SE4)", "Coverage"), "%");
    }

    private void BindPublicServices()
    {
        Map("SafetyIndicators.policeConfidence", "publicSafety.policeConfidence", "%");
        Bind("SafetyIndicators.assaultShare", Exact("personalVictimisation", "Assault", "All"), "%");
        Bind("SafetyIndicators.damageReports", Exact("reportedOffences", "Criminal damage"), "reports per 100,000 residents");

        Map("EmergencyResponse.ambulanceMinutes", "publicSafety.ambulanceMinutes", "minutes");
        Map("EmergencyResponse.rescueMinutes", "publicSafety.rescueMinutes", "minutes");
        Bind("EmergencyResponse.rescueDispatchMinutes", Exact("emergencyResponse", "Rescue", "Dispatch processing"), "minutes");

        Map("PublicTransport.accessShare", "transport.nearTransit", "%");
        Map("PublicTransport.journeysPerResident", "transport.transitTrips", "journeys per resident");

        Map("ElderSupport.coverage", "elderCare.careShare", "%");
        Map("ElderSupport.homeHelpSatisfaction", "elderCare.homeHelpSatisfaction", "%");
        Map("ElderSupport.residentialSatisfaction", "elderCare.residentialSatisfaction", "%");

        Map("HouseholdAssistance.recipients", "socialAssistance.assistancePeople", "persons");
        Map("HouseholdAssistance.totalPaid", "socialAssistance.assistanceAmount", "SEK thousand");
        Bind("HouseholdAssistance.perHousehold", Exact("assistancePayments", "All", "Per household"), "SEK per household");

        Map("HealthRisks.stroke", "health.strokeIncidence", "cases per 100,000 residents");
        Map("HealthRisks.heartAttack", "health.heartAttackIncidence", "cases per 100,000 residents");
        Map("HealthRisks.fallsInOlderPeople", "health.fallsInOlderPeople", "patients per 100,000 residents");
        Bind("HealthRisks.prematureMortality", Exact("prematureMortality", "All causes", "25\u201364", "All"), "deaths per 100,000 residents");

        Map("JobIndicators.youthEmployment", "work.youthEmployment", "%");
        Map("JobIndicators.registeredYouthUnemployment", "work.registeredYouthUnemployment", "%");
        Bind("JobIndicators.employment20To65", Exact("employmentByAge", "20\u201365", "All"), "%");

        Map("SchoolCompletion.threeYears", "education.diplomasInThreeYears", "%");
        Map("SchoolCompletion.fourYears", "education.diplomasInFourYears", "%");
    }

    private void BindEnterprise()
    {
        Map("EnterpriseActivity.count", "business.enterpriseCount", "enterprises");
        Map("EnterpriseActivity.turnover", "business.businessTurnover", "SEK million");
        Bind("EnterpriseActivity.valueAdded", Exact("enterpriseStatistics", "All covered industries", "All", "Value added, SEK million"), "SEK million");

        Map("CivilOrganisations.count", "civilSociety.organisationCount", "organisations");
        Map("CivilOrganisations.employees", "civilSociety.nonprofitEmployees", "persons");

        Map("EnterpriseWorkplace.websites", "digital.websiteShare", "%");
        Map("EnterpriseWorkplace.remoteMeetings", "digital.remoteMeetingShare", "%");
        Bind("EnterpriseWorkplace.websiteMargin", Exact("digitalWork", "Website", "10 or more employees", "Margin of error"), "percentage points");
    }

    private void BindTaxation()
    {
        Map("PersonalTaxation.taxableEarnedIncome", "taxation.taxableIncome", "SEK");
        Bind("PersonalTaxation.capitalGains", Exact("taxAssessments", "Capital gains", "All", "Amount"), "SEK");
        Bind("PersonalTaxation.commutingDeduction", Exact("taxAssessments", "Commuting deduction", "All", "Amount"), "SEK");

        Map("TravelAllowances.fullDay", "taxation.dailyAllowance", "SEK");
        Bind("TravelAllowances.halfDay", Exact("domesticAllowances", "Half day"), "SEK");
        Bind("TravelAllowances.lunchOrDinner", Exact("mealBenefits", "Lunch or dinner"), "SEK");

        Map("VatReporting.returns", "taxation.vatReturns", "returns");
        Bind("VatReporting.taxpayers", Exact("vatReporting", "Total", "All", "Taxpayers"), "taxpayers");
    }

    private void BindAccommodation()
    {
        Map("Accommodation.hotelRevenue", "tourism.hotelRevenue", "SEK");
        Map("Accommodation.foreignHotelArrivals", "tourism.foreignHotelArrivals", "arrivals");
        Bind("Accommodation.domesticHotelArrivals", Exact("lodgingActivity", "Hotels", "Domestic arrivals"), "arrivals");
    }

    private void BindEnvironmentalImpact()
    {
        Map("BuildingImpact.greenhouseGases", "environment.buildingEmissions", "million tonnes CO₂e");
        Map("BuildingImpact.energy", "environment.buildingEnergy", "TWh");
        Bind("BuildingImpact.renewableEnergy", Exact("buildingFootprint", "Total", "Renewable energy"), "TWh");

        Map("CoastalNutrients.nitrogen", "water.coastalNitrogen", "tonnes");
        Map("CoastalNutrients.phosphorus", "water.coastalPhosphorus", "tonnes");
        Bind("CoastalNutrients.meanFlow", Exact("coastalLoads", "All basins", "Mean flow"), "m³/s");
    }

    private void BindEducationAndLibraries()
    {
        Map("SchoolResults.gradeNineMath", "education.mathPassRate", "%");
        Map("SchoolResults.gradeNineSwedish", "education.swedishPassRate", "%");
        Map("SchoolResults.gradeNineEnglish", "education.englishPassRate", "%");
        Bind("SchoolResults.gradeSixMath", Exact("subjectPassRates", "6", "Mathematics", "All", "All"), "%");

        Map("PublicLibraries.libraries", "culture.publicLibraries", "libraries");
        Map("PublicLibraries.visitsPerResident", "culture.visitsPerResident", "visits per resident");
        Map("PublicLibraries.loansPerResident", "culture.loansPerResident", "loans per resident");
        Map("PublicLibraries.activeBorrowerShare", "culture.borrowerShare", "%");
        Bind("PublicLibraries.ebookLoansPerResident", Exact("libraryUse", "E-book loans"), "loans per resident");
    }

    private void BindGrid()
    {
        Map("ElectricityGrid.interruptionMinutes", "energy.outageMinutes", "minutes per customer");
        Map("ElectricityGrid.interruptions", "energy.outageFrequency", "interruptions per customer");
        Bind("ElectricityGrid.unplannedMinutes", Exact("gridReliability", "Duration", "Unplanned"), "minutes per customer");
        Bind("ElectricityGrid.customers", Exact("gridReliability", "Customers", "All"), "customers");
    }

    private void BindSocialInsurance()
    {
        Map("FamilyLeave.parentalDays", "familySupport.parentalDays", "days");
        Map("FamilyLeave.parentalRecipients", "familySupport.parentalRecipients", "persons");
        Map("FamilyLeave.sickChildDays", "familySupport.sickChildDays", "days");
        Map("FamilyLeave.sickChildRecipients", "familySupport.sickChildRecipients", "persons");
        Bind("FamilyLeave.pregnancyDays", Exact("pregnancyBenefit", "All", "All", "Net days"), "days");

        Map("FamilyCare.childCareRecipients", "familySupport.childCareRecipients", "persons");
        Map("FamilyCare.maintenanceChildren", "familySupport.maintenanceChildren", "children");
        Bind("FamilyCare.carers", Exact("caregiverLeave", "All", "Carers"), "persons");

        Map("SicknessInsurance.recipients", "incomeSupport.sicknessRecipients", "persons");
        Map("SicknessInsurance.netDays", "incomeSupport.sicknessDays", "days");
        Bind("SicknessInsurance.payments", Exact("sicknessBenefit", "All", "All", "All", "Payments"), "SEK thousand");
        Bind("SicknessInsurance.initialDecisions", Exact("sicknessDecisions", "All", "All", "All", "Decisions"), "decisions");
    }

    private void BindCare()
    {
        Map("DentalCare.supportRecipients", "health.dentalRecipients", "persons");
        Map("DentalCare.practitioners", "health.dentalProviders", "persons");
        Bind("DentalCare.payments", Exact("dentalBenefits", "All", "All", "All", "All", "Payments"), "SEK thousand");
        Bind("DentalCare.regionalDentists", Exact("regionalDentalStaff", "Dentists", "Employees"), "persons");

        Map("CareServices.availableBeds", "health.bedsPerThousand", "beds per 1,000 residents");
        Map("CareServices.primaryDoctorVisits", "health.primaryVisitsPerThousand", "visits per 1,000 residents");
        Bind("CareServices.psychiatricBeds", Exact("hospitalBeds", "Specialist psychiatry"), "beds per 1,000 residents");
        Bind("CareServices.dayVisits", Exact("dayCareVisits", "All", "All", "All"), "visits per 1,000 residents");
    }

    private void BindConservationAndWater()
    {
        Map("NatureProtection.nationalParks", "nature.nationalParks", "count");
        Map("NatureProtection.protectedLandShare", "nature.protectedLandShare", "%");
        Map("NatureProtection.protectedSeaShare", "nature.protectedSeaShare", "%");
        Bind("NatureProtection.natureReserves", Exact("protectedSites", "nature reserve"), "count");

        Map("WaterConnections.publicWater", "water.publicWaterResidents", "persons");
        Map("WaterConnections.publicSewer", "water.publicSewerResidents", "persons");
    }

    private void BindElectricity()
    {
        Map("ElectricityProduction.wind", "energy.windPower", "GWh");
        Map("ElectricityProduction.solar", "energy.solarPower", "GWh");
        Map("ElectricityProduction.hydro", "energy.hydropower", "GWh");
        Map("ElectricityProduction.nuclear", "energy.nuclearPower", "GWh");
        Map("ElectricityProduction.renewableShare", "energy.renewableElectricityShare", "%");
        Bind("ElectricityProduction.netSupply", Exact("electricitySupply", "Total supply", "Net"), "GWh");
        Bind("ElectricityProduction.imports", Exact("electricitySupply", "import", "Net"), "GWh");

        Map("ElectricityConsumption.total", "energy.electricityConsumption", "GWh");
        Bind("ElectricityConsumption.industrial", Exact("electricityUse", "Manufacturing, mining and quarrying"), "GWh");
        Bind("ElectricityConsumption.finalExcludingLosses", Exact("electricityUse", "Total final consumption excl. losses"), "GWh");

        Map("EnergyTransition.renewableShare", "energy.renewableShare", "%");
        Map("EnergyTransition.electricityShare", "energy.renewableElectricityShare", "%");
        Map("EnergyTransition.transportShare", "transport.renewableShare", "%");
        Map("EnergyTransition.energyUsePerPerson", "energy.energyUsePerPerson", "Tonnes of oil equivalent (TOE) per capita");

        fields.Add("Industry.electricityUse", fields["ElectricityConsumption.industrial"]);

        Map("Industry.emissions", "climate.industryEmissions", "kt CO₂e");
    }

    private void BindEmissionsAndTransport()
    {
        Map("Emissions.national", "climate.greenhouseGasEmissions", "kt CO₂e");
        Map("Emissions.domesticTransport", "transport.domesticEmissions", "kt CO₂e");
        Map("Emissions.industry", "climate.industryEmissions", "kt CO₂e");
        Map("Emissions.agriculture", "climate.agriculturalEmissions", "kt CO₂e");
        Map("Emissions.waste", "climate.wasteSectorEmissions", "kt CO₂e");
        Map("Emissions.electricityAndHeat", "climate.powerAndHeatEmissions", "kt CO₂e");
        Map("Emissions.landUseBalance", "climate.landUseBalance", "kt CO₂e");

        Map("PassengerCars.inUse", "transport.passengerCarsInUse", "count");
        Map("PassengerCars.emissions", "transport.carEmissions", "kt CO₂e");

        Map("Mobility.busesInUse", "transport.busesInUse", "count");
        Map("Mobility.motorcyclesInUse", "transport.motorcyclesInUse", "count");
        Map("Mobility.domesticEmissions", "transport.domesticEmissions", "kt CO₂e");
        Map("Mobility.renewableShare", "transport.renewableShare", "%");
        Map("Mobility.roadDeaths", "transport.roadDeaths", "count");

        Map("EnvironmentalQuality.nitrogenOxides", "environment.nitrogenOxideEmissions", "tonnes");
        Map("EnvironmentalQuality.wastewaterTreatmentShare", "environment.wastewaterTreatmentShare", "%");
    }

    private void BindEconomy()
    {
        Map("EconomicOutput.gdp", "economy.gdp", "SEK million");
        Map("EconomicOutput.realGrowth", "economy.realGdpGrowth", "%");
        Map("EconomicOutput.realPerPerson", "economy.realGdpPerPerson", "SEK");
        Map("EconomicOutput.consumerPriceIndex", "economy.consumerPriceIndex", "index (2020 = 100)");
        Map("EconomicOutput.incomeQuintileRatio", "economy.incomeQuintileRatio", "Ratio");

        Map("MonetaryConditions.policyRate", "finance.policyRate", "%");
        Map("MonetaryConditions.kronorPerEuro", "finance.kronorPerEuro", "SEK/EUR");
        Map("MonetaryConditions.kronorPerDollar", "finance.kronorPerDollar", "SEK/USD");
        Map("MonetaryConditions.kronorPerNorwegianKrone", "finance.kronorPerNorwegianKrone", "SEK/NOK");
        Map("MonetaryConditions.debtShareOfGdp", "finance.debtShareOfGdp", "% of GDP");
        Map("MonetaryConditions.taxShareOfGdp", "finance.taxShareOfGdp", "%");
    }

    private void BindHealthAndParticipation()
    {
        Map("HealthOutcomes.lifeExpectancy", "health.lifeExpectancy", "years");
        Map("HealthOutcomes.spendingShare", "health.healthSpendingShare", "%");
        Map("HealthOutcomes.goodHealthShare", "health.goodHealthShare", "%");
        Map("HealthOutcomes.physicallyActiveShare", "health.physicallyActiveShare", "%");
        Map("HealthOutcomes.stressShare", "health.stressShare", "%");

        Map("Participation.employmentRate", "work.employmentRate", "%");
        Map("Participation.unemploymentRate", "work.unemploymentRate", "%");
        Map("Participation.genderEmploymentGap", "work.genderEmploymentGap", "percentage points");
        Map("Participation.womensRelativePay", "work.womensRelativePay", "%");
    }

    private void BindLearning()
    {
        Map("Learning.tertiaryEducationShare", "education.tertiaryEducationShare", "%");
        Map("Learning.researchShareOfGdp", "education.researchShareOfGdp", "% of GDP");
        Map("Learning.researchBudget", "education.researchBudget", "SEK million");

        Map("StudySupport.recipients", "studentFinance.studentAidRecipients", "persons");
        Map("StudySupport.payments", "studentFinance.studentAidPayments", "SEK million");
        Map("StudySupport.transitionRecipients", "studentFinance.transitionSupportRecipients", "persons");
    }

    private void BindFarmingAndTourism()
    {
        Map("Farming.organicShare", "agriculture.organicShare", "%");
        Map("Farming.winterWheatYield", "agriculture.winterWheatYield", "kg per hectare");
        Map("Farming.emissions", "climate.agriculturalEmissions", "kt CO₂e");

        Map("Accommodation.hotelNights", "tourism.hotelNights", "count");
        Map("Accommodation.campingNights", "tourism.campingNights", "count");
    }

    private void BindTemperatures()
    {
        Map("Temperatures.abisko", "weather.abiskoTemperature", "°C");
        Map("Temperatures.gothenburg", "weather.gothenburgTemperature", "°C");
        Map("Temperatures.stockholm", "weather.stockholmTemperature", "°C");
    }

    private void BindInsuranceAndDebt()
    {
        Map("UnemploymentInsurance.recipients", "incomeSupport.benefitRecipientsTotal", "persons");
        Map("UnemploymentInsurance.medianWait", "incomeSupport.medianWaitingWeeks", "weeks");
        Map("UnemploymentInsurance.repaymentClaims", "incomeSupport.repaymentClaims", "SEK");
        Bind("UnemploymentInsurance.benefitCases", Exact("benefitWait", "Total", "All", "Cases"), "cases");
        Bind("UnemploymentInsurance.repaymentRecipients", Exact("benefitRecovery", "Total", "All", "People"), "persons");

        Map("DebtCollection.people", "debtEnforcement.peopleInDebt", "persons");
        Map("DebtCollection.outstanding", "debtEnforcement.debtBalance", "SEK");
        Map("DebtCollection.reliefApplications", "debtEnforcement.reliefApplications", "applications");
        Bind("DebtCollection.wageGarnishments", Exact("personalDebt", "All", "All", "Wage garnishment"), "persons");
        Bind("DebtCollection.longTermDebtors", Exact("longTermDebt", "All"), "persons");
    }

    private void BindLicensingAndElections()
    {
        Map("DriverLicensing.holders", "transport.licenceHolders", "persons");
        Map("DriverLicensing.revoked", "transport.revokedLicences", "licences");
        Bind("DriverLicensing.revokedWithWaitingPeriod", Exact("licenceRevocations", "With waiting period"), "licences");
        Bind("DriverLicensing.revokedWithoutWaitingPeriod", Exact("licenceRevocations", "Without waiting period"), "licences");

        Map("VoterParticipation.riksdag", "elections.parliamentaryTurnout", "%");
        Map("VoterParticipation.europeanParliament", "elections.europeanTurnout", "%");
        Bind("VoterParticipation.regionalCouncils", Exact("turnout", "Regional councils"), "%");
        Bind("VoterParticipation.municipalCouncils", Exact("turnout", "Municipal councils"), "%");
        Bind("VoterParticipation.eligibleForRiksdag", Exact("electorate", "Riksdag", "All"), "count");
    }

    private void BindTrade()
    {
        foreach (var (field, flow) in new[] { ("exports", "Exports"), ("imports", "Imports"), ("balance", "Balance") })
        {
            var goods = Checked(Exact("goodsTrade", flow), "SEK million");
            var services = Checked(Exact("servicesTrade", flow, "All services"), "SEK million");
            fields.Add("TradeFlows." + field, period => period.Segment switch
            {
                "goods" => goods,
                "services" => services,
                _ => throw new InvalidDataException("Unknown trade category.")
            });
        }
    }

    private void BindPopulationAndHousing()
    {
        Map("NationalPopulation.residents", "demography.residents", "count");
        Map("NationalPopulation.births", "demography.liveBirths", "count");
        Map("NationalPopulation.deaths", "demography.deaths", "count");
        Map("NationalPopulation.immigration", "demography.immigration", "count");
        Map("NationalPopulation.emigration", "demography.emigration", "count");
        Bind("NationalPopulation.citizenshipChanges", Exact("populationFlows", "All", "Citizenship Changes"), "count");

        Map("FamilyFormation.totalFertility", "demography.totalFertility", "children per person");
        Bind("FamilyFormation.motherAgeAtFirstBirth", Exact("parenthood", "mothers", "First child"), "years");
        Bind("FamilyFormation.fatherAgeAtFirstBirth", Exact("parenthood", "fathers", "First child"), "years");
        Bind("FamilyFormation.marriages", Exact("populationFlows", "All", "Marriages"), "count");
        Bind("FamilyFormation.divorces", Exact("populationFlows", "All", "Divorces"), "count");
        Bind("FamilyFormation.infantMortality", Exact("birthOutcomes", "boys and girls",
            "Deaths in the first year of life per 1 000 live births"), "deaths per 1,000 live births");

        Bind("HousingConstruction.apartments", Exact("completions", "multi-dwelling buildings", "Completed dwellings"), "count");
        Bind("HousingConstruction.smallHomes", Exact("completions", "one- or two-dwelling buildings", "Completed dwellings"), "count");

        Map("HousingMarket.housePrices", "housing.housePriceIndex", "index (1981 = 100)");
        Bind("HousingMarket.seasonalHomePrices", Exact("propertyPrices", "Seasonal homes"), "index (1981 = 100)");
        Bind("HousingMarket.farmPrices", Exact("propertyPrices", "Agricultural property"), "index (1992 = 100)");
        Map("HousingMarket.medianRent", "housing.annualRent", "SEK/m²/year");
        Bind("HousingMarket.meanRent", Exact("rentLevels", "National summary", "All", "All", "All", "Annual rent per square metre", "Mean"), "SEK/m²/year");
        Bind("HousingMarket.housingCostShare", Exact("affordability", "All tenures", "Household", "all households", "Housing expenditures percentage, median value, Percent"), "%");
        Bind("HousingMarket.vacancyShare", Exact("vacancies", "All", "All", "Share of vacant dwellings in multi-dwelling buildings"), "%");
    }

    private void BindJustice()
    {
        foreach (var (field, stage) in new[] { ("filed", "Filed"), ("concluded", "Concluded"), ("pending", "Pending at year-end") })
        {
            Bind("BankruptcyProceedings." + field, Exact("insolvency", "All district courts", stage), "matters");
        }

        foreach (var (field, stage) in new[] { ("filed", "Filed"), ("decided", "Decided"), ("pending", "Pending at year-end") })
        {
            Bind("CriminalProceedings." + field, Exact("courtCases", "All district courts", "Criminal cases", stage), "cases");
        }

        Bind("CriminalProceedings.mainHearings", Exact("hearings", "All district courts", "Held", "Number of main hearings"), "hearings");
        Bind("CriminalProceedings.detentionHearings", Exact("hearings", "All district courts", "Held", "Number of detention hearings"), "hearings");
        Bind("CriminalProceedings.appealRate", Exact("appeals", "District court to court of appeal", "Frequency of appeal in criminal cases, percent"), "%");

        foreach (var (field, group, stage) in new[] {
            ("filed", "caseload", "Filed"), ("decided", "caseload", "Decided"), ("pending", "caseload", "Pending at year-end"),
            ("pendingOverSixMonths", "backlog", "Over 6 months"), ("pendingOverOneYear", "backlog", "Over 12 months"),
            ("pendingOverTwoYears", "backlog", "Over 24 months") })
        {
            var levels = new Dictionary<string, string>
            {
                ["DISTRICT"] = "District Courts",
                ["APPEAL"] = "Courts of Appeal",
                ["SUPREME"] = "Supreme Court",
                ["ADMINISTRATIVE"] = "Administrative Courts",
                ["ADMINISTRATIVE_APPEAL"] = "Administrative Courts of Appeal",
                ["SUPREME_ADMINISTRATIVE"] = "Supreme Administrative Court",
                ["MIGRATION"] = "Migration Courts",
                ["MIGRATION_APPEAL"] = "Migration Court of Appeal"
            };
            var series = levels.ToDictionary(k => k.Key, k => Checked(Exact(group, k.Value, stage), "cases"));
            fields.Add("CourtWorkload." + field, period => series[period.Segment!]);
        }
    }

    private void BindForestry()
    {
        foreach (var (field, species) in new[] { ("livingTimber", "All species"), ("scotsPine", "Scots pine"),
            ("norwaySpruce", "Norway spruce"), ("lodgepolePine", "Lodgepole pine"), ("broadleaves", "Broadleaves") })
        {
            Bind("ForestInventory." + field, Exact("standingTimber", "Outside formally protected areas", species), "million m³sk");
        }

        foreach (var (field, flow) in new[] { ("growth", "Total growth"), ("losses", "Total losses"),
            ("felledLivingTrees", "Felling of living trees"), ("naturalLosses", "Natural losses") })
        {
            Bind("ForestBalance." + field, Exact("forestBalance", flow), "million m³sk");
        }
    }

    private void BindDigitalAdoption()
    {
        Map("EnterpriseAdoption.ai", "digital.aiUse", "%");
        Map("EnterpriseAdoption.cloudServices", "digital.cloudUse", "%");
        Bind("EnterpriseAdoption.aiMarginOfError", Exact("artificialIntelligence", "Any AI technology", "10 or more employees", "Margin of error"), "percentage points");
        Bind("EnterpriseAdoption.machineLearning", Exact("artificialIntelligence", "Machine learning", "10 or more employees", "Estimate"), "%");
        Bind("EnterpriseAdoption.cloudMarginOfError", Exact("businessSoftware", "Cloud services", "purchase cloud computing services", "10 or more employees", "Margin of error"), "percentage points");
        Bind("EnterpriseAdoption.enterprisePlanning", Exact("businessSoftware", "Software", "ERP (Enterprise Resource Planning)", "10 or more employees", "Estimate"), "%");
    }

    private void BindEnergySupply()
    {
        Bind("ElectricityGrid.batteryPower", Exact("gridStorage", "All", "Rated power"), "MW");
        Map("ElectricityGrid.storageCapacity", "energy.batteryStorage", "MWh");
        Bind("ElectricityGrid.exitPoints", Exact("gridUse", "Exit points", "Sweden", "Total"), "count");

        Bind("DistrictEnergy.coolingCapacity", Exact("thermalSupply", "Cooling", "All", "Installed capacity, MW"), "MW");
        Bind("DistrictEnergy.coolingProduction", Exact("thermalSupply", "Cooling", "All", "Production of district cooling, GWh"), "GWh");
        Bind("DistrictEnergy.coolingDeliveries", Exact("thermalSupply", "Cooling", "All", "Delivery of district cooling, GWh"), "GWh");
        Bind("DistrictEnergy.heatPumpOutput", Exact("thermalSupply", "Heating", "All", "Heat pumps, GWh"), "GWh");
        Bind("DistrictEnergy.heatingLosses", Exact("thermalSupply", "Heating", "All", "Transmission losses, GWh"), "GWh");
    }

    private static readonly (string Sex, string Label)[] SexCategories =
        [("ALL", "All"), ("FEMALE", "Women"), ("MALE", "Men")];

    private void BindSalaries()
    {
        // Join the two published time windows only at the all-sector, all-occupation level.
        foreach (var (field, statistic) in new[] { ("mean", "Mean"), ("median", "Median"),
            ("percentile10", "10th percentile"), ("percentile25", "25th percentile"),
            ("percentile75", "75th percentile"), ("percentile90", "90th percentile") })
        {
            var series = new Dictionary<(string Sex, bool From2023), StatisticalSeries>();
            foreach (var (sex, label) in SexCategories)
            {
                foreach (var band in new[] { "2014–2022", "2023–2025" })
                {
                    var salary = Exact("salaryDistribution", band, "All", label, statistic);
                    series.Add((sex, band == "2023–2025"), Checked(salary, "SEK/month"));
                }
            }

            fields.Add("MonthlySalary." + field, period => series[(period.Segment!, period.Year >= 2023)]);
        }
    }

    private void BindUnemployment()
    {
        (string Key, string Measure, string Unit)[] statistics =
        [
            ("rate", "Rate", "%"),
            ("persons", "Count", "thousands"),
            ("rateMarginOfError", "Rate margin of error", "percentage points"),
            ("personsMarginOfError", "Count margin of error", "thousands")
        ];

        foreach (var age in AgeGroups)
        {
            foreach (var (sex, label) in SexCategories)
            {
                foreach (var (key, measure, unit) in statistics)
                {
                    var series = Exact("unemployment", "unemployed", label, $"{age.From}–{age.To}", measure);
                    if (series.Unit != unit)
                    {
                        throw new InvalidDataException("Review labour force units.");
                    }

                    labour.Add((age, sex, key), series);
                }
            }
        }
    }

    public LabourSlice Unemployment(int year, AgeInterval? age, string sex)
    {
        age ??= new(15, 74);
        if (!AgeGroups.Contains(age))
        {
            throw Errors.Field("INVALID_AGE_RANGE", "Choose an exact published interval from labourMarket.ageGroups.");
        }

        return new(FactPeriod.At(year).Year, age, sex);
    }

    public AnnualFact LabourFact(LabourSlice slice, string field)
    {
        var series = labour[(slice.Age, slice.Sex, field)];
        return Fact(series, slice.Year, series.Unit == "thousands");
    }

    public AnnualFact Resolve(string coordinate, FactPeriod period) => Fact(fields[coordinate](period), period.Year);

    public AnnualFact Fact(StatisticalSeries series, int year, bool persons = false)
    {
        if (persons && series.Unit != "thousands")
        {
            throw new InvalidDataException("Incompatible conversion.");
        }

        if (!comparable.TryGetValue(series.Data.Id, out var inputs))
        {
            inputs = [new(series, "original")];
        }

        var candidates = new List<FactCandidate>();
        foreach (var input in inputs)
        {
            var reading = input.Series.At(year);
            if (reading.Value is not double value)
            {
                continue;
            }

            var revision = reading.Source.Updated ?? reading.Source.Retrieved.ToString("yyyy-MM-dd");
            var observation = new FactObservation(persons ? (double)((decimal)value * 1000) : value, reading.Flag, reading.Note,
                reading.Samples, revision, reading.Source, []);
            candidates.Add(new(input.Origin, observation, input.Preferred));
        }

        return new(year, series, persons ? "persons" : series.Unit, FactDecision.Select(candidates));
    }
}
