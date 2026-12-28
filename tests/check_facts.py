"""Audit typed annual facts, aliases, evidence and representative cross-domain paths against the running graph."""

import json
import sys
import urllib.request

url = sys.argv[1] if len(sys.argv) > 1 else "http://127.0.0.1:3000/graphql"
opener = urllib.request.build_opener(urllib.request.ProxyHandler({}))


def run(query):
    body = json.dumps(dict(query=query)).encode()
    with opener.open(
        urllib.request.Request(url, body, {"Content-Type": "application/json"}),
        timeout=30,
    ) as r:
        result = json.load(r)
    assert "errors" not in result, str(result.get("errors"))[:350]
    return result["data"]["sweden"]


cases = {
    "medicineSupply.supplyNotices": "shortages cessations",
    "medicineSupply.dentalPrescribing": "antibacterials penicillinV",
    "dentalCare.dentalVisits": "visits examined",
    "dentalCare.childDentalHealth": "ageThree ageSix ageTwelve",
    "childcare.preschoolEnrolment": "children groupSize",
    "childcare.afterSchoolEnrolment": "younger older",
    "childcare.enrolledChildCosts": "preschool afterSchool",
    "childhood.placements": "foster residential",
    "elections.turnoutReference": "parliament europe",
    "elections.womenOnCouncils": "municipal regional",
    "publicAdministration.utilityInvestments": "water waste",
    "tourism.visitorPressure": "nights arrivals",
    "business.turnoverScale": "total perResident",
    "energy.renewableCapacity": "solar wind",
    "energy.energyUse": "total transport",
    "nature.culturalLandscapes": "reserves area",
    "artsEducation.artsStudents": "students completions",
    "artsEducation.artsProgression": "oneYear threeYears",
    "culture.youthActivities": "cinema margin",
    "digital.businessRobots": "industrial service",
    "hospitalCare.clinicalStaffing": "contracted worked",
    "primaryCare.primarySpending": "total generalPractice",
    "hospitalCare.specialistSpending": "somatic psychiatric",
    "hospitalCare.specialistAdmissions": "somatic psychiatric",
    "hospitalCare.jointReplacement": "knee hip",
    "consumerProducts.alcoholSales": "includingBeer excludingBeer",
    "consumerProducts.outletCounts": "alcohol tobacco",
    "livingHabits.recentDrinking": "currentMethod earlierMethod",
    "livingHabits.gamblingProblems": "share responses",
    "health.tickBorneEncephalitis": "breakthrough other unknown",
    "regionalFinance.operatingResults": "taxRevenue result",
    "regionalFinance.financialPosition": "equityRatio includingPensions",
    "regionalFinance.productionCosts": "health total",
    "publicAdministration.regionalStaffing": "employees equivalents",
    "publicAdministration.welfareEmployment": "education health socialServices",
    "education.schoolRegister": "active planned",
    "transport.specialTransport": "holders use",
    "health.healthFinancing": "total outOfPocket",
    "health.cancerDeaths": "breast prostate",
    "health.respiratorySeasons": "covid influenza",
    "health.tobaccoHabits": "smoking snuff",
    "hospitalCare.waitingTimes": "firstContact procedure",
    "primaryCare.responseTimes": "assessment calls",
    "incomeSupport.sicknessBurden": "days share",
    "maternalHealth.infantSurvivalRates": "girls boys",
    "healthEquity.treatmentNeeds": "medical dental",
    "housing.homeProtection": "insured margin",
    "culture.leisureHabits": "travel reading",
    "civilSociety.politicalParticipation": "members discussion",
    "work.jobConditions": "mentalStrain lifting",
    "publicSafety.safetySurvey": "exposure stayedIn",
    "publicAdministration.serviceCosts": "parks tourism",
    "publicSafety.crimeReports": "all burglary",
    "transport.roadAccess": "chargers ultraFast cycleways",
    "transport.carsPerResident": "all electric",
    "connectivity.gigabitAccess": "dense sparse",
    "housing.tenureMix": "rental cooperative",
    "propertyMarket.propertyTransfers": "houses holidayHomes",
    "assistiveTechnology.mobilityAids": "rollators walkingFrames",
    "assistiveTechnology.sensoryAids": "hearingAids videoMagnifiers",
    "water.sectorUsePerResident": "households industry",
    "nature.surfaceProtection": "land inlandWater",
    "researchAndDevelopment.researchIntensity": "business higherEducation",
    "environment.airReleases": "nitrogenOxides ammonia",
    "climate.sectorFootprint": "transport industry",
    "householdEconomy.neighbourhoodIncome": "majorChallenges veryGoodConditions",
    "healthEquity.earlyMortality": "majorChallenges veryGoodConditions",
    "education.areaProgression": "majorChallenges veryGoodConditions",
    "lifeExpectancy.areaLongevity": "majorChallenges veryGoodConditions",
    "digitalInclusion.internetReach": "home recent",
    "digitalInclusion.digitalSkills": "basicOrHigher margin",
    "digitalInclusion.privacyChoices": "location advertising",
    "digitalInclusion.homeDevices": "television console",
    "commerce.shoppingHabits": "recent never",
    "housing.winterReference": "kirunaOneDay kirunaSevenDays stockholmOneDay stockholmSevenDays malmoOneDay malmoSevenDays",
    "housing.apartmentMix": "oneRoom twoRooms threeRooms",
    "housing.rentSurvey": "annual margin private municipal change changeMargin",
    "propertyMarket.reassessment": "industrialUnits industrialRatio farmUnits farmRatio",
    "forestry.treeDensity": "outside all",
    "forestry.siteProductivity": "inside outside all",
    "forestry.regeneration": "cultivated other",
    "forestEcology.woodHabitat": "inside outside",
    "forestEcology.vegetationLayers": "bottom field",
    "environmentalHealth.weeklySymptoms": "headache fatigue",
    "environmentalHealth.indoorHeat": "houses flats flatLower flatUpper",
    "environmentalHealth.greenAccess": "withDisability withoutDisability",
    "climate.concernByEducation": "compulsory secondary higher",
    "culture.biographies": "people women men unspecified families",
    "studentDebt.annuityDebt": "recentBorrowers recentBalance earlierBorrowers earlierBalance",
    "studentDebt.schemeAssessments": "recent earlier",
    "studentDebt.recoveryDebt": "people balance",
    "adultEducation.programmeAdmissions": "applicants eligible admitted",
    "adultEducation.programmeResults": "entrants students graduates rate",
    "adultEducation.furtherStudy": "eligible continued university",
    "adultEducation.studyAssociations": "people circles",
    "energy.generationMix": "hydro wind solar total",
    "agriculture.historicalWinterWheat": "area yield harvest",
    "agriculture.farmTenure": "owned leased mixed",
    "elections.votingAcrossElections": "adults young",
    "householdEconomy.povertyIndicators": "relative persistentRelative basicNeeds persistentBasicNeeds",
    "work.workingConditions": "noise physical strain care",
    "work.joblessness": "unemployed longTerm",
    "work.youthParticipation": "people share",
    "maternalHealth.antenatalParticipation": "early support smoking",
    "health.infectionNotifications": "tickBorneEncephalitis tuberculosis",
    "healthEquity.trafficSleep": "women men",
    "schoolLife.breakfast": "girls boys",
    "schoolLife.pupilConfidence": "girls boys",
    "work.developerProfile": "skills titles groups",
    "work.occupationPay": "basic monthly employees",
    "work.familyHours": "women men",
    "work.matching": "employees full partial",
    "transport.registrations": "listed removed",
    "demography.marriageCalendar": "june july august",
    "demography.adoptions": "all children adults",
    "demography.mortality": "infants allAges",
    "environmentalHealth.childHealth": "good asthma pollen",
    "environmentalHealth.childOutdoors": "access visits",
    "environmentalHealth.childHousing": "damp heat",
    "environmentalHealth.schoolTravel": "active car other",
    "studentFinance.schoolYearAid": "extra boarding",
    "studentFinance.academicRetraining": "recipients paid",
    "studentFinance.academicSchool": "recipients paid",
    "studentFinance.academicFunding": "recipients domestic abroad paid exchange",
    "studentFinance.academicEntry": "recipients paid",
    "consumerProducts.pouches": "listings median",
    "environment.collectionNetwork": "stations",
    "environment.packaging": "supply collected recycled rate",
    "environment.nitrogenOxides": "machinery power domestic international products",
    "agriculture.fertiliser": "nitrogen phosphorus potassium",
    "agriculture.nitrogen": "available mineral manure",
    "forestry.assessments": "units area value",
    "nature.designations": "county local",
    "energy.energyWithTransport": "total electricity biofuels",
    "environmentalEconomy.regionalOutput": "valueAdded employed",
    "economy.investment": "current constant volumeChange",
    "climate.consumptionTotal": "emissions",
    "climate.productUse": "emissions",
    "healthEquity.mentalWellbeing": "stress distress wellbeing",
    "healthEquity.healthByIncome": "lowest highest",
    "livingHabits.activityLevels": "active sedentary",
    "socialConditions.trust": "people institutions",
    "healthEquity.medicalAccess": "share lower upper responses",
    "healthEquity.diabetes": "newCases prevalence",
    "weather.extremes": "maximum minimum summerDays iceDays frostDays",
    "justice.appealDecisions": "granted refused",
    "courtPerformance.pendingAppeals": "total overSixMonths",
    "familySupport.sharedDays": "share children population",
    "incomeSupport.firstAwards": "activity sickness",
    "incomeSupport.employerRelief": "employers compensation",
    "personalAssistance.paymentsByAge": "recipients payments",
    "schoolLife.schoolwork": "stress lower upper responses bullied teachers",
    "schoolLife.wellbeing": "satisfied symptoms health",
    "schoolLife.habits": "active vegetables softDrinks",
    "childhood.homeExperience": "ownRoom costBarrier",
    "culture.youthParticipation": "cinema museum",
    "childhood.adoptions": "duringYear children",
    "childhood.familyBenefits": "shareOfIncome coverage",
    "childhood.lowIncome": "current persistent",
    "housing.youthHousing": "crowding",
    "education.gradeAverages": "girls boys",
    "migration.labourMigration": "children",
    "business.innovation": "enterprises share margin",
    "digital.environmentalTools": "energy",
    "environmentalHealth.homes": "damp mould",
    "environmentalHealth.noise": "road rail",
    "environmentalHealth.hearing": "loss aids",
    "environmentalHealth.symptoms": "nickel",
    "environmentalHealth.sun": "noBurns",
    "environmentalHealth.drinkingWater": "privateWells tested",
    "environmentalHealth.tobacco": "daily",
    "environmentalHealth.outdoors": "access lower upper responses",
    "climate.attitudes": "concern action",
    "water.groundwater": "nitrate nitrateSites chloride alkalinity",
    "studentFinance.schoolPayments": "recipients payments",
    "studentDebt.collection": "receipts charged paid share writtenOff",
    "energy.gasSwitching": "customers installations",
    "nature.management": "municipal county",
    "environmentalEconomy.industryTotals": "exports production",
    "housing.constructionPrices": "apartments",
    "householdEconomy.personalIncomes": "median mean",
    "taxation.taxBases": "taxableIncome finalTax",
    "adultEducation.vocationalCourses": "applicants eligible starts",
    "work.healthProblems": "share uncertainty",
    "environment.networks": "air pollutants radiation farmland",
    "health.notifications": "salmonella rate campylobacter",
    "housing.occupancy": "households meanSize coverage",
    "housing.expenseItems": "rent rentMargin",
    "housing.incomeAfterHousing": "disposable residual",
    "childhood.parentsAtWork": "mother father",
    "childhood.livingSpace": "children space",
    "commerce.invoiceCurrencies": "imports exports",
    "work.workforce": "women men",
    "digital.internetUse": "adequate margin",
    "digital.remoteSystems": "email",
    "digital.greenPurchasing": "share",
    "digital.webServices": "catalogue",
    "studentFinance.boarding": "students paid",
    "studentFinance.retraining": "students paid",
    "studentFinance.studyAbroad": "students paid",
    "studentFinance.entrySupport": "students paid",
    "culture.services": "publicVisits publicReports integratedVisits integratedReports universityVisits universityReports",
    "health.dentalProtection": "recipients share",
    "incomeSupport.annuityOutcomes": "decisions granted grantShare",
    "incomeSupport.programmeBenefits": "recipients payments",
    "educationFinance.expenditure": "total gdpShare compulsory upperSecondary",
    "disabilityAndWork.labourForce": "withDisability withDisabilityMargin withoutDisability withoutDisabilityMargin",
    "digitalInclusion.homeAccess": "withDisability others",
    "healthEquity.unmetNeeds": "medical medicalComparison dental dentalComparison",
    "justice.judgments": "district appeal",
    "justice.hearingWork": "cases hours",
    "courtPerformance.priority": "district appeal administrative",
    "courtPerformance.youthCases": "cases medianMonths upperQuartileMonths",
    "courtPerformance.pendingCases": "total overYear overTwoYears",
    "publicAdministration.staffing": "policeEmployees policeFullTimeEquivalents taxEmployees taxFullTimeEquivalents",
    "transport.passengerTraffic": "departures domestic international seats",
    "transport.stopAccess": "residents dwellings",
    "weather.rainfall": "abisko gothenburg stockholm",
    "energy.biofuelUse": "industry pulp",
    "energy.vehicleFuels": "compressed liquefied",
    "nationalWealth.balance": "netWorth assets liabilities householdNetWorth",
    "governmentAccounts.fiscalBalance": "revenue expenditure netLending",
    "governmentAccounts.spending": "consumption investment",
    "finance.socialBenefits": "total cash inKind",
    "economy.production": "employment hours labourCosts",
    "housing.householdCosts": "median share renters",
    "householdEconomy.inequality": "gini withoutGains percentileRatio",
    "researchAndDevelopment.workforce": "people fullTimeEquivalents",
    "researchAndDevelopment.expenditure": "total business higherEducation",
    "publicOpinion.polling": "socialDemocrats socialDemocratReports moderates moderateReports liberals liberalReports centreParty centrePartyReports christianDemocrats christianDemocratReports leftParty leftPartyReports greenParty greenPartyReports swedenDemocrats swedenDemocratReports feministInitiative feministInitiativeReports",
    "personalAssistance.coverage": "recipients weeklyHours",
    "personalAssistance.firstAwards": "awards weeklyHours",
    "careAbroad.reimbursements": "medicalRecipients medicalPayments dentalRecipients dentalPayments",
    "incomeSupport.compensation": "activityGranted activityRefused sicknessGranted sicknessRefused",
    "nonLifeInsurance.operations": "premiums claims",
    "commerce.partnerTrade": "exports imports",
    "propertyMarket.homeSales": "apartments medianApartmentPrice meanApartmentPrice houses meanHousePrice",
    "propertyMarket.farmland": "sales meanPrice",
    "housing.buildingPrices": "land building total",
    "publicSafety.eveningSafety": "women men",
    "digital.securityPolicies": "documented insured",
    "productSafety.childSeats": "tested good poor",
    "primaryCare.survey": "clinics invitations responses",
    "publicAdministration.environmentalCases": "incoming decided pending",
    "externalAccounts.balances": "current trade financial",
    "externalAccounts.position": "assets liabilities net",
    "directInvestment.stocks": "outward inward",
    "leadership.listedBoards": "chairs members executives",
    "leadership.agencyHeads": "women men",
    "business.startups": "women men",
    "higherEducation.doctorates": "women men",
    "higherEducation.professors": "women men",
    "adultEducation.languageCourses": "women men",
    "adultEducation.qualifications": "women men",
    "education.preschoolStaff": "women men",
    "householdEconomy.saving": "net excludingPensions",
    "work.payDistribution": "women men",
    "work.weeklyHours": "women men",
    "education.progression": "preschool eligible graduated",
    "immunisation.coverage": "hpv mmr",
    "injuryPrevention.treatment": "olderFalls youthAccidents",
    "housing.crowding": "adults childrenAndYouth",
    "healthEquity.incidence": "heartAttack stroke",
    "healthEquity.earlyDeaths": "lowest highest",
    "lifeExpectancy.atBirth": "women men",
    "maternalHealth.childbirth": "cases share",
    "maternalHealth.infancy": "firstWeek firstYear",
    "studentDebt.balances": "borrowers debt",
    "studentDebt.assessments": "borrowers amount",
    "courtPerformance.districtTimes": "criminal civil",
    "courtPerformance.fastTrack": "decisions fromOffence fromIndictment",
    "elderCare.serviceCoverage": "women men",
    "marineWildlife.examinations": "seals cetaceans porpoises",
    "forestEcology.berries": "bilberries lingonberries",
    "forestEcology.defoliation": "pine spruce",
    "forestry.ownership": "all individual",
    "climate.domesticFootprint": "food transport",
    "water.resources": "used households industry withdrawn",
    "environmentalEconomy.sector": "employed valueAdded",
    "energy.industry": "energy electricity perEmployee",
    "nature.protectedShares": "land sea",
    "connectivity.broadband": "national sparse dense fibre",
    "connectivity.mobile": "voice fiveG data",
    "digitalInclusion.participation": "asksForHelp helpAnswers included inclusionAnswers",
    "healthEquity.incomeGradient": "lowest highest lowestLower lowestUpper highestLower highestUpper lowestResponses highestResponses",
    "healthEquity.wellbeing": "employed unemployed",
    "livingHabits.diet": "fruitAndVegetables seafood",
    "livingHabits.activity": "lowest highest",
    "livingHabits.nicotine": "vaping smoking",
    "socialConditions.security": "jobLossConcern crisis",
    "socialConditions.support": "loneliness lacksSupport",
    "migration.flows": "arrivals departures net",
    "migration.reasons": "all work studies",
    "environment.wasteEmissions": "nitrogenOxides fineParticles",
    "education.assessment": "mathPoints mathTest gradeSixMath",
    "hospitalCare.inpatient": "admissionRate meanStay days",
    "hospitalCare.staffing": "nurses nurseEquivalents",
    "hospitalCare.experience": "overallImpression participation",
    "hospitalCare.treatment": "postnatalVisitShare breastScreeningDetection bloodPressureTarget",
    "hospitalCare.costs": "costPerPoint",
    "householdEconomy.income": "medianDisposableIncome povertyRisk highIncomeShare",
    "householdEconomy.consumption": "total foodAndNonAlcoholicDrinks",
    "childhood.livingConditions": "withAssistance withLowIncome",
    "pensions.entitlements": "opening closing",
    "pensions.insurance": "netPremiums fundIncome fundCosts",
    "recreationalFishing.activity": "fishers days spending",
    "recreationalFishing.catchTotals": "inland inlandMargin marine marineMargin",
    "agriculture.resources": "irrigation",
    "agriculture.pressures": "nitrogen phosphorus",
    "researchFunding.decisions": "applications approved declined approvalRate",
    "researchFunding.allocations": "amount projects",
    "researchFunding.opportunities": "calls publicCalls",
    "publicAdministration.purchasing": "respondents supplierInvoices electronicInvoices electronicOrders",
    "energy.prices": "north northCentral central south northCoverage northCentralCoverage centralCoverage southCoverage",
    "publicSafety.safety": "policeConfidence assaultShare damageReports",
    "publicSafety.response": "ambulanceMinutes rescueMinutes rescueDispatchMinutes",
    "transport.transit": "accessShare journeysPerResident",
    "elderCare.support": "coverage homeHelpSatisfaction residentialSatisfaction",
    "socialAssistance.support": "recipients totalPaid perHousehold",
    "health.risks": "stroke heartAttack fallsInOlderPeople prematureMortality",
    "work.jobs": "youthEmployment registeredYouthUnemployment employment20To65",
    "education.graduation": "threeYears fourYears",
    "business.enterprises": "count turnover valueAdded",
    "civilSociety.organisations": "count employees",
    "digital.workplace": "websites remoteMeetings websiteMargin",
    "taxation.income": "taxableEarnedIncome capitalGains commutingDeduction",
    "taxation.allowances": "fullDay halfDay lunchOrDinner",
    "taxation.vat": "returns taxpayers",
    "environment.buildings": "greenhouseGases energy renewableEnergy",
    "water.coast": "nitrogen phosphorus meanFlow",
    "education.schoolResults": "gradeNineMath gradeNineSwedish gradeNineEnglish gradeSixMath",
    "culture.libraries": "libraries visitsPerResident loansPerResident activeBorrowerShare ebookLoansPerResident",
    "familySupport.leave": "parentalDays parentalRecipients sickChildDays sickChildRecipients pregnancyDays",
    "familySupport.care": "childCareRecipients maintenanceChildren carers",
    "incomeSupport.sickness": "recipients netDays payments initialDecisions",
    "health.dentalCare": "supportRecipients practitioners payments regionalDentists",
    "health.services": "availableBeds primaryDoctorVisits psychiatricBeds dayVisits",
    "nature.protection": "nationalParks protectedLandShare protectedSeaShare natureReserves",
    "water.connections": "publicWater publicSewer",
    "incomeSupport.insurance": "recipients medianWait benefitCases repaymentRecipients repaymentClaims",
    "labourMarket.insurance": "recipients medianWait benefitCases repaymentRecipients repaymentClaims",
    "debtEnforcement.collection": "people outstanding wageGarnishments longTermDebtors reliefApplications",
    "transport.driving": "holders revoked revokedWithWaitingPeriod revokedWithoutWaitingPeriod",
    "elections.participation": "riksdag regionalCouncils municipalCouncils europeanParliament eligibleForRiksdag",
    "commerce.goods": "exports imports balance",
    "commerce.services": "exports imports balance",
    "demography.population": "residents births deaths immigration emigration citizenshipChanges",
    "demography.families": "totalFertility motherAgeAtFirstBirth fatherAgeAtFirstBirth marriages divorces infantMortality",
    "housing.market": "housePrices seasonalHomePrices farmPrices medianRent meanRent housingCostShare vacancyShare",
    "housing.construction": "apartments smallHomes",
    "justice.courts": "filed decided pending pendingOverSixMonths pendingOverOneYear pendingOverTwoYears",
    "justice.bankruptcies": "filed concluded pending",
    "justice.criminal": "filed decided pending mainHearings detentionHearings appealRate",
    "forestry.inventory": "livingTimber scotsPine norwaySpruce lodgepolePine broadleaves",
    "forestry.balance": "growth losses felledLivingTrees naturalLosses",
    "energy.grid": "batteryPower storageCapacity exitPoints interruptionMinutes interruptions unplannedMinutes customers",
    "energy.districtEnergy": "coolingCapacity coolingProduction coolingDeliveries heatPumpOutput heatingLosses",
    "labourMarket.salary": "mean median percentile10 percentile25 percentile75 percentile90",
    "work.salary": "mean median percentile10 percentile25 percentile75 percentile90",
    "digital.adoption": "ai aiMarginOfError machineLearning cloudServices cloudMarginOfError enterprisePlanning",
    "energy.electricity.production": "wind solar nuclear hydro netSupply imports renewableShare",
    "energy.electricity.consumption": "total industrial finalExcludingLosses",
    "energy.transition": "renewableShare electricityShare transportShare energyUsePerPerson",
    "transport.passengerCars": "inUse emissions",
    "transport.mobility": "busesInUse motorcyclesInUse roadDeaths domesticEmissions renewableShare",
    "climate.emissions": "national domesticTransport industry agriculture waste landUseBalance electricityAndHeat",
    "environment.environmentalQuality": "nitrogenOxides wastewaterTreatmentShare",
    "industry": "electricityUse emissions",
    "economy.output": "gdp realGrowth realPerPerson consumerPriceIndex incomeQuintileRatio",
    "finance.monetaryConditions": "policyRate kronorPerEuro kronorPerDollar kronorPerNorwegianKrone debtShareOfGdp taxShareOfGdp",
    "health.outcomes": "lifeExpectancy spendingShare goodHealthShare physicallyActiveShare stressShare",
    "labourMarket.participation": "employmentRate unemploymentRate genderEmploymentGap womensRelativePay",
    "education.learning": "tertiaryEducationShare researchShareOfGdp researchBudget",
    "studentFinance.support": "recipients payments transitionRecipients",
    "agriculture.farming": "organicShare winterWheatYield emissions",
    "tourism.accommodation": "hotelNights campingNights hotelRevenue foreignHotelArrivals domesticHotelArrivals",
    "weather.temperatures": "abisko gothenburg stockholm",
}
sample = """{year value unit status reason ruleVersion source{publisher}
  evidence{isSelected observation{value source{publisher}}}
  series{unit at(year:YEAR){value}}}"""


