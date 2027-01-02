# GraphQL reference

Use `POST /graphql` for operations, `GET /graphql?sdl` for the effective schema and `GET /graphql/` for Nitro. The [public schema](../../schema.graphql) lists types, arguments, descriptions and defaults.

| Field | Result |
| --- | --- |
| `discover` | Measure groups matching a subject or text search |
| `sweden.concepts` | Domain owners, related concepts and query paths |
| `sweden.findSeries` | Individual series, exact categories and reusable selectors |
| `sweden.compare` | Columns in selection order and rows in calendar order |
| `coverage` | Counts for the catalogue and annual snapshot |
| `portal` | Metadata and links to concepts and measures when available |

## Work, education and local services

Each example includes a Swedish search term for `discover`, an annual view and an exact selection through `sweden.findSeries`. Use the measure’s `classifications` to find other values for the same dimensions.

| Annual view under `sweden` | Example | Interpretation |
| --- | --- | --- |
| `work.matchedEmployment` | [Education and job match](../../examples/EducationAndJobMatch.graphql) | Employment rates share a denominator. The gap is in percentage points. |
| `work.salariedPay` | [Private salaries](../../examples/PrivateSalaries.graphql) | Compare mean total monthly pay with one occupation. |
| `work.jobSearchByEducation` | [Weeks without work](../../examples/WeeksWithoutWork.graphql) | Annual estimates by education and a separate monthly estimate by age. |
| `householdEconomy.fiveYearMobility` | [Five-year income mobility](../../examples/FiveYearIncomeMobility.graphql) | Year 2024 covers 2020–2024. The Shorrocks index measures how much income inequality falls when averaging over time. |
| `demography.foreignResidents` | [Citizenship and age](../../examples/CitizenshipAgeBands.graphql) | The historical breakdown runs through 2024. Use the 2025 edition for the new age bands. |
| `higherEducation.karolinskaNursingAtTwentyThree` | [Nursing qualifications](../../examples/NursingQualifications.graphql) | Awards by academic ending year. Choose institution, degree, programme length, age and sex for other cohorts. |
| `sport.footballPitches` | [Football pitch coverage](../../examples/FootballPitchCoverage.graphql) | The median local rate per 10,000 residents differs from a population-weighted rate. |
| `artsEducation.danceClasses` | [Arts school dance](../../examples/ArtsSchoolDance.graphql) | Divide offerings by responses for the same activity and year. |
| `work.preschoolEngagement` | [Preschool staff survey](../../examples/PreschoolStaffSurvey.graphql) | Each municipality with a valid index contributes once to the median. |

## Pay, income and living conditions

Each example searches with `discover`, reads an annual view and uses `sweden.findSeries` for a related selection. Try `lönespridning` for pay percentiles, `förvärvsinkomst` for personal income or `boendestandard` for housing conditions. The [coverage reference](coverage.md#pay-income-and-living-conditions) lists publishers and period limits.

| Subject | Examples | Interpretation |
| --- | --- | --- |
| Work | [Sector pay](../../examples/MonthlySectorPay.graphql), [monthly pay deciles](../../examples/MonthlyPayDeciles.graphql), [education](../../examples/PayAndEducation.graphql) | Select the same sector, occupation, age or education when comparing groups. |
| Work | [Doctors by birthplace](../../examples/DoctorsByBirthplace.graphql) | Birthplace and country of qualification are distinct. |
| Work | [Actual hours](../../examples/ActualHoursByContract.graphql), [agreed hours](../../examples/AgreedWorkingTime.graphql), [parents](../../examples/ParentsWorkingTime.graphql), [absence](../../examples/HoursAbsent.graphql) | Check survey period and age range. Absences are reported in thousands of hours or people. |
| Household economy | [Residence period](../../examples/ResidentIncomes.graphql), [age and income](../../examples/AgeAndIncome.graphql) | Means and medians use thousands of SEK. Aggregate income uses millions of SEK. |
| Housing | [Housing conditions](../../examples/HousingConditions.graphql) | Settlement classification and observation year are independent. People may report multiple problems. |
| Property market | [Reference rent bands](../../examples/ReferenceRentBands.graphql) | Select a value year within an assessment round. Use area count to check coverage. |
| Elections | [Turnout](../../examples/ResidentTurnout.graphql), [paid officeholders](../../examples/PaidRepresentatives.graphql) | Turnout uses election year. Paid offices use term end. |
| Health | [Laboratory volumes](../../examples/LaboratoryVolumes.graphql) | Individual sites contribute to the pooled total. |

## Projections, revisions and assessments

Each example includes `discover`, an annual view and a narrower selection through `sweden.findSeries`. Try searching for `framskrivning`, `revideringar BNP` or `normaltomt`. See [coverage and licences](coverage.md#projections-revisions-and-assessments) for the published periods and [analysis](../how-to/analysis.md#check-a-population-forecast) for worked comparisons.

| Subject | Examples | Interpretation |
| --- | --- | --- |
| Demography | [Population projections](../../examples/PopulationBacktest.graphql) | Compare editions at one target year with recorded residents. |
| Economy | [GDP releases](../../examples/OutputRevisions.graphql) | Select the economic quarter independently of the publication date. |
| Property market | [Farm land](../../examples/FarmLandLevels.graphql), [standard plots](../../examples/ResidentialPlotSizes.graphql), [industrial land](../../examples/IndustrialLandLevels.graphql) | Each valuation area contributes once. Keep reference values separate from sale prices. |
| Forestry | [Standing volume](../../examples/StandingVolume.graphql) | Volume per hectare is summarised across valuation areas. |
| Energy | [Regional grid responses](../../examples/GridResponses.graphql) | Divide positive responses by the reporting count for that indicator. |
| Student finance | [School aid abroad](../../examples/SchoolAidDestinations.graphql) | Year marks the academic year end. |
| Student debt | [Opening debt](../../examples/DebtByResidence.graphql) | Compare balances by residence in millions of SEK. |
| Higher education | [Professors](../../examples/ProfessorWorkload.graphql), [medical degrees](../../examples/MedicalGraduates.graphql) | Match age, institution and role or programme length. |
| Work | [November absences](../../examples/NovemberAbsence.graphql), [earlier participation](../../examples/EarlierWorkforce.graphql) | Match survey definition, age band, time period and units. |
| Taxation | [Local rates](../../examples/TaxRateComponents.graphql) | Use the published total because components round independently. |
| Government accounts | [Income and spending](../../examples/GovernmentIncomeAndSpending.graphql) | The first quarter is included in annual totals. |
| Elections | [Officeholders](../../examples/OfficeByParty.graphql) | Year marks term end. One officeholder may hold multiple assignments. |

## Electricity, income and work

Each query pairs `discover` with a yearly view and one or more exact selections under `sweden.findSeries`. Search for `elavbrott`, `betalningsföreläggande` or `rörelsemarginal` to find the corresponding measures. The [coverage reference](coverage.md#electricity-income-and-work) lists providers and dates.

| Subject | Examples | Interpretation |
| --- | --- | --- |
| Energy | [Local outages](../../examples/LocalOutages.graphql) | Customers and network points have different scopes. |
| Debt enforcement | [Public payment orders](../../examples/PublicPaymentOrders.graphql) · [June auctions](../../examples/JuneAuctionSales.graphql) | Claimed amounts include principal. Auction amounts use the closing month. |
| Housing | [Two-room rent](../../examples/TwoRoomRent.graphql) · [Apartment layout](../../examples/ApartmentLayout.graphql) | A rent margin is in SEK. Living area is in square metres per dwelling. |
| Household economy | [September income](../../examples/SeptemberIncome.graphql) | Current-price levels and constant-price changes have separate selections. |
| Demography | [Resident age bands](../../examples/ResidentAgeBands.graphql) | Birthplace and citizenship are distinct classifications. |
| Education | [Study across counties](../../examples/StudyAcrossCounties.graphql) | The study location is relative to the student’s home. |
| Business | [Manufacturing margins](../../examples/ManufacturingMargins.graphql) | Choose the industry classification before comparing quartiles. |
| Work | [Industry entrants](../../examples/IndustryEntrants.graphql) · [November employment](../../examples/NovemberEmployment.graphql) · [Working hours](../../examples/IndustryWorkingHours.graphql) · [Employment by birthplace](../../examples/EmploymentByBirth.graphql) | Job flows use the ending year. Employment rates use percent and rate changes use percentage points. |

## Tax, trading and health

Use `discover` with `nettohandel`, `studietimmar` or `jobbskatteavdrag` to find measures under `equityTrading`, `combinedWorkAndStudy` and `personalTaxLiability`. Each example requests discovery and observations together. The [coverage reference](coverage.md#tax-trading-and-health) lists reporting periods and attribution.

| Subject | Examples | Interpretation |
| --- | --- | --- |
| Finance and tax | [Share trading](../../examples/ForeignShareTrading.graphql) · [Approved returns](../../examples/PayAfterDeductions.graphql) · [Tax credits](../../examples/PersonalTaxCredits.graphql) | Trading uses millions of SEK. Individual tax totals use SEK and cover income years. |
| Health | [Exam prices](../../examples/DentalExamPrices.graphql) · [Dental subscriptions](../../examples/DentalSubscriptions.graphql) · [Stress-related cases](../../examples/StressCaseload.graphql) | Procedures, subscriptions and ongoing cases have different counting units. |
| Population | [Life at birth](../../examples/AnnualLifeExpectancy.graphql) · [Education and longevity](../../examples/LifeAfterThirty.graphql) · [Fertility](../../examples/FertilityByAge.graphql) | Life expectancy refers to remaining years at the selected age. Fertility uses births per 1,000 women. |
| Pay and income | [Private pay](../../examples/OctoberPrivatePay.graphql) · [Regional pay](../../examples/FullTimeRegionalPay.graphql) · [Disposable income](../../examples/JanuaryDisposableIncome.graphql) · [Rank by birthplace](../../examples/IncomeRankByOrigin.graphql) | Check time units, treatment of capital income and the population in each comparison. |
| Employment | [Business owners](../../examples/BusinessAndEmployment.graphql) · [Job search](../../examples/LongJobSearch.graphql) · [Agreed hours](../../examples/AgreedWorkWeek.graphql) · [Worker training](../../examples/TrainingByFirmSize.graphql) | Long-term unemployment is a subset of unemployment. Training by firm size compares counts. |
| Education | [Working students](../../examples/CombiningWorkAndStudy.graphql) · [Graduate earnings](../../examples/UniversityGraduateIncome.graphql) · [Vocational survey](../../examples/VocationalGraduateSurvey.graphql) · [Student ages](../../examples/SupervisedStudentAges.graphql) | The graduate earnings example selects a cohort. The vocational survey selects a follow-up year. |
| Social insurance | [Compensation](../../examples/CompensationPayments.graphql) · [Care applications](../../examples/CareApplications.graphql) | Compensation amounts use thousands of SEK. Weekly applications count filings. |
| People and work | [Young residents](../../examples/YoungHouseholdResidents.graphql) · [Employment by residence duration](../../examples/EmploymentByResidenceDuration.graphql) | These examples count people. Employment rates require a population denominator. |
| Agriculture and land use | [Historical agriculture](../../examples/HistoricalAgriculture.graphql) · [Holiday home areas](../../examples/HolidayAreaBuildings.graphql) | Choose an area by place name and area identifier. Holiday homes are included in the building total. |

## Income mobility and participation

Search `discover` for `nettoinkomst decil`, `handelsområden` or `vaccinationstäckning höst`. The concepts `incomeMobility`, `commercialAreas` and `adultVaccination` connect the measures to related topics. Each example requests discovery and facts together. See [coverage and reporting periods](coverage.md#income-mobility-and-participation).

| Subject | Examples | Interpretation |
| --- | --- | --- |
| Income and taxation | [Income rank](../../examples/IncomeMobility.graphql) · [Tax returns](../../examples/IndividualTaxReturns.graphql) | Rank refers to an interval ending in the selected year. Tax returns use filing year. |
| Population and land | [Islands](../../examples/IslandBuildings.graphql) · [November residents](../../examples/NovemberPopulation.graphql) · [Retail areas](../../examples/RetailFootprint.graphql) | Island counts distinguish residents and buildings. Retail area is in hectares. |
| Education | [School leavers](../../examples/SchoolLeaverDestinations.graphql) · [Graduate income](../../examples/VocationalPaySpread.graphql) · [Study format](../../examples/VocationalParticipation.graphql) | Follow-up intervals apply to the selected cohort. Pay percentiles cover working graduates. |
| Adult learning | [Study circles](../../examples/StudyCircleParticipants.graphql) · [Supervised courses](../../examples/SupervisedCourses.graphql) | Study circle participants use their place of residence. Entrants can also count as students. |
| Housing | [Vacancies](../../examples/ApartmentVacancies.graphql) · [Crowding](../../examples/CrowdingByTenure.graphql) · [Revaluation](../../examples/HouseRevaluation.graphql) | Vacancy margins use percentage points. A valuation ratio of 1 means no change. |
| Employment | [Employment by birthplace](../../examples/EarlierEmploymentRates.graphql) · [Permanent contracts](../../examples/PermanentEmployment.graphql) | The historical labour survey reports rates in percent and employee counts in thousands. |
| Public health | [Enteric infections](../../examples/EntericInfections.graphql) · [Weekly testing](../../examples/WeeklyTesting.graphql) · [Autumn vaccination](../../examples/AutumnVaccination.graphql) | Compare the same week across years. The vaccination example covers the campaign starting in October 2026. |
| Family support | [December maintenance](../../examples/DecemberMaintenance.graphql) | Select one role, support type and month before comparing age groups. |

## Trade, prices and health

Use `discover` with a term such as `varuimport`, `lönespridning` or `diagnosavsnitt`. Follow the concept to its related measures and query paths. Each example includes a discovery query and a data selection. The [coverage reference](coverage.md#trade-prices-and-health) lists reporting windows and licences.

| Subject | Examples | Interpretation |
| --- | --- | --- |
| Trade and prices | [Vehicles](../../examples/VehicleTrade.graphql) · [January across three subjects](../../examples/PricesAndTrade.graphql) | Annual unadjusted trade and monthly adjusted trade use different methods. |
| Household costs | [Food](../../examples/JanuaryFoodBasket.graphql) · [Energy](../../examples/HouseholdEnergyPrices.graphql) · [Early inflation](../../examples/PreliminaryInflation.graphql) | The January examples distinguish percentage changes, indices and preliminary estimates. |
| Pay and jobs | [Pay quartiles](../../examples/HourlyPaySpread.graphql) · [State pay](../../examples/CentralGovernmentPay.graphql) · [Maritime jobs](../../examples/MaritimeEmployment.graphql) | Manual pay is hourly. Government salaries are monthly. |
| Labour market | [Unemployment duration](../../examples/UnemploymentDuration.graphql) · [Participation](../../examples/DecemberParticipation.graphql) | Survey counts are in thousands. Register rates use the selected age range. |
| Health | [Influenza types](../../examples/FirstWeekInfluenza.graphql) · [Intensive care](../../examples/SeasonalIntensiveCare.graphql) · [Dates and seasons](../../examples/ReportingCalendar.graphql) | Daily filters take `MM-DD`. Season years identify the ending year. |
| Income support | [Spells and recipients](../../examples/SicknessSpellsAndBenefits.graphql) · [Cases by age](../../examples/DecemberSicknessByAge.graphql) · [Housing supplements](../../examples/CompensationAndHousing.graphql) | Select one diagnosis level. Compare stocks in the same month. |
| Population and households | [Births](../../examples/BirthsByHalfYear.graphql) · [Income sources](../../examples/IncomePerConsumptionUnit.graphql) · [Holiday homes](../../examples/ConvertedHolidayHomes.graphql) | Half-year figures overlap annual totals. The holiday home snapshot covers several years. |
| Public decisions | [Voting intentions](../../examples/MayVotingIntentions.graphql) · [Water and waste investment](../../examples/WaterAndWasteInvestment.graphql) | Vote estimates include a margin in percentage points. Spending is in thousands of SEK. |

## Neighbourhoods, work and income

Each example includes a discovery query. See the [coverage reference](coverage.md#neighbourhoods-work-and-income) for reporting periods, attribution and gaps.

| Question | Examples | What to keep fixed |
| --- | --- | --- |
| How do local conditions compare? | [Neighbourhood profile](../../examples/NeighbourhoodProfile.graphql) · [National income](../../examples/LivingStandardSummary.graphql) | Geography, income definition and age range |
| How do county figures differ? | [Moves in both directions](../../examples/CountyExchange.graphql) · [Sickness frequency](../../examples/SicknessFrequency.graphql) | Direction for moves, month and insured population for rates |
| Who receives tax relief or saves privately? | [Contribution reductions](../../examples/ContributionSavings.graphql) · [Capital tax](../../examples/CapitalIncomeTax.graphql) · [Pension saving](../../examples/PensionSavingParticipation.graphql) | Scheme, currency scale and eligible population |
| How does pay relate to employment? | [Regional pay](../../examples/RegionalEmployeePay.graphql) · [Staffing](../../examples/RegionStaffingVolume.graphql) · [Hourly pay and margin](../../examples/HourlyPayEstimate.graphql) | Employer, pay basis and hours |
| What did housing look like historically? | [Two-room rent](../../examples/HistoricTwoRoomRent.graphql) · [New dwelling sizes](../../examples/NewHomeSizeHistory.graphql) | Layout, tenure and building type |
| How much land was in use? | [Roads](../../examples/RoadFootprint.graphql) · [Farm land](../../examples/FarmLandHistory.graphql) | Year and area definition |
| How did trade change? | [January imports and exports](../../examples/JanuaryGoodsTrade.graphql) | Month, adjustment and product |
| Who studied or could vote? | [Higher education entry](../../examples/UniversityProgression.graphql) · [Youth outside work and study](../../examples/YouthOutsideWorkAndStudy.graphql) · [Voter eligibility](../../examples/LocalVoterEligibility.graphql) | Cohort, age and election level |

## Food, work and tax accounts

Each operation pairs a Swedish discovery term with a year-specific reading. For more detail, request `classifications` on the measure and pass the returned labels to `sweden.findSeries`. The [coverage reference](coverage.md#food-work-and-tax-accounts) lists the sources and licence terms.

| Question | Examples | What to keep fixed |
| --- | --- | --- |
| What food reached households and kitchens? | [Deliveries per person](../../examples/FoodDeliveryVolumes.graphql) · [Farm labour](../../examples/FamilyFarmWork.graphql) | Product, unit and stage of supply |
| How much meat crossed the border? | [Weight and value](../../examples/MeatTradeVolumes.graphql) | Commodity, direction and reporting threshold |
| How are assets and funding recorded? | [Fixed assets](../../examples/FixedAssetPrices.graphql) · [Civil society flows](../../examples/CivilSocietyRevenue.graphql) | Opening stock or annual flow, price basis |
| Which amounts are taxable and which remain on account? | [Assessed earnings](../../examples/TaxableEarningsLevels.graphql) · [December balances](../../examples/DecemberTaxBalances.graphql) | Holder group, year and scale in SEK |
| How do sickness cases relate to absence? | [Case starts](../../examples/SicknessByDiagnosis.graphql) · [Work absence](../../examples/IllnessAndWork.graphql) | Case, person or hour and reference period |
| Who was awarded housing allowance? | [December awards](../../examples/DecemberHousingAwards.graphql) | Applicant and household type |
| How did turnout differ by citizenship? | [Regional elections](../../examples/CouncilTurnout.graphql) | Election year and eligible population |
| How many unaccompanied children sought asylum? | [Child applicants](../../examples/AsylumForChildren.graphql) | Age, citizenship and full year or quarter |
| How does pay vary? | [Private pay](../../examples/PrivatePayBases.graphql) · [Central government](../../examples/CentralGovernmentEarnings.graphql) | Occupation, pay components and month or hour |
| How does labour supply vary? | [Recruitment](../../examples/HiringAndVacancies.graphql) · [Employment rates](../../examples/EmploymentByOrigin.graphql) · [Older workers](../../examples/OlderWorkers.graphql) | Reference period, age range and denominator |
| How much time went to unpaid work? | [Weekly housework](../../examples/UnpaidHousework.graphql) | Decimal hours and activity subtotals |

## Prices, reserves and household finances

Each example starts with a Swedish discovery term and returns readings under `sweden`. Use a measure’s `classifications` to see available choices.

| Question | Examples | What to keep fixed |
| --- | --- | --- |
| Did housing allowance keep pace with prices? | [Compare payments and CPI](../../examples/HousingAllowancePurchasingPower.graphql) | Annual average prices and the population receiving payments |
| How did food prices change? | [Food inflation](../../examples/FoodPriceChanges.graphql) · [Index levels](../../examples/DecemberPriceLevels.graphql) | Month, comparison period and interest rate treatment |
| How much reserve capacity was reported? | [Reserve markets](../../examples/ReserveCoverage.graphql) | Zone, direction and reported hours |
| How many sickness cases started and how many households received support? | [Sickness starts](../../examples/SicknessCases.graphql) · [Housing allowance](../../examples/HousingAllowancePayments.graphql) | Starting month for cases and household type for payments |
| What did employers use to value benefits? | [Travel and meals](../../examples/DomesticAllowances.graphql) | Tax year and benefit category |
| How do trade values relate to mass? | [Cereal shipments](../../examples/CerealShipments.graphql) | Commodity, trade direction and month |
| How do spending and saving differ? | [Household spending](../../examples/HouseholdSpending.graphql) · [Net saving](../../examples/HouseholdNetSaving.graphql) · [Financial positions](../../examples/DomesticSectorAccounts.graphql) | Population, accounting period and monetary scale |
| How do regions compare? | [Output growth](../../examples/CountyOutputGrowth.graphql) · [Disposable income](../../examples/CountyHouseholdIncome.graphql) · [Hiring time](../../examples/RegionalHiringTime.graphql) | County for output and income, statistical region for recruitment |
| How much rent did a dwelling cost? | [Rent units](../../examples/ApartmentRentUnits.graphql) | Dwelling type and year basis |
| Which emissions came from road transport? | [Transport industry](../../examples/TransportIndustry.graphql) | Industry, region, scope and pollutant |
| How does first immigration vary by education? | [First moves](../../examples/FirstImmigration.graphql) | Birthplace, sex, age and education level |
| Where did graduates study next? | [Study destinations](../../examples/StudyDestinations.graphql) · [Vocational competition](../../examples/VocationalCompetition.graphql) | Graduation cohort for destinations, programme start year for applications |
| How much time went to staff training? | [Training days](../../examples/WorkplaceTrainingTime.graphql) | Sector and population used as the denominator |

## Localities, work and accounts

Start with `discover` and follow the measure path to its classifications. The examples below pair an annual comparison with a filtered series. All paths start under `sweden`.

| Question | Examples | Selection details |
| --- | --- | --- |
| Who lives near green space? | [Proximity](../../examples/NearbyGreenAreas.graphql), [protected land](../../examples/UrbanNature.graphql) | Access uses distance from home. Protection includes land around the locality. |
| How densely is a locality built? | [Density](../../examples/PopulationBoundaries.graphql), [floor area](../../examples/FloorAreaByUse.graphql), [age groups](../../examples/LocalAgeGroups.graphql) | Use `locality` for the urban area. Select a boundary year separately in `localityDensification`. |
| Who works there? | [Workers and residents](../../examples/WorkersAndResidents.graphql), [retail districts](../../examples/RetailDistrictEmployment.graphql) | Workplace and residence count different populations. |
| How much energy goes to each use? | [Energy carriers](../../examples/EnergyCarriers.graphql) | Filter `county`, `consumer` and `carrier` in MWh. |
| How do enterprises use resources? | [Assets](../../examples/EnterpriseBalance.graphql), [production](../../examples/EnterpriseOutput.graphql), [research staff](../../examples/BusinessResearchers.graphql) | Enterprise accounts exclude industry sections K, O, T and U. Research staffing includes people and full-time equivalents. |
| How do work and study overlap? | [Young adults](../../examples/WorkAndStudy.graphql), [graduates](../../examples/UniversityTransitions.graphql), [pay](../../examples/MonthlyPayLevels.graphql) | Choose age, graduation cohort or occupation classification as appropriate. |
| How do households and housing markets differ? | [Income quartiles](../../examples/IncomeCutoffs.graphql), [house sales](../../examples/PermanentHouseSales.graphql), [public housing transfers](../../examples/HousingCompanyTransfers.graphql) | Check whether amounts refer to people, transactions or companies. |
| How do public decisions compare? | [Processing time](../../examples/NotificationDelays.graphql), [tax forecasts](../../examples/TaxBaseOutcome.graphql), [personal votes](../../examples/PersonalVoteCounts.graphql) | Compare reviewing bodies, assessment stages or council levels within the same year. |
| How do outcomes vary by age? | [Remaining life](../../examples/RemainingLife.graphql), [special transport](../../examples/SpecialTransport.graphql) | Life tables use five-year windows. The historical transport series distinguish people from trips. |

## Filtering discovery results

A phrase in a measure’s description or aliases ranks ahead of matches in individual categories when direct series and heading scores tie. A nested `series(filters: ...)` selection applies to every measure in the result. At least one measure across all pages must recognise all the requested dimensions and values. Otherwise Pussel returns `INVALID_FILTER`.

For example, [environmental monitoring](../../examples/MonitoringSites.graphql) finds both air monitoring and wildlife surveys. Selecting `Air quality` returns the air series with its map points and an empty series list for wildlife. When querying a measure directly, only that measure’s breakdowns are valid.

## Work and study

Each path below starts under `sweden` and accepts `year`. Use `discover` to find related measures and `findSeries` for another classification. The examples include Swedish search terms.

| Path | Selection | Example |
| --- | --- | --- |
| `work.extraWork` | Paid and unpaid overtime in the reference week | [ExtraWork](../../examples/ExtraWork.graphql) |
| `work.absenceProfile` | Employees absent and hours missed | [MainJobAbsence](../../examples/MainJobAbsence.graphql) |
| `work.contractMembership` | Share outside unions by contract | [ContractMembership](../../examples/ContractMembership.graphql) |
| `work.youthExperience` | Prior work among young people outside work and study | [YouthExperience](../../examples/YouthExperience.graphql) |
| `work.staffCourseTiming` | Private sector training during work and leisure | [StaffCourseTiming](../../examples/StaffCourseTiming.graphql) |
| `work.statePay` | Central government pay and employment in January | [GovernmentJanuaryPay](../../examples/GovernmentJanuaryPay.graphql) |
| `work.historicalPaySpread` | Median and upper quartile in the 2014–2015 series | [HistoricalPaySpread](../../examples/HistoricalPaySpread.graphql) |
| `work.graduateJobFit` | Job match by birthplace at ages 25–64 | [GraduateJobFit](../../examples/GraduateJobFit.graphql) |
| `education.gradeNineSupport` | Pupil counts and a margin by cohort end year | [GradeNineSupport](../../examples/GradeNineSupport.graphql) |
| `adultEducation.adultStudyMotives` | Reasons for entering adult education | [AdultStudyMotives](../../examples/AdultStudyMotives.graphql) |
| `adultEducation.longCourseFollowUp` | Satisfaction and job match after long courses | [LongCourseFollowUp](../../examples/LongCourseFollowUp.graphql) |
| `higherEducation.studentPressures` | Financial and social circumstances in 2007 | [StudentPressures](../../examples/StudentPressures.graphql) |
| `higherEducation.courseCredits` | All credits completed by study mode in 2010 | [CourseCredits](../../examples/CourseCredits.graphql) |
| `researchAndDevelopment.researchResources` | Research staff and full-time equivalents | [ResearchResources](../../examples/ResearchResources.graphql) |
| `taxation.reportedPayroll` | Central government wages and withholding | [ReportedPayroll](../../examples/ReportedPayroll.graphql) |
| `publicOpinion.mayResponses` | Preference and non-contact shares in May | [MaySurveyResponses](../../examples/MaySurveyResponses.graphql) |
| `economy.historicalOutput` | GDP levels, volume and growth in the 1995 framework | [HistoricalOutput](../../examples/HistoricalOutput.graphql) |
| `agriculture.dairyAndEggs` | Milk deliveries, egg production and wholesale receipts | [DairyAndEggs](../../examples/DairyAndEggs.graphql) |
| `debtEnforcement.refundSeizures` | April decisions and amounts seized in Stockholm County | [RefundSeizures](../../examples/RefundSeizures.graphql) |
| `housing.buildingPermits` | Registrations and the processing time sample in Umeå | [BuildingPermitTimes](../../examples/BuildingPermitTimes.graphql) |
| `housing.localDwellingStock` | Rental and cooperative dwellings in Umeå | [LocalDwellingStock](../../examples/LocalDwellingStock.graphql) |
| `transport.localFleet` | Electric and petrol passenger cars in Umeå | [LocalFleet](../../examples/LocalFleet.graphql) |

## Temperatures, education and household finances

Each field below accepts `year` under `sweden`. The examples include a Swedish discovery phrase. Use the measure’s `classifications` for exact category labels.

| Annual field | Scope | Example |
| --- | --- | --- |
| `weather.julyTemperatures` | Station means in °C. Select other months with `monthlyAirTemperature`. | [Air temperatures](../../examples/StationTemperatures.graphql) |
| `business.foodServiceEntries` | Gothenburg register entries by activity or audience at retrieval in 2026 | [Food and drink](../../examples/FoodServiceRegisters.graphql) |
| `housing.evictionActivity` | Applications, completions and people at risk in Stockholm municipality | [Evictions](../../examples/EvictionActivity.graphql) |
| `housing.rentRevision` | Revised monthly rent and its margin in SEK | [Rent](../../examples/RentRevision.graphql) |
| `incomeSupport.decemberInjuryRecipients` | December recipients of yrkesskadelivränta by sex | [Injury insurance](../../examples/OccupationalAnnuities.graphql) |
| `adultEducation.courseEntrants` | Higher vocational course starts with random rounding | [Vocational courses](../../examples/VocationalCourses.graphql) |
| `adultEducation.drivingInstructorOutcomes` | Graduating cohort by end year, followed for one year | [Graduate outcomes](../../examples/DrivingInstructorOutcomes.graphql) |
| `adultEducation.trainingSchedule` | Staff training during working hours | [Training](../../examples/TrainingSchedule.graphql) |
| `education.schoolSupport` | Teacher assessments of pupil health staff access in 2018 | [Teacher survey](../../examples/TeacherAssessments.graphql) |
| `work.payByQualification` | Median monthly pay by educational attainment | [Pay](../../examples/PayByQualification.graphql) |
| `work.studentUnemployment` | Fourth-quarter unemployed people and the full-time student subset, in thousands | [Unemployment](../../examples/StudentUnemployment.graphql) |
| `work.availableWorkers` | People outside the labour force who wanted and could take work | [Work availability](../../examples/AvailableWorkers.graphql) |
| `work.weeklyAbsence` | People and hours lost to illness in the reference week | [Absence](../../examples/WeeklyAbsence.graphql) |
| `taxation.taxCapacity` | National tax base and tax capacity per resident | [Tax](../../examples/TaxCapacity.graphql) |
| `householdEconomy.householdPurchases` | Food and cars at current prices in historical accounts | [Consumption](../../examples/HouseholdPurchases.graphql) |
| `economy.housingInvestment` | First-quarter dwelling investment at current and 2013 prices | [Investment](../../examples/HousingInvestment.graphql) |
| `economy.historicExpenditure` | GDP in millions and GDP per person in thousands of 1991 kronor | [Historical accounts](../../examples/HistoricExpenditure.graphql) |

## Water, employment, housing and public institutions

The examples start with `discover`. Use the returned concept and path to locate the measure. For each measure, `classifications` returns the exact labels accepted by `findSeries`.

| Field under `sweden` | Selection or interpretation | Example |
| --- | --- | --- |
| `water.monthlyRiverFlow` | Select `station` and `month`. Values are monthly means in m³/s. | [River gauges](../../examples/MonthlyStreamflow.graphql) |
| `environment.waterMonitoringNetwork` | Use 2026 for registered site counts in four programmes. | [Monitoring programmes](../../examples/MonitoringProgrammes.graphql) |
| `work.recruitmentSuccess` | Select outcome, workplace group, statistic and quarter. The survey asks about the preceding six months. | [Hiring targets](../../examples/HiringTargets.graphql) |
| `work.openingsByAvailability` | Immediate openings are part of the fourth-quarter total. | [Job openings](../../examples/ImmediateOpenings.graphql) |
| `work.industryWorkVolume` | Each unit represents 10,000 hours per week. | [Weekly hours](../../examples/WeeklyLabourVolume.graphql) |
| `publicOpinion.libraryUncertainty` | The uncertainty of the survey shares is expressed in percentage points. | [Library assessments](../../examples/LibrarySurveyUncertainty.graphql) |
| `researchAndDevelopment.researchWorkBySex` | Work at higher education institutions in full-time equivalents. | [Research time](../../examples/UniversityResearchWork.graphql) |
| `researchAndDevelopment.publicResearchOrders` | Commissioned research in millions of kronor by objective. | [Research purposes](../../examples/PublicResearchObjectives.graphql) |
| `researchAndDevelopment.historicalResearchByPerformer` | In-house research by sector through 2017. | [Research performers](../../examples/SectorResearchCosts.graphql) |
| `housing.apartmentAccountsByOwner` | Select owner, accounting item and statistic. Check which floor area the denominator covers. | [Apartment finances](../../examples/ApartmentFinances.graphql) |
| `economy.productivityContributions` | Contributions to growth in gross output and value added in percentage points, 1993–2013. | [Industry productivity](../../examples/IndustryProductivity.graphql) |
| `elections.regionalAssignments` | Assignments by governing body. One person may hold more than one assignment. | [Regional bodies](../../examples/RegionalPoliticalBodies.graphql) |
| `elections.youngMemberTerms` | Members aged 18–29 elected to parliament. Use the final year of the term. | [Parliamentary terms](../../examples/YoungMemberTerms.graphql) |

## Sunshine, living conditions and economic indicators

Each example uses a Swedish search term in `discover`. The English field names and classification labels work independently of the original table identifiers.

| Field under `sweden` | Selection or interpretation | Example |
| --- | --- | --- |
| `weather.sunshineHours` | Select `station` and `period`. Periods are month names or `Full year`. | [Station coverage](../../examples/SunshineByStation.graphql) |
| `economy.consumerInflationByPurpose` | Choose `index`, `category`, `statistic` and `month`. Changes are percentages, weights are per thousand and the index base is 2020. | [December inflation](../../examples/DecemberPriceChanges.graphql) |
| `economy.historicalTradePrices` | Annual all-product import and export indices with 1968 as 100. | [Trade prices](../../examples/IndustrialPrices.graphql) |
| `economy.producerInvestment` | Gross fixed capital formation at current prices in millions of kronor. | [Goods and services](../../examples/ProducerInvestment.graphql) |
| `housing.houseReassessment` | Use 2024 for both the prior and revised values. | [House values](../../examples/HouseReassessment.graphql) |
| `householdEconomy.selfSufficiency` | Count and percentage at ages 20–64. Use `selfSufficiencyByEducation` to change the population. | [Income threshold](../../examples/IncomeThreshold.graphql) |
| `education.graduateTransitions` | The year selects an upper secondary graduation cohort. Follow-up windows are cumulative. | [Higher education entry](../../examples/GraduateTransitions.graphql) |
| `demography.populationAndArea` | National population, land area and published density. | [Residents per square kilometre](../../examples/PopulationAndArea.graphql) |
| `migration.asylumByHalf` | Applicants in each half year. For a single citizenship use `asylumByCitizenship`. | [Half years](../../examples/HalfYearAsylum.graphql) |
| `disabilitySupport.activityPlanning` | Percentage of participants with a plan, documented participation or individual goals. | [Daily activities](../../examples/DailyActivityPlans.graphql) |
| `governmentAccounts.purchasedCare` | Each purchase share uses the costs of its own service as denominator. | [Service purchases](../../examples/ServicePurchases.graphql) |

## Calendar dates, reporting weeks and income windows

Each path under `sweden` returns a measure. Query its `classifications` to see available labels. Use those labels in the corresponding `sweden.findSeries` selection. The year in `fact(year: …)` has the meaning below.

| Measure | Selection fields | Time basis |
| --- | --- | --- |
| `householdEconomy.dailySpendingByPurpose` | `purpose`, `prices`, `calendarDate` | Same month and day across years, for example `"February 29"` |
| `householdEconomy.dailySpendingByDurability` | `category`, `prices`, `calendarDate` | Calendar date in current or 2025 prices |
| `householdEconomy.twoYearIncomeBands` | `income`, `band`, `statistic` | Second year of two consecutive years |
| `health.weeklyRsvByAge` | `grouping`, `statistic`, `age`, `week` | ISO week-year, with weeks labelled `"W01"` through `"W53"` |
| `health.weeklyRespiratoryOutcomesBySex` | `infection`, `outcome`, `sex`, `week` | ISO week-year for influenza or COVID-19 |
| `incomeSupport.disabilityRecipientsByLevel` | `benefit`, `month`, `sex`, `level`, `statistic` | [Monthly recipient counts](../../examples/BenefitLevels.graphql) |
| `work.quarterlyWorkStudyStatus` | `indicator`, `statistic`, `sex`, `age`, `quarter` | [Quarterly estimate or year-on-year change](../../examples/YouthWorkStudy.graphql) |
| `business.enterprisesByWorkforce` | `classification`, `industry`, `employees` | [Business register year](../../examples/BusinessWorkforce.graphql) |
| `elections.parliamentaryTermsByParty` | `sex`, `party`, `outcome`, `statistic` | [Year the term ended](../../examples/ParliamentaryTerms.graphql) |

See also [gross sickness days](../../examples/SicknessBySex.graphql), [satisfaction scores](../../examples/SatisfactionScores.graphql), [unemployment duration](../../examples/JoblessDuration.graphql) and [land used for recreation](../../examples/LeisureLand.graphql).

## Station years, trade partners and cohorts

Use these paths under `sweden` to inspect definitions. Under `sweden.findSeries(selection: …)`, the same paths take the listed filters. Omit a filter to browse matching series.

| Measure | Selection fields | Interpretation |
| --- | --- | --- |
| `weather.dailyMeanTemperature` | `station`, `statistic` | Lowest or highest daily mean in °C, or number of days below 0 °C or at least 20 °C |
| `landUse.newShoreBuildings` | `building`, `water`, `area` | New buildings within 100 metres of sea or inland water |
| `economy.monthlyPartnerTrade` | `partner`, `flow`, `month` | Imports or exports in thousands of SEK |
| `finance.corporateBorrowing` | `industry`, `size`, `statistic`, `month` | Non-financial firms across all interest fixation periods |
| `familySupport.monthlyParentalBenefit` | `month`, `sex`, `level`, `statistic` | Recipients, net days or payments in thousands of SEK |
| `migration.employmentAfterArrival` | `age`, `sex`, `group`, `statistic` | Employment in the year after first registration, indexed by arrival year |
| `demography.deathsByWeek` | `edition`, `age`, `sex`, `week` | ISO week within the selected publication period |

[Weekly deaths](../../examples/WeeklyDeaths.graphql), [public employment](../../examples/PublicEmployment.graphql), [housing conversions](../../examples/HousingConversions.graphql), [arts programme completions](../../examples/ArtsCompletions.graphql) and [parental benefits](../../examples/ParentalBenefitMonths.graphql) include Swedish search terms for discovery.

## Weekly consumption and reporting periods

Each row names a measure under `sweden`. Use the same path under `findSeries(selection: …)` with the listed filters. The measure’s `classifications` supply the available values.

| Measure | Selection fields | Time basis |
| --- | --- | --- |
| `householdEconomy.weeklySpendingByPurpose` | `purpose`, `statistic`, `week` | ISO week-year, `W01` to `W53` where available |
| `householdEconomy.weeklySpendingByDurability` | `durability`, `statistic`, `week` | Same ISO week across years |
| `adultEducation.folkSchoolDestinations` | `followUp`, `sex`, `age`, `birthplace`, `disability`, `statistic` | Year of qualification, with one to three years of follow-up |
| `immunisation.hpvByBirthYear` | `doseAndSex`, `birthYear` | Observation year, with birth year as a separate filter |
| `medicineSupply.dentalAntibioticSeasons` | `medicine` | 1 December through 30 November, indexed by ending year |
| `healthEquity.bodyMassBySex` | `weight`, `statistic`, `sex` | Four-year survey window indexed by ending year |
| `transport.registrationsAndEmissions` | `fuel`, `statistic` | Calendar year from 2020 |

[Dental antibiotic use](../../examples/DentalAntibioticYear.graphql), [IT purchases](../../examples/FirmsAndTechnology.graphql), [housing costs](../../examples/SurveyHousingPressure.graphql) and [share portfolios](../../examples/OwnershipByIncome.graphql) show annual views alongside discovery.

## Employment, education, credit and public opinion

| Field under `sweden` | Returned facts |
| --- | --- |
| [`work.unusedCapacity(year:)`](../../examples/UnusedCapacity.graphql) | Underemployed people aged 15–74 in thousands and potential extra weekly hours in millions. |
| [`work.overtimeAtWork(year:)`](../../examples/OvertimeCompensation.graphql) | Compensated and uncompensated overtime in thousands of hours in the reference week. |
| [`work.firstQuarterHiring(year:)`](../../examples/RecruitmentRates.graphql) | First-quarter recruitment and vacancy rates in the business sector. |
| [`work.employmentConditions(year:)`](../../examples/EmploymentConditions.graphql) | Employment conditions in the 2024 survey. The example also queries reported threats and violence. |
| [`adultEducation.graduateSurvey(year:)`](../../examples/GraduateSurvey.graphql) | Graduate population, employment share and margin by follow-up year. |
| [`higherEducation.professionalDegrees(year:)`](../../examples/ProfessionalDegrees.graphql) | Engineering and medical degrees by academic end year. |
| [`commerce.firstQuarterServices(year:)`](../../examples/ServiceBalance.graphql) | Exports, imports and published service balance in millions of kronor. |
| [`finance.decemberLoanRates(year:)`](../../examples/LoanRates.graphql) | Interest rates on outstanding household and company loans. |
| [`digital.dataTransactions(year:)`](../../examples/DataTransactions.graphql) | Enterprise shares buying or selling access to big data in 2019. |
| [`elections.parliamentComposition(year:)`](../../examples/NewParliament.graphql) | Women’s and men’s shares of seats after elections through 2022. |
| [`publicOpinion.preferenceParticipation(year:)`](../../examples/PreferenceParticipation.graphql) | Shares of women and men aged 18–34 stating a preference in the May sample through 2010. |
| [`agriculture.southernPlainsEquipment(year:)`](../../examples/FarmMachinery.graphql) | Tractors and combine harvesters in the southern plains of Götaland. |
| [`agriculture.historicalFarmOutput(year:)`](../../examples/HistoricalFarmOutput.graphql) | Crop and animal output at basic prices in millions of kronor through 2007. |
| [`transport.registrationEvents(year:)`](../../examples/VehicleRegistration.graphql) | Certified scrappage and personal plate rights, including renewals. |
| [`debtEnforcement.vehicleTaxDebt(year:)`](../../examples/VehicleDebts.graphql) | Vehicle tax cases with a known municipality and the amount owed in kronor. |

## Election surveys, work, transport and public records

| Field under `sweden` | Returned facts |
| --- | --- |
| [`elections.parliamentarySurvey(year:)`](../../examples/ParliamentarySurvey.graphql) | Turnout estimate, margin and sample size for Swedish citizens aged 18–24 registered in Sweden. |
| [`publicAdministration.inquiryDocuments(year:)`](../../examples/InquiryDocuments.graphql) | Published committee directives and the supplementary subset. |
| [`transport.maritimeCredentials(year:)`](../../examples/MaritimeCredentials.graphql) | Valid merchant certificates and issued watercraft permits in the register snapshot. |
| [`debtEnforcement.restructuringDecisions(year:)`](../../examples/RestructuringDecisions.graphql) | Debt restructuring grants to women and men. Unspecified sex is selectable in `restructuringOutcomes`. |
| [`debtEnforcement.attachmentAllowances(year:)`](../../examples/AttachmentAllowances.graphql) | Historical monthly amounts for a single adult and for a couple in kronor. |
| [`incomeSupport.sicknessAtWork(year:)`](../../examples/SicknessAtWork.graphql) | Population, new spells per thousand people and average sickness days. |
| [`work.quarterlySickness(year:)`](../../examples/QuarterlySickness.graphql) | Fourth-quarter sick days and cases per employee. |
| [`business.industrialOrderBook(year:)`](../../examples/IndustrialOrderBook.graphql) | December orders and turnover indices at constant prices. |
| [`tourism.summerLodging(year:)`](../../examples/SummerLodging.graphql) | July beds, guest nights and bed occupancy through 2021. |
| [`governmentAccounts.socialFundBudget(year:)`](../../examples/SocialFundBudget.graphql) | December inflows, outflows and balance in millions of kronor. |

For a specific month, rate or monitoring programme use [RoadPricing](../../examples/RoadPricing.graphql) or [SurveySites](../../examples/SurveySites.graphql). Both use the typed selectors under `sweden.findSeries`.

## Heritage, directories, housing and national statistics

| Field under `sweden` | Meaning |
| --- | --- |
| [`culture.heritageCoverage(year:)`](../../examples/HeritageCoverage.graphql) | Count distinct properties with `sites` and mapped parts with `parts`. Select a property via `worldHeritageInventory`. |
| [`culture.regionalArt(year:)`](../../examples/RegionalArt.graphql) | Regional collection size, prints and paintings. Select other forms with `artInventory`. |
| [`health.careLocations(year:)`](../../examples/CareLocations.graphql) | Hospital and primary care listings in Västra Götaland. |
| [`business.innovationLocations(year:)`](../../examples/InnovationLocations.graphql) | Incubators and science parks in Västra Götaland. |
| [`housing.flatConstruction(year:)`](../../examples/FlatConstruction.graphql) | All flats in multi-dwelling buildings, the 1961–1980 cohort and its percentage. |
| [`finance.sectorBalanceSummary(year:)`](../../examples/SectorBalanceSummary.graphql) | Domestic net transactions and closing position, in millions of kronor. |
| [`economy.priceBaseAmounts(year:)`](../../examples/PriceBaseAmounts.graphql) | Ordinary and enhanced price base amounts in kronor. |
| [`publicAdministration.innovationPractice(year:)`](../../examples/InnovationPractice.graphql) | Organisations working systematically, workplaces reporting activity, workplace share and margin. |
| [`demography.vitalRates(year:)`](../../examples/VitalRates.graphql) | Crude birth and death rates per thousand residents. |

The [location query](../../examples/WestSwedenLocations.graphql) uses `findSeries` and pages through `locations`. The selectors `tourism.visitorBusinessListings`, `health.careSiteListings` and `business.innovationSiteListings` accept `area` and `feature`. Heritage polygons supply counts only.

## Energy, research, trade and households

Annual views below take `year` under `sweden`. Use the measure’s `classifications` to change the population, period or statistic in a selection.

| Example | Annual view or measure | Scope |
| --- | --- | --- |
| [Reserve energy](../../examples/ReserveEnergy.graphql) | `energy.reserveEnergy` | SE3 automatic restoration. Use `activatedReserves` for all four zones, reserve types, directions and reported hours. |
| [Electricity balance](../../examples/ElectricityBalance.graphql) | `energy.historicalEnergyBalance` | Selected flows by carrier and quarter in TJ, 1984–2009. |
| [Dental allowance](../../examples/DentalAllowance.graphql) | `health.dentalAllowance` | Two years ending in June. `dentalAllowanceUse` supports income group, age and sex. |
| [Child allowance](../../examples/ChildAllowanceChange.graphql) | `familySupport.childAllowanceChange` | December births. `allowancePayeeByBirthMonth` covers the other birth months. |
| [Trade prices](../../examples/TradePrices.graphql) | `economy.tradePrices` | December change from a year earlier. `monthlyMarketPrices` also provides indices and monthly changes. |
| [Trade volume](../../examples/TradeVolume.graphql) | `commerce.tradeVolume` | Fourth-quarter index with 2015 equal to 100. Use `monthlyTradeVolume` or `quarterlyTradeVolume` for other periods. |
| [Online turnover](../../examples/OnlineTurnoverShare.graphql) | `digital.onlineTurnoverShare` | Sales through the web or electronic data interchange, with a margin in percentage points. |
| [National interests](../../examples/DesignatedInterests.graphql) | `landUse.designatedInterests` | Hectares of land in 2014. `interestAreas` also includes water in the combined surface. |
| [Research spending](../../examples/UniversitySpending.graphql) | `researchAndDevelopment.universitySpending` | National spending in million SEK. Filter by institution and field in `universityCostsByField`. |
| [Commissioned research](../../examples/ResearchPurpose.graphql) | `researchAndDevelopment.agencyResearchPurpose` | Internal and external spending by government agency and purpose, 2005–2017. |
| [Research work](../../examples/UniversityResearchTime.graphql) | `researchAndDevelopment.universityResearchTime` | Full-time equivalents and margin. Use `academicWorkAllocation` for tasks and working time shares. |
| [Households](../../examples/HouseholdBreakdown.graphql) | `housing.householdBreakdown` | National register totals. Use `householdsByYoungest` for the age of the youngest child. |
| [Apartment survey](../../examples/ApartmentMeasurements.graphql) | `housing.apartmentMeasurements` | Sample size and living area per dwelling in the construction price survey. |
| [New citizens](../../examples/NewCitizens.graphql) | `migration.newCitizens` | Published 2025 total and counts by sex. `newCitizensByOrigin` selects prior citizenship and part of the year. |

## Pay, household budgets, tax and health

The paths below start at `sweden`. Annual views take `year`. For exact selections, use the labels returned by the measure’s `classifications` field.

| Example | Annual view or measure | Interpretation |
| --- | --- | --- |
| [Salary distribution](../../examples/SalaryDistribution.graphql) | `work.detailedSalaryDistribution` | Select a percentile or its confidence margin by occupation and sex. |
| [Private pay](../../examples/PrivatePay.graphql) | `work.privatePay` | `privateSalariedPay` uses SEK per month and `privateHourlyPay` uses SEK per hour. |
| [Public pay](../../examples/PublicBasePay.graphql) | `work.publicBasePay` | Central government means. Use `occupationBasePay` to choose the employer sector and occupation. |
| [Payroll](../../examples/NationalPayroll.graphql) | `work.nationalPayroll` | Wages and withheld tax in billion SEK. Use `annualPayrollByCounty`, `annualPayrollByIndustry` or `annualPayrollBySector` for detail. |
| [Classifications](../../examples/ClassificationDepth.graphql) | `work.occupationCategories`, `business.industryCategories`, `education.studyFieldCategories`, `education.qualificationCategories` | Count codes within one hierarchy level. |
| [Household budget](../../examples/HouseholdBudget.graphql) | `householdEconomy.householdBudget` | Survey means per household. Choose household type in `budgetByHousehold` or housing tenure in `budgetByTenure`. |
| [Personal taxes](../../examples/PersonalTaxes.graphql) | `taxation.personalTaxes` | National amounts in million SEK. `taxesByAge` and `reductionsByAge` include overlapping age bands. |
| [Regional finances](../../examples/RegionalFinances.graphql) | `governmentAccounts.regionalFinances` | National sums for regional authorities. Use `annualOperatingResults` to select the accounting scope. |
| [Medicine safety](../../examples/SafetyLetters.graphql) | `medicineSupply.safetyLetters` | Listed letters, products and distinct links as of retrieval. |
| [Reported cases](../../examples/ReportedCases.graphql) | `health.campylobacterOrigins` | Human cases by place of infection in 2010–2019. `campylobacterCases` remains a separate series from the notification statistics. |

## Households, education and tourism

Each annual view below accepts `year`. The measures alongside it expose `classifications` and support exact filters in `findSeries` and `compare`.

| Example | Annual view under `sweden` | Measures and scope |
| --- | --- | --- |
| [Hotel seasons](../../examples/HotelSeason.graphql) | `tourism.hotelSeason` | `monthlyLodging` selects accommodation, calendar month and metric. |
| [Employment](../../examples/HouseholdEmployment.graphql) | `work.householdEmployment` | `householdLabourStatus` includes partnership, children, status, statistic, survey basis and period. `childhood.employmentByYoungestChildPeriod` selects the youngest child’s age. |
| [Separation](../../examples/ChildSeparation.graphql) | `childhood.childSeparation` | `separationByAgeRange` gives affected children, group size and percentage. `separationByFamily` adds household composition. |
| [Reception cohort](../../examples/SettlementWork.graphql) | `migration.settlementWork` | `settlementWorkByEducation` and `settlementWorkByAge` distinguish reception year from employment year. |
| [Doctoral careers](../../examples/DoctoralWork.graphql) | `higherEducation.doctoralWork` | `doctoralActivity` selects cohort, field, sex and main activity. |
| [New dwellings](../../examples/NewDwellingSize.graphql) | `housing.dwellingSize` | `newDwellingLayouts` reports dwelling counts, shares and mean floor area. |
| [Historical trade](../../examples/HistoricalGoodsTrade.graphql) | `commerce.historicalGoodsTrade` | `productTradeHistory` reports imports and exports. Product divisions include the narrower groups. |

In labour survey filters, `basis` distinguishes `Revised` from `Through 2020`. The `period` options include `Annual`, quarters such as `Q1` and month names such as `January`. The available combinations vary by measure. For revised annual rates by youngest child, use `childhood.employmentByYoungestChild`. For revised annual hours, use `work.hoursByYoungestChild` or `work.hoursByChildren`.

[TrailAccess](../../examples/TrailAccess.graphql) queries two local directories by area and feature. The `locations` connection returns WGS84 points, snapshot date and listing count.

## Education, services, construction and wildlife

Each view takes `year: Int!`. For more detail, pass its measure under the same subject in `sweden.findSeries(selection:)`. Use `classifications` on the measure for exact choices.

| View under `sweden` | Measure | Scope |
| --- | --- | --- |
| `adultEducation.graduateEmployment` | `activityBeforeTraining`, `activityAfterTraining` | Graduates and shares mainly working, by follow-up year |
| `digitalInclusion.onlineForms` | `onlineGovernmentActivities` | People aged 16–74 downloading forms, with survey margin |
| `environment.boardProduction` | `constructionFactors` | Typical and conservative production factors for particle board |
| `marineWildlife.sealSamples` | `wildlifeSurveyRecords` | Grey, harbour and ringed seal samples by visit year |
| `landUse.settlementPopulation` | `urbanRuralPopulation` | Residents inside and outside statistical localities |
| `business.serviceMargins` | `serviceIndustryRatios` | Lower quartile, median and upper quartile of operating margins |
| `agriculture.livestockTotals` | `livestockNumbers` | National cattle, sheep and pig counts through 2007 |

Use `householdEconomy.spendingByIncome` with `income`, `category` and `statistic` to compare income deciles. For household composition use `spendingByFamily`. [Coverage and licences](coverage.md#education-climate-factors-and-wildlife-surveys) lists year and unit constraints.

## Fuels, insurance and household income

The annual views below take `year: Int!`. For monthly measures, select one month to compare across years. Use the same subject and the measure in the second column under `sweden.findSeries(selection:)`.

| View under `sweden` | Measure | Scope |
| --- | --- | --- |
| `energy.decemberFuelDeliveries` | `marketFuelDeliveries` | Low-blend petrol and diesel in cubic metres from December 2023. |
| `incomeSupport.housingReviews` | `housingAllowanceReviews` | Households and expected repayment share by year of review. |
| `incomeSupport.occupationalAbsence` | `sicknessByOccupation` | New sickness spells per thousand workers and mean days per worker. |
| `incomeSupport.decemberAnnuities` | `olderCohortAnnuities` | Recipients and payments in thousands of SEK for people born before 1938. |
| `incomeSupport.decemberCareAllowance` | `careSupplementLevels` | Children and recipients across all extra cost supplement levels under the former rules. |
| `personalAssistance.firstAwardsBySex` | `assistanceGrantsBySex` | First assistance awards in the calendar year by sex. |
| `householdEconomy.disposableIncomeShares` | `historicalIncomeConcentration` | Shares of equivalised disposable income going to the top tenth and top percentile under the housekeeping unit definition. |

### Other selectors

- `nature.invasiveSpeciesDistribution` accepts `species` or `scientificName`. The value counts features in the 2019 report.
- `business.perceivedRisks` and `business.riskResponses` distinguish reported risks from actions taken. Choose `wave`, `risk`, `industry`, `size` and `statistic`.
- `adultEducation.trainingModules` groups courses by programme title and counts distinct module titles. The count ignores case and repeated whitespace.
- `digital.aiTechniques` uses `technique`, `group` and `statistic`. See [survey coverage](coverage.md#fuel-business-surveys-social-insurance-and-biodiversity) for rounding and imputation.

## Registration, surveys and annual comparisons

Each annual view below accepts `year: Int!`. Use the corresponding measure in `sweden.findSeries(selection:)` to change a classification or inspect uncertainty.

| Annual view under `sweden` | Measure | Interpretation |
| --- | --- | --- |
| `studentFinance.studyRegistration` | `studyLevelAnnualRegistration` | People receiving aid for studies in Sweden in the calendar year. Registration refers to the population register. |
| `studentDebt.openingDebtByRegistration` | `studentDebtRegistration` | Borrowers on 1 January. Select an obligation category to distinguish repayment status. |
| `elections.europeanParticipation` | `europeanTurnoutByAge` | Turnout among Swedish citizens registered in Sweden in 2004, 2009 and 2014. Age bands overlap. |
| `transport.decemberRegistrations` | `carRegistrationsByMonth` | Newly registered passenger cars in December and percentage change since the preceding December. |
| `propertyMarket.holidayHomesSold` | `holidayHomeSales` | Number of sales and mean purchase price in thousands of SEK. |
| `landUse.transportFootprint` | `transportLandArea` | Road and railway area in hectares in each survey year. |
| `finance.decemberDebtHoldings` | `nonresidentDebtHoldings` | Market and nominal valuations of the same SEK-denominated holdings in millions of SEK. |

County survey measures distinguish estimates, confidence limits and response counts. The year on `livingHabits.sedentaryLeisureByCounty` ends a four-year window. On `environmentalHealth.infantHouseholdSmoking` it identifies the birth cohort.

## Trade, employment and reporting periods

| Field under `sweden` | Selection and interpretation |
| --- | --- |
| `commerce.goodsByPartner` | Select `partner`, `commodity` and `statistic`. Weights use tonnes and values use thousand SEK. |
| `commerce.productsByPartner` | Select `product`, `partner` and `statistic` for the separate product classification. |
| `economy.industryProduction(year:)` | Output, intermediate consumption and value added for market and own-use producers at current prices in million SEK. |
| `business.publicCompanyTurnover(year:)` | Municipal, regional and state ownership in million SEK. |
| `work.annualYouthAge` | Select `age`, `status`, `statistic` and `sex`. Use `work.youthExclusion(year:)` for the 15–24 totals. |
| `studentDebt.reducedPayments` | Select `loan`, `reason` and `sex` for people with a reduction on 31 December. |
| `medicineSupply.dentalPrescriptionsByMonth` | Select `medicine` and `month`. The quarter measure uses `quarter` values Q1–Q4. |
| `maternalHealth.infantMortalityRates(year:)` | Cumulative first-day, first-week and first-year deaths per 1,000 live births. |
| `schoolLife.schoolEnjoymentByCounty` | Select `county`, `answer`, `age` and `sex`. |
| `adultEducation.learnerParticipation` | Select `sex` and `studyPath` for historical estimates of participants learning Swedish. |

## Business, health and education selections

| Question | Measure or annual field under `sweden` | Selection |
| --- | --- | --- |
| How is district heat produced? | [`energy.districtHeatingMethods`](../../examples/HeatAndPower.graphql) | Production method and flow. Select district heat output to compare methods in MWh |
| How do study circles meet? | [`adultEducation.studyFormats`](../../examples/LearningAndLibraries.graphql) | Activity, format and statistic. Events, hours and participants have different units |
| How do residents rate library services? | [`publicOpinion.cultureAccessByBackground`](../../examples/LearningAndLibraries.graphql) | Question, respondent group and statistic. Ratings use percent and uncertainty uses percentage points |
| Where was school aid withdrawn for absence? | [`studentFinance.schoolAidWithdrawals`](../../examples/CountyParticipation.graphql) | School, county of residence, sex and statistic, by academic year ending in the selected year |
| How many municipalities joined the care survey? | [`elderCare.countySurveyCoverage`](../../examples/CountyParticipation.graphql) | County and statistic. Use the same year when reading `countyAntibiotics` |
| How many people are satisfied at work? | [`work.workingConditionsByIndustry`](../../examples/JobQuality.graphql) | Question, sex, industry and statistic. The confidence interval half-width uses percentage points |
| How did crop yields vary? | [`agriculture.cropYieldHistory`](../../examples/ProductionAreas.graphql) | Production area and crop. Use the published Swedish area names |
| How many students received aid abroad? | [`studentFinance.overseasAid`](../../examples/OverseasAid.graphql) | Two half-year counts. Use `studyRegionsByHalf` for region, education, study type, sex and half |
| How common was antibiotic use in care homes? | [`elderCare.countyAntibioticPrevalence`](../../examples/CareSurvey.graphql) | County and statistic. Select share, confidence limits, treated residents or residents surveyed |
| Which firms use AI or cloud services? | [`digital.aiByWorkforce` and `enterpriseTools`](../../examples/EnterpriseAdoption.graphql) | Employee band, question or service and statistic. Shares use percent and margins use percentage points |
| How active are residents? | [`livingHabits.countyActivity`](../../examples/CountyExercise.graphql) | County, response, statistic and sex. Four-year survey windows by ending year |
| How many people report difficulties? | [`healthEquity.limitationsByAge`](../../examples/EverydayLimitations.graphql) | Difficulty, age, sex and statistic. Choose Responses for sample size |
| What financial pressures do households report? | [`socialConditions.countyHardship`](../../examples/HouseholdPressure.graphql) | County, response, statistic and sex |
| How often are patients readmitted? | [`hospitalCare.substanceReadmissions`](../../examples/RepeatAdmissions.graphql) | County, diagnosis, sex and age. Readmission within the same calendar year |
| What languages did pupils study? | [`education.schoolLanguageChoices`](../../examples/SchoolLanguageChoice.graphql) | Course, management, profile, language, grade and sex |
| Where are schools and accessible parking? | [`education.educationLocations` and `transport.parkingLocations`](../../examples/SchoolAndParkingMaps.graphql) | Area and feature, then `locations` for coordinates |
| How have prices and construction changed? | [`propertyMarket.quarterlyHouseSales` and `housing.quarterlyBuildingActivity`](../../examples/PropertyAndConstruction.graphql) | Hold the quarter fixed, and check units before comparing levels |
| What do municipal services cost? | [`publicAdministration.localAudit` and `commercialServiceCost`](../../examples/MunicipalServiceCosts.graphql) | Parts per thousand of costs and SEK per resident, respectively |

## Discovery limits

A request can read the entire concept map with `related` and `measures`, list the subjects and follow up to 100 additional links. The graph counts repeated links each time it traverses them. If a query returns `PAGE_BUDGET_EXCEEDED`, filter `sweden.concepts` by topic or request the next level of related concepts separately. Each portal record may lead to more than one concept.

## Facts and readings

`StatisticalSource.retrieved` gives the UTC retrieval date for an input. Older inputs without a separate date inherit the catalogue date in `coverage.retrieved`. Observation years describe the reporting period.

Annual facts cover calendar years within 1950–2026. Actual coverage varies. Inspect `status`, `reason`, `ruleVersion` and `evidence` to understand how a value was chosen. Only AVAILABLE has a selected observation. NO_OBSERVATION has no numeric evidence. CONFLICT retains comparable observations and leaves the value, source and reason null. The Evidence example shows two publications of the same Swedish emissions inventory. They count once.

Use `StatisticalSeries.fact(year: ...)` for the reviewed decision on any integrated series. The existing `at`, `observations` and `sweden.compare` fields retain individual published series and flags. These can be useful for inspecting the original number.

## Periods and classification choices

| GraphQL field | Interpretation of `year` |
| --- | --- |
| `energy.householdElectricityPrices`, `businessElectricityPrices`, `householdGasPrices`, `businessGasPrices` | `half` selects January–June (`H1`) or July–December (`H2`). Use the consumption band and price component for the chosen customer group |
| `finance.portfolioDestinations`, `portfolioInvestors`, `foreignDebtCurrencies`, `foreignDebtIssuers` | `half` selects the midyear or year-end balance. Some years have only H2 |
| `energy.energyFlowsByQuarter`, `energyConversionByQuarter` | Historical quarterly balances in TJ. Use the same quarter, carrier and flow for comparisons |
| `studentFinance.halfYearFinanceLevelAge`, `aidByBackground` | Select `halfYear` using `H1` for January–June or `H2` for July–December. Take-up covers H2 only |
| `finance.listedEquities`, `shareholderParticipation` | End of the chosen `month`, June or December |
| `work.industryTraining`, `courseDuration` | Six months through the selected `endMonth` |
| `health.reportedInfections` | Calendar year of notification |
| `health.mentalHealthWindows`, `livingHabits.activityWindows` | Last year of a four-year survey period. Select share, confidence limit or responses |
| `health.infantMortalityWindows`, `vascularIncidenceWindows` | Last year of a five-year reporting period |
| `economy.quarterlyGrowth`, `earlyOutputGrowth`, `quarterlyExpenditure`, `quarterlyCapitalFormation` | Select `quarter` from `Q1` through `Q4`. Each series returns the chosen quarter for each calendar year |
| `publicSafety.justiceConfidenceMargins`, `elderCare.careExperienceMargins` | Survey year of the corresponding estimate. Match classifications in the measure without the `Margins` suffix |
| `energy.monthlyGeneration`, `monthlyPowerUse`, `biddingZonePower` | Calendar year of the selected month. Zone consumption includes modelled values |
| `transport.monthlyVehicleRegister`, `monthlyCarRegistrations` | Calendar year of the selected month. Registrations and deregistrations count flows |
| `economy.monthlyConsumerPrices` | Month within the year. Annual change uses the same month a year earlier |
| `finance.monthlyLoanRates`, `commerce.monthlyGoodsTrade`, `work.monthlyJoblessness` | Calendar year of the chosen month. Select agreement, adjustment or statistic as applicable |
| `weather.dailyPrecipitation`, `snowDepth` | Year of the representative precipitation day or snow observation. Check `Observed days` |
| `schoolLife.pupilStressShare`, `pupilLongTermConditions` | Ending year of the surveyed school year |
| `elections.firstElectionTurnout` | Reporting year for the latest election |
| `water.riverDischarge` | Calendar year with approved daily means on every day. Values are in m³/s |
| `studentFinance.studyDestinations`, `abroadStudyAge` | Year of study abroad |
| `water.significantWaveHeight`, `maximumWaveHeight`, `meanWavePeriod`, `peakWavePeriod` | UTC year of approved 30-minute wave measurements. Select `Observed days` to check coverage |
| `water.seawaterTemperature`, `seawaterSalinity`, `seawaterOxygen` | UTC year of observations at a fixed depth. The mean gives each sampled day equal weight |
| `health.infectionMonths`, `infectionMonthsByOrigin` | Notification year. Select a calendar month or `All months`. Published historical means refer to the preceding five or ten years |
| `higherEducation.studentsByStudyArea`, `degreesByStudyArea` | Ending year of the academic year |
| `lifeExpectancy.rollingLifeExpectancy` | Ending year of overlapping multi-year estimates |
| `health.infectionOrigins` | Notification year. Place refers to likely place of infection |
| `work.employeeUnionActivity` | Final year of the survey period |
| `marineWildlife.marineMammalRecords`, `seabedRecords`, `planktonRecords` | Year of the sample event. Select `All` for programme totals or an exact scientific name for detections |
| `environment.equipmentCollection`, `equipmentTreatment` | Calendar year. The product classification changed in 2019 |
| `elections.firstTimeElectorate`, `parliamentSeats` | Election year. Parliamentary and European elections use different calendars |
| `business.innovationCosts` | Last year of the selected three-year survey |
| `schoolLife.complaintFrequency`, `bullyingExperiences` | School year ending. Unasked questions and years between waves have no observation |
| `researchAndDevelopment.patentDocuments` | Published document year, including public availability dates for applications. No partial 2026 data |
| `sport.youthParticipation`, `clubSports` | Calendar year. Eligibility expanded to include six-year-olds in 2025 |
| `studentFinance.absenceWithdrawals` | Ending year of the school year |
| `health.unmetNeeds`, `injuryPrevention.fallAdmissionRates` | Ending year of rolling four-year and five-year periods respectively |
| `forestry.timberBalance`, `forestBiomass` | Published reference year of five-year estimates |
| `culture.collectionSizes`, `health.specificationCoverage` | Catalogue snapshot on 28 December 2026. Other years return `NO_OBSERVATION` |
| `demography.populationForecast` | Projection base year. Add five or ten years to obtain the target year |
| `digitalInclusion.generativeAdoption` | First quarter of the survey year, ages 16–74 |
| `business.innovationActivity` | Three-year period ending in the selected year |
| `schoolLife.teacherTrust`, `familyTrust` | Ending year of the school survey wave |
| `accreditation.vehicleRepair`, `chemicalAnalysis`, `systemCertification` | Swedish register on 28 December 2026. Other years return `NO_OBSERVATION` |
| `healthEquity.weightStatus` | First year of a two-year survey wave through 2018, single year from 2020 |
| `healthEquity.pupilWeightStatus` | School year ending in the selected year. Keep IOTF and WHO classifications separate |
| `elderCare.infectionPrevalence` | Survey day in participating residential care facilities |
| `internationalAwards.prizeOutcomes` | Award year, worldwide. Economic sciences begins in 1969. No payment value for an unawarded category |
| `researchAndDevelopment.inHouseResearch`, `externalResearch` | Reporting year of the research survey. Intervening years can be absent |
| `economy.priceMovements` | Reporting year relative to the preceding year, which equals 100 |
| `migration.arrivalCohorts` | Year of reception. The five-year observation belongs to that cohort |
| `elderCare.antibioticSurvey` | Year of the point prevalence survey in participating residential units |
| `housing.rentalVacancy` | Survey on 1 March through 2003 and 1 September from 2004 |
| `publicAdministration.procurementCoverage`, `adultEducation.qualificationStatus` | Framework agreements on 29 December 2026 and qualifications on 28 December 2026. Other years return `NO_OBSERVATION` |
| `education.graduateFollowUp` | Observation year, two years after upper secondary graduation |
| `adultEducation.languageStudy` | Current enrolment and progress of students who started two years earlier |
| `landUse.urbanPopulation`, `landUse.greenSpace` | Survey year. Each measure has its own survey schedule |
| `medicineSupply.supplyNotices` | Year a notice was first published |
| `artsEducation.artsProgression` | Ending year of the upper secondary graduation cohort |
| `elections.turnoutReference` | Reporting year using the latest election, so values can repeat |
| `livingHabits.gamblingProblems` | Survey year, with 2008–2009 indexed once under 2009 |
| `healthEquity.weightSurveyByIncome`, `weightSurveyByOrigin`, `weightSurveyByUrbanisation` | Starting year of a two-year wave before 2020, then single years |
| `culture.youthActivities` | Ending year of an overlapping two-year survey wave |
| `schoolLife.schoolwork`, `schoolLife.wellbeing`, `schoolLife.habits` | Ending year of the school health survey wave |
| `education.gradeAverages` | Ending year of the academic year |
| `familySupport.sharedDays` | Birth year of the children included |
| `business.innovation` | Last year of the three-year survey period |
| `weather.extremes` | Complete calendar year at Stockholm-Observatoriekullen |

A shared year is an index. Check `source.method` and `source.notes` for the period and population. For school health measures, `breakdown` specifies the meaning of `group`. Select one breakdown even when requesting its total. For daily temperature extremes, the `station` and `statistic` choices on `weather.temperatureThresholds` select one station series.

## Map locations

[PublicFacilities](../../examples/PublicFacilities.graphql) selects public jetties in Lidingö through `culture.waterfrontAccess` and bicycle parking in Lomma through `transport.travelFacilities`. Other mapped measures include `connectivity.wifiLocations`, `culture.outdoorAmenities`, `culture.sportsSites`, `culture.heritageLocations` and `publicAdministration.wasteBinLocations`. Browse `classifications` for the supported area and feature pairs.

`StatisticalSeries.locations(within, search, first, after)` returns a `SitePage` for a mapped series. A series without a spatial snapshot returns null. A valid filter with no matches returns a page with zero results. The `snapshot` field is the UTC register date. Each node has a stable site ID, a nullable name, longitude and latitude.

| Argument | Meaning |
| --- | --- |
| `within` | Inclusive WGS 84 box in decimal degrees. West and east are longitudes within ±180°. South and north are latitudes within ±90°. Reversed bounds return `INVALID_BOUNDS`. |
| `search` | Case-insensitive substring of the site name. Omit to include unnamed sites. |
| `first` | Page size from 0 to 100. Defaults to 20. |
| `after` | Previous end cursor from the same series, source revision and filters. |

## Annual facts by subject

The following paths start at `sweden`. Each annual field takes `year: Int!`. Use the measure alongside it to browse detailed classifications and build a comparison.

| Annual field | Related measure | Interpretation |
| --- | --- | --- |
| `energy.householdPowerCosts` | `householdElectricityPrices` | [Total price for 2,500–4,999 kWh](../../examples/HouseholdEnergy.graphql) by calendar half |
| `finance.portfolioHoldings` | `portfolioInvestors` | Portfolio assets and shares at year end in billions of SEK |
| `householdEconomy.povertyRiskByBirthplace` | `povertyExposure` | [Survey estimates and margins](../../examples/PovertyByBirthplace.graphql) for all ages |
| `water.nutrientRemoval` | `wastewaterPollutants` | [Nitrogen and phosphorus removal rates](../../examples/WaterTreatment.graphql) |
| `educationFinance.schoolExpenditure` | `compulsorySchoolCosts` | Teaching and meals in thousands of SEK |
| `publicAdministration.regionalExpenditure` | `regionalServiceFinances` | Gross primary care and specialist psychiatric care costs in millions of SEK |
| `housing.apartmentProduction` | `apartmentUnitCosts` | Gross land and building costs in SEK per dwelling through 2017 |
| `studentFinance.countyStudyAid`, `studentDebt.countyBorrowers` | `annualDomesticAidLevelByCounty`, `openingDebtByCounty` | [Calendar-year aid and opening balances](../../examples/StudyAidByCounty.graphql) |
| `schoolLife.schoolStressByArea` | `schoolStressLevelsByCounty`, `pupilLonelinessByCounty` | [Weighted county survey](../../examples/PupilWellbeing.graphql) |
| `environmentalHealth.childGreenSpace` | `childGreenAccessByCounty` | [Estimate and confidence limits](../../examples/ChildGreenSpace.graphql) |
| `finance.yearEndFundSaving`, `fourthQuarterPremiums` | `fundSavings`, `insurancePayments` | [Fund flows and premiums](../../examples/FundSaving.graphql) |
| `finance.yearEndPosition`, `fourthQuarterCurrentAccount` | `positionCurrencies`, `currentAccountPartners` | [Positions and flows](../../examples/ExternalPosition.graphql) |
| `work.springStaffing`, `economy.fourthQuarterProductivity`, `decemberProducerPrices` | `staffingPlans`, `businessProductivity`, `producerPriceGrowth` | [Workplace expectations and observed changes](../../examples/StaffingPlans.graphql) |
| `energy.fourthQuarterEnergy`, `fourthQuarterHeat`, `climate.householdAirEmissions` | `industrialFuelEnergy`, `heatAndPowerInputs`, `quarterlyAirEmissions` | [Energy and emissions units](../../examples/HeatAndEmissions.graphql) |
| `publicOpinion.mayTurnoutPlans` | `turnoutPlans` | [Intentions and survey margins](../../examples/TurnoutPlans.graphql) |
| `publicAdministration.landskronaInvoices` | `supplierReports` | [Ledger totals and adjustments](../../examples/SupplierReports.graphql) |
| `culture` | `recreationLocations` | [Outdoor facilities in Skövde](../../examples/OutdoorFacilities.graphql) |
| `work.nationalOutlook` | `occupationForecasts`, `commuterRoutes` | [National outlook](../../examples/OccupationDemand.graphql) and [directed routes](../../examples/CommutingRoutes.graphql) |
| `prevention.retailChecks`, `schoolPolicies`, `supervisionStaff` | `testPurchases`, `schoolPoliciesByTopic`, `preventionStaffing` | [Tobacco checks and staffing](../../examples/RetailChecks.graphql) |
| `environmentalHealth.summerHeatByArea`, `greenSpaceByArea` | `thermalComfortBySettlement`, `greenSpaceAccessBySettlement` | [Adult survey by settlement type](../../examples/SummerHeat.graphql) |
| `familySupport.decemberCare`, `personalAssistance.decemberAssistance` | `careAllowanceReach`, `initialAssistanceDecisions` | [Monthly coverage and rolling decisions](../../examples/CareDecisions.graphql) |
| `economy.decemberInflation`, `work.decemberPayroll` | `consumerInflation`, `payrollBySector` | [Annual price changes and payroll](../../examples/DecemberPrices.graphql) |
| `energy.decemberVehicleGas` | `monthlyVehicleGas` | [Compressed and liquefied gas deliveries](../../examples/VehicleGas.graphql) |
| `transport`, `culture` | `travelFacilities`, `recreationLocations` | [Bicycle parking, pumps and bathing sites](../../examples/CyclingAndBathing.graphql) |
| `commerce.fourthQuarterServices` | `servicesByPartner`, `servicesByActivity` | [Exports, imports and balance](../../examples/TradeInServices.graphql) in million SEK |
| `business.fourthQuarterMargins`, `yearEndCorporateAssets` | `operatingPerformance`, `corporateAccounts` | [Operating results, financial positions and transactions](../../examples/EnterpriseMargins.graphql) |
| `nonLifeInsurance.quarterlyInsurance` | `insuranceCashFlows` | Fourth quarter traffic insurance premiums and claims paid |
| `housing.yearEndBuildingCosts`, `fourthQuarterApprovals` | `buildingCostIndices`, `permittedDwellings`, `newBuildingPermits` | Fourth quarter costs, dwellings and permits |
| `work.quarterlyMatching`, `fourthQuarterYouth`, `surveyWork` | `labourMatching`, `youthWorkAndStudy`, `workforceSurvey` | Fourth quarter openings and youth participation, annual labour force survey |
| `householdEconomy.hardshipTrends`, `incomeComparisons` | `incomeHardship`, `disposableGini`, `netIncomeParity` | [Persistent poverty](../../examples/PersistentHardship.graphql), inequality and income parity |
| `health.seasonalMortality`, `dispensingTrends` | `respiratorySeasonRates`, `outpatientAntibiotics` | [July to June seasons](../../examples/SeasonalMortality.graphql) and annual dispensing rates |
| `lifeExpectancy.remainingLife`, `maternalHealth.earlyPregnancy` | `expectedYearsLeft`, `antenatalIndicators` | Remaining life in years and early pregnancy indicators in percent |
| `elections.generalElections`, `demography.migrationBalance` | `ballotTurnout`, `residentialFlows` | Turnout by assembly and national migration counts |
| `economy.productionPerResident`, `educationFinance.schoolFunding` | `regionalProduct`, `schoolOperatingGrants` | National aggregates by geographic basis and grants by education level |
| `energy.januaryDemand` | `districtConsumption` | [Monthly energy](../../examples/DistrictEnergy.graphql) in kWh for complete months |
| `studentFinance.studentPayments`, `autumnParticipation` | `halfYearFinanceLevelAge`, `aidByBackground` | [Payments and recipients](../../examples/HalfYearStudentAid.graphql) by calendar half and second-half take-up |
| `studentFinance.schoolAidByHalf`, `boardingByHalf`, `retrainingByHalf` | `halfYearSchoolAge`, `halfYearBoarding`, `halfYearTransitionPace` | Amounts paid per half in million SEK |
| `health.tbeBySex` | `reportedInfections` | [Annual infection reports](../../examples/ReportedInfectionsBySex.graphql) |
| `health.diabetesRegistration`, `infantSurvival` | `typeTwoDiabetesWindows`, `infantMortalityWindows` | Four-year diabetes rates and five-year infant mortality |
| `livingHabits.weeklyExercise`, `health.mentalDistress` | `activityWindows`, `mentalHealthWindows` | [Survey estimates and uncertainty](../../examples/HealthWindows.graphql) |
| `finance.decemberOwnership` | `shareholderParticipation`, `listedEquities` | [Share holdings at year end](../../examples/DecemberOwnership.graphql) |
| `work.autumnTraining` | `industryTraining` | [Training participation and time](../../examples/StaffTraining.graphql) in the second half |
| `publicAdministration.dataOpenness` | `dataAccessScores` | [Sweden and the published average](../../examples/DataOpenness.graphql) by edition year |
| `culture.centralLibrary`, `playgroundMaps` | `branchActivity`, `recreationLocations` | [Annual Umeå city library use and mapped playground listings](../../examples/LocalFacilities.graphql) |
| `economy.fourthQuarterGrowth` | `quarterlyGrowth`, `earlyOutputGrowth` | GDP growth by comparison basis and publication |
| `householdEconomy.fourthQuarterSaving` | `quarterlyHouseholdRatios` | Net household saving rate and debt relative to income |
| `work.secondQuarterVacancies` | `openingsBySector`, `openingsPerEmployment` | Job openings, count margin and advertised status |
| `business.fourthQuarterCapacity` | `quarterlyCapacity`, `capacityConstraints` | Mining and manufacturing capacity use |
| `housing.fourthQuarterPermits`, `propertyMarket.fourthQuarterPurchases` | `quarterlyPermitArea`, `rentalBuildingTransactions`, `industrialPropertyTransactions` | Permitted area and purchases by building type |
| `energy.fourthQuarterGas` | `quarterlyGasFlows` | Imports and deliveries including LNG |
| `finance.fourthQuarterFunds`, `finance.fourthQuarterLoanQuality` | `activeInvestmentFunds`, `loanPerformance` | Active funds and non-performing loan shares |
| `finance.fourthQuarterExternalBalance` | `externalAccounts` | Current account, goods and services balances in billion SEK |
| `governmentAccounts.fourthQuarterDebt`, `governmentAccounts.fourthQuarterBudget` | `quarterlyMaastrichtDebt`, `quarterlyPublicBalance` | Consolidated debt at quarter end and quarterly budget flows |
| `environment.umeaCollection` | `localWasteWeights` | Kilograms collected per person by material in Umeå |
| `transport.malmoNetwork` | `mappedTransitServices` | Mapped bus services by direction, 2026 snapshot |
| `demography.skaneOutlook` | `regionalPopulationOutlook` | Skåne residents aged 90+ by sex, 2025 baseline and 2035 projection, both at year 2025 |
| `landUse.countyFrame` | `countyMapBounds` | Skåne limits in decimal degrees, map year 2014 |
| `demography.januaryPopulation` | `monthlyPopulationChanges` | Births and deaths under the disclosure rules introduced in 2025 |
| `publicOpinion.mayOpinions` | `internationalViewsByAge` | Support for EU membership, the euro and NATO membership in May |
| `finance.greenDebt`, `governmentAccounts.decemberDebt` | `greenSecurities`, `monthlyCentralDebt` | Securities balances and gross debt in December |
| `finance.monetaryGrowth`, `finance.mortgageTerms` | `monthlyMoneySupply`, `householdMortgageRates` | December growth rates and January interest rates |
| `energy.supplierChanges`, `energy.januaryTransfers`, `energy.dieselSupply` | `electricitySwitches`, `crossBorderPower`, `monthlyFuelFlows` | January switches, gross electricity transfers and diesel flows |
| `economy.januaryInflation`, `householdEconomy.januaryConsumption` | `harmonisedPrices`, `monthlyConsumptionIndex` | January inflation and consumption at current and constant prices |
| `propertyMarket.januaryHouseSales`, `work.januaryPublicPay` | `monthlyHouseSales`, `monthlyPublicPay` | January house transactions and preliminary salaries |
| `commerce.tradeWindows` | `goodsTradePeriods` | December exports and cumulative exports through December |
| `transport.transportOpinions` | `transportSatisfaction` | Satisfaction by respondent population |
| `elderCare.homeCareIntensity`, `socialWork.custodySupport` | `homeHelpHours`, `intensiveHomeHelp`, `childCustodyCases` | Approved hours and children involved in custody services |
| `primaryCare.clinicRatings` | `clinicExperience` | Patient experience indices through 2024 |
| `hospitalCare.psychiatryWaitingTimes`, `hospitalCare.cancerNursing` | `psychiatricAccess`, `cancerCoordination` | Timely first visits and contact nurse coverage |
| `energy.januaryPower`, `energy.januaryContracts` | `monthlyGeneration`, `monthlyPowerUse`, `electricityContractMix` | Electricity generation, use and contract shares in January |
| `energy.buildingConsumption` | `regionalBuildingEnergy` | Regional buildings in kWh per square metre |
| `economy.januaryPrices`, `commerce.januaryTrade` | `monthlyConsumerPrices`, `monthlyGoodsTrade` | CPI and unadjusted trade in goods |
| `work.januaryPay`, `finance.januaryBorrowing` | `privateSalaryMonths`, `privateHourlyMonths`, `monthlyLoanRates` | Private sector earnings and bank mortgage rates |
| `transport.januaryVehicles` | `monthlyCarRegistrations`, `monthlyVehicleRegister` | New passenger cars by fuel and total |
| `weather.snowObservations`, `weather.heavyRain` | `snowDepth`, `dailyPrecipitation` | Katterjåkk snow depth and Stockholm precipitation |
| `incomeSupport.labourForceAbsence`, `lifeExpectancy.activeYears` | `labourForceSicknessDays`, `remainingActivityYears` | Benefit days per worker or jobseeker and expected years without activity limitations at 65 |
| `consumerProducts.alcoholPurchasing` | `alcoholPurchasingPower`, `alcoholAgeChecks` | Purchasing power and retail age checks |
| `immunisation.registerCoverage`, `schoolLife.schoolHealth` | `childVaccinationCoverage`, `pupilStressShare`, `pupilLifeSatisfaction` | Recorded vaccinations and pupil survey estimates |
| `education.gradeNineEligibility`, `education.testComparisons` | `adjustedGradeNineOutcomes`, `gradeNineTestGaps` | Eligibility and grade differences |
| `adultEducation.languageCourseExits` | `languageStudyInterruptions` | Overlapping work and study outcomes |
| `elections.firstTimeVoters` | `firstElectionTurnout` | First-time voter turnout by assembly |
| `water.morrumFlow`, `niemiselFlow` | `riverDischarge` | Mean and extremes of daily means at a station |
| `agriculture.dairyHerd`, `dairyFinances` | `livestockPerFarm`, `farmIncomeCosts`, `farmAssetsDebts` | Swedish dairy farms with standard output of at least EUR 500,000 |
| `leadership.publicManagement`, `privateManagement` | `publicManagers`, `privateManagers` | Managers by sex, with shares within the sector |
| `studentFinance.overseasStudy` | `abroadStudyAge` | Recipients and amounts in million SEK by year of study |
| `health.tbeByOrigin` | `infectionOrigins` | Reported cases and population rate |
| `hospitalCare.strokeInterventions` | `strokeTreatment` | Eligible patient percentages for each intervention |
| `marineWildlife.porpoiseSurvey`, `seabedSurvey` | `marineMammalRecords`, `seabedRecords` | Monitoring observations by sample year |
| `environment.equipmentFlows` | `equipmentCollection` | Equipment sold and collected under the current classification |
| `business.innovationSpending` | `innovationCosts` | Last year of each three-year survey |
| `schoolLife.schoolSymptoms`, `bullyingFrequency` | `complaintFrequency`, `bullyingExperiences` | School year ending |
| `researchAndDevelopment.patentDocuments` | `patentPublications` | Count published documents by kind. One invention can generate several documents |
| `sport.youthParticipation`, `clubSports` | `clubAttendance`, `attendanceBySport` | Attendance per resident of the selected age range |
| `environmentalHealth.summerHeat` | `heatByGreenery` | Compare the same frequency, statistic and sex across greenery groups |
| `forestry.timberBalance` | `timberFlows` | Total loss includes felling and natural loss |
| `studentFinance.absenceWithdrawals` | `aidWithdrawals` | Withdrawals as a share of school aid recipients |
| `culture.collectionSizes` | `collectionRecords` | One institution per selection. An object can have several records |
| `health.specificationCoverage` | `careSpecifications` | Area tags overlap. Select All for distinct specifications |
| `demography.populationForecast` | `populationOutlook` | Age at the projection horizon |
| `digitalInclusion.generativeAdoption` | `generativeUse` | People, percentages and margins of error are separate statistics |
| `business.innovationActivity` | `productNovelty`, `processChanges` | A business can innovate in both products and processes |
| `accreditation.vehicleRepair`, `chemicalAnalysis`, `systemCertification` | `vehicleInspection`, `laboratoryFields`, `managementSystems` | One accreditation number can appear in several fields |
| `work.olderParticipation`, `studyAndWork` | `labourStatusByAge`, `employedStudents`, `youthStatusByParentEducation` | Rates at ages 65–74 and counts in thousands at ages 15–24 |
| `work.unionsByContract`, `unemploymentSpells`, `weeklyCommitment`, `remoteWork` | `unionAffiliation`, `averageUnemploymentSpell`, `averageAgreedHours`, `homeWorkByAge` | Labour Force Survey at ages 15–74 |
| `education.programmeRoutes`, `subjectResults`, `gradeDifferences` | `programmeEligibility`, `sixthGradePass`, `testGradeComparison` | Check grade and school population |
| `education.staffTime`, `educationFinance.pupilCosts`, `childcare.preschoolWork` | `schoolWorkExtent`, `instructionCosts`, `preschoolStaffing` | Staff working time, cost per pupil and preschool full-time equivalents |
| `assistiveTechnology.wheelchairActivity`, `disabilitySupport.supportParticipation` | `mobilityAidFlows`, `serviceRecipients` | Devices and recipients use different counting units |
| `nature.coastalIndicators` | `marineCoverage`, `coastalDevelopment` | Sea area and shoreline length have different denominators |
| `health.cancerRates`, `elderCare.infectionPrevalence` | `tumourIncidence`, `infectionTypes` | New diagnoses per 100,000 and prevalence in participating care facilities |
| `dentalCare.toothHealth`, `dentalResources` | `toothCondition`, `dentalWorkforce`, `dentalExpenditure` | Separate age groups, staffing volume and spending per resident |
| `socialWork.dependencyServices`, `publicAdministration.programmeSpending` | `addictionOutpatients`, `localProgrammes` | Specialist patient and visit counts, municipal net costs per resident |
| `livingHabits.pupilSubstanceUse`, `pupilSmoking`, `healthEquity.weightStatus` | `pupilDrugUse`, `pupilCigaretteUse`, `weightByAgeBand` | Pupil reports and adult BMI estimates |
| `education.schoolRegister` | `schoolUnits` | Select form and register status. All forms counts distinct units |
| `regionalFinance.operatingResults`, `financialPosition`, `productionCosts` | `regionalIncome`, `regionalSolvency`, `regionalProduction` | Regional governments across Sweden. Select accounting scope where available |
| `publicAdministration.regionalStaffing`, `welfareEmployment` | `regionalStaff`, `welfareStaff` | Employees and full-time equivalents have different coverage |
| `health.healthFinancing`, `cancerDeaths`, `respiratorySeasons`, `tobaccoHabits` | `careFunding`, `cancerDeathRates`, `respiratoryByAge`, `healthSurveyHistory` | Seasons and survey waves use the end year |
| `hospitalCare.waitingTimes`, `primaryCare.responseTimes` | `specialistWaiting`, `primaryResponse` | Days for completed care and percentages meeting response targets |
| `transport.specialTransport`, `incomeSupport.sicknessBurden` | `accessibleTravel`, `permitUse`, `sicknessRate` | Check units before comparing rates |
| `maternalHealth.infantSurvivalRates`, `healthEquity.treatmentNeeds` | `infantDeathsWindows`, `unmetTreatment` | First-year deaths per thousand births and reported unmet care needs |
| `housing.homeProtection`, `culture.leisureHabits`, `civilSociety.politicalParticipation` | `housingSurvey`, `leisureSurvey`, `politicalEngagement` | Survey estimates at ages 16 and over |
| `work.jobConditions`, `publicSafety.safetySurvey` | `jobDemands`, `personalSecurity` | Work questions cover ages 16–74 and safety questions cover ages 16 and over |
| `digitalInclusion.internetReach`, `digitalSkills`, `privacyChoices`, `homeDevices` | `householdInternet`, `digitalCompetence`, `privacyActions`, `homeMediaDevices` | Ages 16–74 in the annual fields. Choose a population, sex and statistic in the measures |
| `commerce.shoppingHabits`, `connectivity.gigabitAccess` | `onlinePurchaseRecency`, `gigabitReach` | People aged 16–74 for purchases and households for broadband |
| `assistiveTechnology.mobilityAids`, `sensoryAids` | `prescribedDevices` | Number of devices prescribed during the year |
| `householdEconomy.neighbourhoodIncome`, `education.areaProgression` | `povertyByArea`, `schoolOutcomesByArea` | Relative income poverty among people aged 25 and over and eligibility for upper secondary school |
| `healthEquity.earlyMortality`, `lifeExpectancy.areaLongevity` | `prematureMortalityByArea`, `lifespanByArea` | Age-standardised death rates at ages 25–64 and remaining life expectancy at 65 |
| `transport.roadAccess`, `carsPerResident` | `vehicleCharging`, `networkLength`, `carFleetMix` | Charging points, cycleway length and cars per 1,000 residents |
| `environment.airReleases`, `climate.sectorFootprint` | `airPollutantEmissions`, `sectorCarbonEmissions` | Kilograms of air pollutants or tonnes of CO₂ equivalent per resident |
| `water.sectorUsePerResident`, `nature.surfaceProtection` | `waterUsePerResident`, `protectedSurface` | Latest measured water use and percentage of area under protection |
| `housing.tenureMix`, `propertyMarket.propertyTransfers` | `tenureShares`, `homeSaleCounts` | Share of dwelling stock and counts of sales |
| `publicSafety.crimeReports` | `offenceRates` | Reported offences per 100,000 residents |
| `publicAdministration.serviceCosts`, `researchAndDevelopment.researchIntensity` | `infrastructureAccounts`, `researchPerResident` | Net service costs and research spending in SEK per resident |
| `adultEducation.programmeAdmissions`, `programmeResults` | `programmeApplicants`, `programmeOutcomes` | Applicants and admissions by start year, students and graduation rates |
| `adultEducation.furtherStudy`, `studyAssociations` | `folkSchoolProgression`, `associationParticipants` | Progression by eligibility year and unique participants in non-formal education |
| `studentDebt.annuityDebt`, `schemeAssessments`, `recoveryDebt` | `annuityBalances`, `schemeRepayments`, `outstandingRecovery` | Opening balances and amounts assessed on 1 January |
| `work.workingConditions`, `joblessness`, `youthParticipation` | `jobStrain`, `longUnemploymentByAge`, `youthActivityByGroup` | Workplace exposures, labour force shares and young people outside work and education |
| `householdEconomy.povertyIndicators` | `relativePovertyByAge`, `persistentNeedsShortfallByAge` | Relative and basic needs thresholds, ages 25 and over |
| `culture.biographies` | `biographicalArticles` | Person and family articles by volume in 2023 |
| `energy.generationMix` | `generationByTechnology` | Electricity production in MWh |
| `agriculture.historicalWinterWheat`, `farmTenure` | `cropArea`, `cropYield`, `cropHarvest`, `farmTenureCounts` | Historical series through 2007 |
| `schoolLife.breakfast`, `pupilConfidence` | `weekdayBreakfast`, `pupilSelfEsteem` | Pupils aged 15 by school year end |
| `elections.votingAcrossElections` | `votingByAge` | Participation in at least one election |
| `health.infectionNotifications`, `healthEquity.trafficSleep` | `infectionNotificationsByAge`, `trafficSleepByAge` | Reported infections and survey estimates of sleep disturbance |
| `maternalHealth.antenatalParticipation` | `earlyAntenatalCare`, `parentalPreparation`, `pregnancySmoking` | Register percentages with different coverage periods |
| `work.developerProfile`, `work.occupationPay` | `occupationLinks`, `payByOccupation` | Classification links and national average salary for software and system developers |
| `work.matching`, `work.familyHours` | `educationMatch`, `hoursByYoungestChild` | Education match among employees and actual weekly hours at the main job |
| `transport.registrations` | `aircraftRegister` | Aircraft records with and without a removal date |
| `demography.marriageCalendar`, `demography.adoptions` | `marriagesByMonth`, `newAdoptions` | Summer marriage counts and newly adopted people by age |
| `demography.mortality` | `infantMortalityBySex`, `mortalityByAge` | Deaths per 1,000 live births for infants and per 1,000 mean population overall |
| `housing.winterReference` | `winterDesignTemperatures` | Design edition by place and duration, with map points |
| `housing.apartmentMix`, `housing.rentSurvey` | `apartmentLayouts`, `annualRentPerArea`, `rentByLandlord`, `rentChanges` | Room layouts, rent levels and changes |
| `propertyMarket.reassessment` | `assessmentChanges`, `housingAssessments`, `plotValueBands` | Tax units, assessed values and ratios |
| `environmentalHealth.indoorHeat`, `environmentalHealth.weeklySymptoms` | `thermalComfortByGroup`, `weeklyDiscomfort` | Housing conditions and weekly symptoms |
| `environmentalHealth.greenAccess`, `climate.concernByEducation` | `greenSpaceAccessByGroup`, `climateResponsesByGroup` | Green space access and attitudes by group |
| `forestry.treeDensity`, `forestry.siteProductivity`, `forestry.regeneration` | `largeTreeDensity`, `sitePotential`, `seedlingEstablishment` | Productive forest structure and growth potential |
| `forestEcology.woodHabitat`, `forestEcology.vegetationLayers` | `deadWoodByProtection`, `vegetationByLayer` | Dead wood per hectare and vegetation cover |
| `environmentalHealth.childHealth`, `environmentalHealth.childHousing` | `childAsthma`, `childAllergies`, `childHomeDamp`, `childHomeTemperature` | Reported health and housing at age twelve |
| `environmentalHealth.childOutdoors`, `environmentalHealth.schoolTravel` | `childGreenAccess`, `childGreenVisits`, `childSchoolTravel` | Access to green space, visits and travel modes at age twelve |
| `studentFinance.academicFunding`, `studentFinance.academicRetraining` | `academicFinanceLevelPace`, `academicStudyAbroad`, `academicTransitionPace` | Recipients and payments by academic year ending in the selected year |
| `studentFinance.academicSchool`, `studentFinance.schoolYearAid`, `studentFinance.academicEntry` | `academicSchoolAge`, `academicExtraAllowance`, `academicBoarding`, `academicEntryPace` | School aid, supplements and entry grants by academic year |
| `healthEquity.healthByIncome`, `healthEquity.mentalWellbeing` | `goodHealthByGroup`, `perceivedStress`, `seriousDistress`, `positiveMentalHealth` | Age-standardised income comparison and unadjusted adult mental health estimates |
| `healthEquity.medicalAccess`, `healthEquity.diabetes` | `skippedMedicalCare`, `diabetesIncidence`, `diabetesPrevalence` | Survey estimates with limits and separate four-year register averages |
| `livingHabits.activityLevels`, `socialConditions.trust` | `activityThresholds`, `sedentaryPatterns`, `interpersonalDistrust`, `institutionalDistrust` | Unadjusted estimates for ages 16–84 |
| `consumerProducts.pouches` | `pouchComposition` | Listings and median milligrams per pouch by format |
| `environment.collectionNetwork`, `environment.packaging` | `recyclingNetwork`, `packagingRecovery` | Station snapshot and separate national packaging flows |
| `environment.nitrogenOxides` | `domesticTransportPollution`, `internationalTransportPollution`, `machineryAirPollution`, `powerAirPollution`, `productAirPollution` | Selected sources in tonnes |
| `agriculture.fertiliser`, `agriculture.nitrogen` | `fertiliserSales`, `nitrogenByGroup` | Sales and applications by crop year ending in the selected year |
| `forestry.assessments`, `nature.designations` | `forestOwnershipValues`, `protectionDecisions` | Forest assessments and cumulative reserve decisions |
| `energy.energyWithTransport` | `energyByIndustryWithTransport`, `energyByCarrierWithTransport` | Mining and manufacturing energy in GWh |
| `economy.investment`, `environmentalEconomy.regionalOutput` | `fixedInvestment`, `environmentalSectorByCounty` | Gross fixed capital formation and national environmental accounts totals |
| `climate.consumptionTotal`, `climate.productUse` | `consumptionIndicator`, `productUseEmissions` | Consumption emissions in million tonnes and product use emissions in thousand tonnes of CO₂ equivalent |
| `environmentalHealth.outdoors`, `environmentalHealth.drinkingWater` | `greenSpaceAccess`, `privateWellTesting` | Adult survey estimates, limits and response counts by survey wave |
| `environmentalHealth.homes`, `environmentalHealth.noise`, `environmentalHealth.hearing` | `dampAndMould`, `noiseAnnoyance`, `hearingDifficulty` | Indoor conditions, disturbance, hearing loss and aid use |
| `environmentalHealth.symptoms`, `environmentalHealth.sun`, `environmentalHealth.tobacco` | `nickelSensitivity`, `sunburnFrequency`, `smokingHabits` | Self-reported health and exposures |
| `climate.attitudes` | `climateResponses` | Concern, hope and personal action |
| `water.groundwater` | `groundwaterReadings` | Annual site medians and nitrate reporting coverage |
| `studentDebt.collection`, `studentFinance.schoolPayments` | `loanRecovery`, `loanPayments`, `schoolAidByAge` | Current charges, receipts and aid payments |
| `adultEducation.vocationalCourses`, `work.healthProblems` | `vocationalApplicants`, `workSymptomsByAge` | Course applicants and work-related symptoms in different populations |
| `environmentalEconomy.industryTotals`, `nature.management` | `environmentalSector`, `protectedAreaManagers` | Production and exports, nature reserves by manager |
| `housing.constructionPrices`, `energy.gasSwitching` | `buildingPriceIndex`, `gasSupplierChanges` | Tender prices, gas customers and installations |
| `taxation.taxBases`, `householdEconomy.personalIncomes` | `taxComponents`, `incomeQuartiles` | Tax totals in millions and personal net income in thousands of SEK |
| `environment.networks` | `monitoringSites` | Registered site counts by programme in the 2026 snapshot |
| `housing.occupancy` | `householdCoverage` | Households, mean size and population coverage |
| `housing.expenseItems`, `housing.incomeAfterHousing` | `housingExpenseItems`, `residualByAge` | Rent in SEK, equalised income in thousands of SEK |
| `childhood.parentsAtWork`, `childhood.livingSpace` | `parentsByAge`, `childHousing` | Parental employment and living space |
| `studentFinance.boarding`, `studentFinance.retraining`, `studentFinance.studyAbroad`, `studentFinance.entrySupport` | `boardingAllowance`, `transitionPace`, `aidEducationAge`, `entrySchool` | Students and payments |
| `work.workforce` | `employeesBySector` | Employees in software and systems development |
| `digital.internetUse`, `digital.remoteSystems`, `digital.greenPurchasing`, `digital.webServices` | `sufficientSpeed`, `remoteTools`, `greenProcurement`, `websiteServices` | Shares of enterprises with at least ten employees |
| `commerce.invoiceCurrencies` | `invoicingCurrency` | Share of goods trade invoiced in euros outside the EU |
| `health.notifications` | `intestinalInfections` | Reported cases and population rates |
| `culture.services` | `libraryActivity` | Physical visits and reporting organisations by library type |
| `educationFinance.expenditure` | `educationCosts`, `schoolCosts` | Total expenditure, share of GDP and cost per student |
| `disabilityAndWork.labourForce` | `labourStatus` | Employment rates and their margins of error at ages 16–65 |
| `digitalInclusion.homeAccess` | `onlineAccess` | Home internet access by disability, ages 16 and over |
| `healthEquity.unmetNeeds` | `unmetCare` | Self-reported medical and dental needs by disability |
| `health.dentalProtection` | `dentalCostProtection` | Recipients and population share |
| `incomeSupport.annuityOutcomes` | `injuryAnnuities` | Decisions, grants and grant share |
| `incomeSupport.programmeBenefits` | `activitySupport` | Recipients and payments in thousands of SEK |
| `justice.judgments` | `decisionTypes` | Criminal cases decided by judgment at two court levels |
| `justice.hearingWork` | `hearingWorkload` | District court criminal cases with hearings and hearing hours |
| `courtPerformance.priority` | `priorityCases` | Priority cases decided during the year |
| `courtPerformance.youthCases` | `youthProceedings` | Cases and time to decision in months |
| `courtPerformance.pendingCases` | `pendingAge` | Overlapping age thresholds for pending criminal cases |
| `publicAdministration.staffing` | `agencyStaff` | Employees and full-time equivalents by agency |
| `transport.passengerTraffic` | `airportTraffic` | Departing passengers and seats on scheduled and charter flights |
| `transport.stopAccess` | `residentsNearTransit`, `homesNearTransit` | Residents and dwellings within 400 metres of a stop, percent |
| `weather.rainfall` | `precipitation` | Precipitation including snow at selected stations, millimetres |
| `energy.biofuelUse` | `ownBiofuels` | Industrial use of self-produced biofuels, GWh |
| `energy.vehicleFuels` | `vehicleGasSupply` | Compressed biogas in thousand Nm³ and liquefied biogas in thousand kg |
| `nationalWealth.balance` | `sectorBalances` | Closing stocks, millions of SEK |
| `governmentAccounts.fiscalBalance` | `fiscalAccounts` | Consolidated general government flows, millions of SEK |
| `governmentAccounts.spending` | `functionalSpending` | Consumption and fixed investment at current prices |
| `finance.socialBenefits` | `protectionExpenditure` | Benefits in cash and in kind |
| `economy.production` | `labourInput`, `labourCostComponents` | Employment, hours and labour costs in the national accounts |
| `housing.householdCosts` | `expenditureByTenure`, `housingBurden` | Annual median cost and median cost share |
| `householdEconomy.inequality` | `distributionIndicators` | Gini coefficients and P90/P10 for equivalised disposable income |
| `researchAndDevelopment.workforce` | `researchPersonnel` | Internal personnel in people and full-time equivalents |
| `researchAndDevelopment.expenditure` | `researchCosts` | Research performed in each sector, millions of SEK |
| `publicOpinion.polling` | `partySupport` | Mean percentage and contributing reports for each party |
| `personalAssistance.coverage` | `assistanceProviders` | December recipients and mean weekly hours |
| `personalAssistance.firstAwards` | `assistanceNeeds` | First awards during the year |
| `careAbroad.reimbursements` | `medicalReimbursements`, `dentalReimbursements` | Recipients and payments by destination |
| `propertyMarket.homeSales` | `apartmentSales`, `houseSales` | Counts and prices in thousands of SEK |
| `propertyMarket.farmland` | `farmBuildings` | Sales and prices by development status |
| `housing.buildingPrices` | `newHousePrices` | Gross price per square metre of living area |
| `nonLifeInsurance.operations` | `insurerAccounts` | Nationwide insurers, millions of SEK |
| `commerce.partnerTrade` | `servicePartners` | Service flows with the EU27 |
| `incomeSupport.compensation` | `compensationDecisions` | Grants and refusals by benefit |
| `publicSafety.eveningSafety` | `safetyPerceptions` | Survey shares by sex |
| `digital.securityPolicies` | `securityGovernance` | Enterprises with at least ten employees |

## Comparisons

- `sweden.compare` accepts 1–20 distinct selections in any combination of subjects. Each selection must resolve to one series before the year filter applies. A partial selection that matches several series gives an error with a suggestion to use `findSeries`.
- Readings follow the input order. Missing years remain visible. `latestCommonYear` is null if no year in the requested interval contains numbers for all columns. Common years can still include flagged values.
- `change` is also available on a single series. It compares the selected endpoints exactly. It withholds changes for missing endpoints or a break marked by the publisher after the start through the end year. Check source notes for methodology changes without machine-readable flags.
- Differences for percentage levels use percentage points. Relative growth is omitted for percentages, percentage points, Celsius and nonpositive baselines. Other differences keep the original unit. A gap inside the interval is disclosed in the note.
- See `examples/YouthUnemployment.graphql` for a complete comparison by age and sex. For GraphQL variables, pass the same structure as JSON objects with enum values as strings, using the variable type `[SeriesSelection!]!`.

## Catalogue coverage and compatibility

```graphql
query EnergyCatalogue {
  portal(theme: "Energy", hasData: true, first: 5) {
    totalCount
    subjects { value count }
    edges { node { title hasData measures { name path units firstYear lastYear } } }
  }
}
```

The catalogue is broader than the analytical release. `subjects` displays recognised publisher themes and linked topics. An empty list means no mapped subject is known. A portal result with `hasData: false` has no link to this annual release. Use `discover` for all available groups, including those without a corresponding portal record. The original source-oriented operations remain available for clients that already use them.

- **portal** searches the [national DCAT export](https://admin.dataportal.se/all.rdf) across Swedish and English titles, keywords, publishers, identifiers, themes, formats and explicit endpoints. The export has 26,479 datasets, 13 dataset series and 593 data services. Its 35,879 distributions include 9,150 marked as service distributions. 8,085 datasets have service links or service distributions. The 8,334 distinct service distribution access URLs and 566 distinct service endpoint URLs can overlap, include documentation or require permission. They are metadata, with no availability guarantee.
- **portalResource** takes a record URI. The record's services field contains references, some of which have no corresponding service record in this export. The portal includes public metadata about restricted resources. No discovered link is called automatically. Only selected metadata fields are indexed. Publisher rights and licences vary by resource.
- Use **kind** with DATASET, SERIES or SERVICE. The publisher and licence filters match substrings. Theme accepts a readable subject such as Energy or a code such as ENER. Format accepts a code such as JSON. Access takes a code such as PUBLIC. Use hasDownload, hasService or hasData to narrow the results. Counts apply before pagination. Facets show up to 25 values.
- **hasData** selects the 11,093 portal records directly matched to this annual release. Follow measures directly from each result. Use sweden.findSeries for all mapped inputs, including sources without an exact portal match. The source publisher is the reporting organisation given by the API, which can differ from the portal publisher.

## Migrating existing clients

Existing operations remain callable. Deprecated fields appear in introspection when `includeDeprecated` is enabled. Their continued availability is for compatibility. Avoid new dependencies on provider IDs.

| Existing operation | Preferred operation |
| --- | --- |
| Root indicators and dimension codes | sweden.findSeries with search and a domain selection |
| Root compare with IDs | sweden.compare with the selectors returned by findSeries |
| PortalRecord.sourceIds | PortalRecord.concepts and measures |
| Coverage.sources and AnnualSource.provider | sweden.concepts and StatisticalSeries.source.publisher |
| Large enum inputs such as occupation | Measure.classifications and the matching occupationLabel input |

Thirty large classification inputs are deprecated. Their enum definitions remain available for existing operations. New classification values are returned as data. Small reviewed enums still provide autocomplete. The public catalogue lists published metadata and its links to the graph. The private import plans, credentials and execution policy stay outside the active public graph. Deprecation does not restrict access to legacy public identifiers.

See [coverage and licences](coverage.md) for publication-specific notes.