def verify(fact, year):
    assert fact["year"] == year and fact["ruleVersion"]
    selected = [e["observation"] for e in fact["evidence"] if e["isSelected"]]
    if fact["status"] == "AVAILABLE":
        assert (
            len(selected) == 1
            and selected[0]["source"] == fact["source"]
            and fact["reason"]
        )
        observed = fact["series"]["at"]["value"]
        assert observed is not None
        if fact["unit"] == "persons" and fact["series"]["unit"] == "thousands":
            observed *= 1000
        else:
            assert fact["unit"] == fact["series"]["unit"]
        assert (
            abs(observed - fact["value"]) < 1e-6
            and selected[0]["value"] == fact["value"]
        )
    else:
        assert not selected and all(
            fact[key] is None for key in ("value", "source", "reason")
        )
        if fact["status"] == "CONFLICT":
            assert len(fact["evidence"]) >= 2
        else:
            assert fact["status"] == "NO_OBSERVATION" and not fact["evidence"]


count = 0
for path, fields in cases.items():
    parts = path.split(".")
    for year in (1950, 2022, 2023, 2024, 2025, 2026):
        body = " ".join(k + sample.replace("YEAR", str(year)) for k in fields.split())
        query = (
            "{sweden{"
            + "{".join(parts)
            + "(year:"
            + str(year)
            + "){"
            + body
            + "}" * (len(parts) + 2)
        )
        result = run(query)
        for part in parts:
            result = result[part]
        for field in fields.split():
            verify(result[field], year)
            count += 1
ages = run("{sweden{labourMarket{ageGroups{from to}}}}")["labourMarket"]["ageGroups"]
for age in ages:
    for sex in ("FEMALE", "MALE", "ALL"):
        body = " ".join(
            k + sample.replace("YEAR", "2024")
            for k in ("rate", "persons", "rateMarginOfError", "personsMarginOfError")
        )
        age_arg = "age:{from:%s,to:%s}" % (age["from"], age["to"])
        result = run(
            "{sweden{labourMarket{unemployment(year:2024,sex:"
            + sex
            + ","
            + age_arg
            + "){"
            + body
            + "}}}}"
        )
        for fact in result["labourMarket"]["unemployment"].values():
            verify(fact, 2024)
            count += 1
print(
    "Verified",
    count,
    "annual facts including all published labour force age and sex combinations",
)
