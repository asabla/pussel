# Pussel

Pussel is a local, read-only Swedish data graph with a single **/graphql** endpoint. It runs Hot Chocolate 16 on .NET 10, a separate import worker and PostgreSQL 17. Discover Swedish statistics through named subjects, measures and breakdowns in GraphQL. All revision 3 operations remain available.

## Try it with Docker Compose

Unzip the Compose release, enter the folder containing `compose.yaml`, then run

```sh
docker compose up --build
```

Open [Nitro](http://127.0.0.1:3000/graphql/), choose **Create Document**, and run **AccessAndHealth**. The prebuilt package needs Docker Compose v2 and the PostgreSQL and .NET runtime images. The source package also supports the same command and needs access to NuGet from the build container.

## Explore Sweden

### Comparing health and income

Create a document in Nitro and run **AccessAndHealth**. It shows broadband coverage, self-rated health and migration. Each number includes a year, unit, status and publisher. The health example uses 2024, the latest survey year available through the end of 2025.

Search for `hälsa inkomst`, `mental health unemployed` or `bredband glesbygd`. Use the measure’s breakdowns to see valid choices, then copy a returned selector into a comparison. The following search limits results to the health inequalities domain. Remove the topic to search all subjects.

```graphql
# Search in Swedish or English. Copy a selector into sweden.compare.
query ExploreHealth($term: String = "hälsa inkomst") {
  discover(search: $term, topic: "healthEquity", first: 5) {
    edges {
      node {
        path name description
        concept { name related { name } }
        breakdowns { dimension options }
        series(first: 3) {
          edges {
            node {
              name selector
              latest { year value unit status source { publisher } }
            }
          }
        }
      }
    }
  }
}
```

This comparison uses the lowest and highest income fifths, both sexes together and the same age range of 16–84 years.

```graphql
# Self-reported health and activity within the same two income fifths, ages 16–84.
query IncomeAndHealth {
  sweden {
    compare(fromYear: 2016, toYear: 2025, series: [
      {named: LOW_INCOME_HEALTH}
      {named: HIGH_INCOME_HEALTH}
      {named: LOW_INCOME_ACTIVITY}
      {named: HIGH_INCOME_ACTIVITY}
    ]) {
      commonYears
      columns { series { name unit categories { dimension value } } }
      rows { year readings { value status } }
    }
  }
}
```

| Survey year | Good health, lowest fifth | Good health, highest fifth | Active, lowest fifth | Active, highest fifth |
| --- | ---: | ---: | ---: | ---: |
| 2018 | 59.7% | 80.4% | 49.7% | 73.3% |
| 2020 | 62.1% | 82.6% | 50.4% | 77.8% |
| 2021 | 62.3% | 82.3% | 51.8% | 77.2% |
| 2022 | 60.0% | 80.4% | 53.2% | 77.7% |
| 2024 | 57.1% | 77.8% | 50.4% | 75.5% |

Good health includes people reporting good or very good general health. Active means at least 150 minutes a week. In 2024 the differences were 20.7 percentage points for self-rated health and 25.1 points for physical activity. The survey estimates are self-reported and unadjusted for age. Group differences alone cannot establish what caused them.

For the 2024 health estimate the published confidence limits are 54.9–59.2% in the lowest fifth and 76.6–78.9% in the highest. The corresponding response counts were 2,051 and 4,826. Query the limits and counts in `healthEquity.incomeGradient(year: 2024)`. Use the supplied survey estimates directly. The number of responses is not a population weight.

### Broadband coverage and online participation

```graphql
query BroadbandBySettlement {
  sweden {
    connectivity {
      broadband(year: 2025) {
        national { value unit }
        sparse { value unit }
        dense { value unit }
        fibre { value unit }
      }
    }
  }
}
```

In 2025, 99.61% of households had access to 100 Mbit/s broadband. The figure was 96.12% in sparsely built areas and 99.95% in densely built areas. The 3.83 percentage point gap was smaller than the 24.01 point gap in 2023. Access describes available infrastructure. Subscription and use require separate evidence.

| Question | Route under `sweden` | What to check |
| --- | --- | --- |
| Where is broadband available? | `connectivity.broadbandSpeeds` and `connectivity.networkAccess` | Pick households or workplaces. Proximity, available service and fibre in the building are separate measures. |
| Where is mobile service available? | `connectivity.mobileCoverage` | National area shares for November 2025. Keep the assumed signal loss constant. The area excludes Vänern, Vättern, Mälaren and the Baltic Sea. |
| Who asks for help online? | `digitalInclusion.participation(year: 2022)` | 2,578 yes responses among 12,410 answers, including unsure responses. Online participants cannot represent everyone over 65. |
| How does employment relate to wellbeing? | `healthEquity.wellbeing(year: 2024)` | Compare employed and unemployed respondents. The employment breakdown refers to ages 16–64. |
| What other survey breakdowns exist? | `livingHabits.exercise` and `socialConditions.financialStrain` | Income and birthplace cover ages 16–84. Education covers ages 25–84. The job loss question covers employed people aged 16–64. |
| How many people moved? | `migration.flows(year: 2025)` | Registered moves into and out of Sweden were 89,434 and 77,483. Published net migration was 11,951. The country of movement may differ from citizenship or birthplace. |
| Why did people move? | `migration.residenceGrounds` | The table covers people with non-Nordic citizenship. The reception system counts people enrolled at year-end. |
| How much pollution comes from waste? | `environment.wasteEmissions(year: 2025)` | Nitrogen oxides and fine particles are measured in tonnes. Other pollutant series use different units. |

The national survey is intermittent. Missing years return `NO_OBSERVATION`. The online participation survey is indexed to its October 2022 start. Its downloadable file contains 12,580 rows, fewer than the wider survey described in the catalogue. Blank answers are excluded for each question. All ages includes respondents under 65 and those with missing ages. No individual answers or free-text fields are published.

All-age migration flows cover 2000–2025. Follow the source on the observation for the correct publication. The 2025 data uses new age bands and disclosure protection. Published totals can differ from sums of components.

### Comparing school results and household conditions

The earlier example in `examples/Fjord.graphql` shows the latest available year for each selected series and checks price coverage for 2024. The year can differ between measures. To see the years they have in common, use `compare`.

```graphql
# Check commonYears and status before comparing the two grade measures.
# National averages cannot explain differences between individual pupils.
query EducationAndLivingConditions {
  sweden {
    compare(fromYear: 2016, toYear: 2025, series: [
      {named: GRADE_NINE_MATH_POINTS}
      {named: GRADE_NINE_MATH_TEST}
      {named: CHILDREN_WITH_LOW_INCOME}
      {named: POVERTY_RISK}
    ]) {
      commonYears
      columns { series { name unit categories { dimension value } } }
      rows { year readings { value status source { publisher } } }
    }
  }
}
```

| Year | Final maths grade points | National maths test points | Children aged 0–17 with low income standard | Population at risk of poverty |
| --- | ---: | ---: | ---: | ---: |
| 2022 | 12.2 | 11.2 | 161,260 | 14% |
| 2023 | 12.2 | 11.9 | 145,385 | 13% |
| 2024 | 12.1 | 11.6 | 130,089 | 13% |
| 2025 | 12.0 | 11.4 | — | — |

The three common years are 2022–2024. Between 2022 and 2024 the number of children living at home in households below the basic cost threshold fell by 31,171. The poverty risk column uses a different, relative income threshold and covers people in full-year households. The two school series describe grade 9 nationally. These aggregates cannot link a pupil’s results to family income.

### Research and innovation

Search `discover(search: "forskningsbidrag")` for the grant decision and funding measures. The concept links lead to related statistics. Select the purpose or recipient group in the measure breakdown to narrow the results.

```graphql
# Applications and calls have different publishers and denominators.
query ResearchAndInnovation {
  sweden {
    annual(fromYear: 2020, toYear: 2025) {
      year
      researchFunding {
        grantApplicationsDecided { value }
        grantApprovalRate { value unit }
        innovationCalls { value }
      }
    }
  }
}
```

Formas recorded 418 approvals out of 2,789 decisions in 2025 (14.99%). The year refers to the decision date. Use `researchFunding.allocations(year: 2025)` for amounts committed for that year. Projects can span sectors and years. Vinnova recorded 89 calls with 2025 publication dates. Older calls may have been entered retrospectively. Each series covers its reporting agency. Dividing approvals by calls would mix unrelated populations.

### More questions to try

| Question | Route under `sweden` | Interpretation |
| --- | --- | --- |
| Where were wholesale prices higher? | `energy.prices(year: 2024)` | The mean was €25.32/MWh in the north and €50.20/MWh in the south. Coverage was 98.72% and 99.07%. Each mean uses its own observed hours. |
| How much did agencies use electronic purchasing? | `publicAdministration.purchasing(year: 2025)` | 154 respondents reported 5,364,191 electronic invoices and 1,175,605 electronic orders. One agency reported more electronic than total invoices. |
| How long do patients stay? | `hospitalCare.inpatient(year: 2025)` | A stay averaged 5.05 days. Use `hospitalActivity` for the age breakdown. One person can have multiple stays. |
| What did households spend? | `householdEconomy.consumption(year: 2024)` | Spending is in millions of current kronor. Use `householdSpending` for price and volume changes. |
| What pension rights accrued? | `pensions.entitlements(year: 2024)` | Opening and closing rights are stocks. Their difference includes revaluations. |
| How much fish was caught? | `recreationalFishing.catchTotals(year: 2024)` | Survey totals include fish released. Read each estimate alongside its margin of error. |
| What was the nutrient balance? | `agriculture.pressures(year: 2022)` | Compare nitrogen and phosphorus per hectare. Agricultural water measures cover different years. |
| Who received sustained income support? | `socialAssistance.sustainedAssistance` | Inspect sex, age and background. Some categories overlap. |

Svenska kraftnät provides day-ahead prices. Pussel samples minute zero of each available hour, including only the first quarter after the switch to quarter-hour prices. Use `energy.electricityPrices` for observed hours, coverage and the share of negative samples by zone. These are sample means. A time-weighted calculation would require all settlement intervals.

Digg purchasing totals cover agencies reporting all three counts in each year. The sample changes across 2022, 2024 and 2025. The distribution listed for 2023 contained 2024 data, so 2023 stays blank. Search `e-faktura` for the agency survey and the separate business survey.

### Discover related measures

Use [FindData](examples/FindData.graphql) with an English or Swedish search term. It returns definitions, related concepts, breakdowns, source notes and selectors for comparisons. For example, search for ambulance response, follow the link to related concepts and use an exact selector from a result.

```graphql
query FindResponseTimes {
  discover(search: "ambulans") {
    edges {
      node {
        path description
        concept { name related { name } }
        series(first: 5) {
          edges { node { name selector latest { year value unit } } }
        }
      }
    }
  }
}
```

Emergency response times are medians for the year ending in June. The ambulance series covers priority 1 calls. In 2025 the national median was 14.97 minutes. Public safety also covers confidence in the justice system, experiences reported in surveys and police reports. A report count and a survey percentage have different denominators.

For a comparison across domains, combine named measures with a breakdown such as an age band. The employment rate covers ages 20–24, while the registered youth unemployment rate uses the labour force aged 18–24. The diploma rate follows an entry cohort. These figures describe separate populations.

```graphql
query EducationAndWork {
  sweden {
    compare(fromYear: 2017, toYear: 2025, series: [
      {named: DIPLOMAS_IN_THREE_YEARS}
      {work: {employmentByAge: {age: "20–24", sex: "All"}}}
      {named: REGISTERED_YOUTH_UNEMPLOYMENT}
      {named: ASSISTANCE_PEOPLE}
    ]) {
      commonYears
      columns { series { name unit categories { dimension value } } }
      rows { year readings { value status source { publisher } } }
    }
  }
}
```

The four series overlap in 2023–2025. Sweden had 246,676 social assistance recipients in 2025. The spending measure uses thousands of kronor, while payments per household use kronor.

### Hotel demand and inflation

How much of the change in Swedish hotel revenue since 2019 reflects higher prices? Combine guest nights and lodging revenue with the consumer price index. The three series overlap for all seven years.

```graphql
# To express revenue in 2019 kronor, multiply by CPI(2019) / CPI(year).
query HotelDemand {
  sweden {
    compare(fromYear: 2019, toYear: 2025, series: [
      {named: HOTEL_NIGHTS}
      {named: HOTEL_REVENUE}
      {named: CONSUMER_PRICE_INDEX}
    ]) {
      commonYears
      columns { series { name unit } }
      rows { year readings { value status source { publisher portalUri } } }
    }
  }
}
```

| Sweden | 2019 | 2025 | Change |
| --- | ---: | ---: | ---: |
| Hotel guest nights | 39,515,192 | 43,138,234 | +9.2% |
| Lodging revenue, SEK billion | 26.45 | 34.25 | +29.5% |
| Revenue per guest night, 2019 SEK | 669 | 635 | −5.1% |

To reproduce the last row, divide revenue by guest nights and multiply by the CPI ratio for 2019 versus the comparison year. The 2025 ratio is 99.51 / 124.43. This adjusts for consumer prices across the economy. The result also reflects changes in guest mix and room occupancy. It cannot establish how the price of an individual room changed.

### Publications and coverage

```graphql
query SourcesByYear {
  sweden {
    tourism {
      hotelNights {
        observations(fromYear: 2020, toYear: 2025) {
          year value source { publisher title portalUri }
        }
      }
    }
    taxation {
      income(year: 2024) {
        taxableEarnedIncome { value unit source { publisher url portalUri } }
      }
    }
  }
}
```

- Five national accommodation totals continue through 2025. The original source covers 1978–2021 for hotels. The direct annual publication supplies 2022–2025. All five totals agree in 2021. The two publications allocate 2,346 nights differently between hotels and hostels in 2009. Pussel keeps the historical figures for that year. Other accommodation breakdowns can end earlier. Guest nights, arrivals, rooms and beds answer different questions.
- Tax assessments combine nine annual files for 2017–2025. Use the reading’s source to find the matching report. Published precision varies. Tax items and deductions overlap.
- Enterprise counts and turnover cover the business economy shown in the classification. Detailed industries overlap their parent groups. Activity units and legal enterprises are different statistical units. Digital recruitment difficulties concern ICT specialists. Survey margins of error use percentage points.
- The building footprint includes imports. Origin and activity are two ways to break down the same total. Water monitoring values apply to the named locations. Lake nitrogen methods are separate. Coastal totals can include Finnish contributions.
- Health registry rates use the population in each age and sex group. Compare like age adjustments. Elder care satisfaction measures the responses of people who answered the survey.

### Comparing services across Sweden

Run [PublicServices](examples/Services.graphql) for national school results, libraries, benefits, dental support, electricity interruptions and protected areas. All results are published for Sweden. No averaging of local percentages is involved.

A parent or analyst can start with the question “What share of pupils passed mathematics?” Search for `matematik` or `maths`, check the available classifications and follow the concept to related measures.

```graphql
query DiscoverMaths {
  discover(search: "matematik") {
    edges {
      node {
        path name seriesCount
        concept { name related { name } }
        series(first: 3) {
          edges { node { name selector latest { year value unit } } }
        }
      }
    }
  }
}
```

Choose the pass-rate group for shares, the grade group for marks, or the national test group for test scores. The general school results field covers 19 subjects in grades 6 and 9 across all schools, municipal schools and independent schools. Grade E is the pass threshold. For example, compare the published totals with a more specific selection. Use the exact labels shown by the classifications or copy a returned selector.

```graphql
query CompareMaths {
  sweden {
    compare(fromYear: 2019, toYear: 2025, series: [
      {named: MATH_PASS_RATE}
      {education: {subjectPassRates: {
        grade: "9", subject: "Mathematics", sector: "Independent", sex: "Women"
      }}}
    ]) {
      commonYears
      columns { series { name unit } }
      rows { year readings { value status } }
    }
  }
}
```

For a cross-domain example, run [CompareServices](examples/CompareServices.graphql). All five series have observations in 2019–2025. Units differ, so use each series’ own baseline for trend analysis. Shared years alone do not establish a causal relationship.

| Year | Grade 9 maths pass rate | Library visits per resident | Sick child leave, net days | Outage minutes per customer | Protected land share |
| --- | ---: | ---: | ---: | ---: | ---: |
| 2019 | 88.2% | 6.01 | 6,694,133 | 156.0 | 13.7% |
| 2020 | 89.7% | 3.99 | 8,309,870 | 93.4 | 13.8% |
| 2021 | 90.4% | 2.91 | 8,381,430 | 80.1 | 13.8% |
| 2022 | 88.7% | 4.33 | 8,563,171 | 95.2 | 13.9% |
| 2023 | 89.1% | 4.54 | 7,977,317 | 86.8 | 13.9% |
| 2024 | 87.2% | 4.63 | 7,294,545 | 85.0 | 14.2% |
| 2025 | 87.3% | 4.60 | 6,541,206 | 117.9 | 14.3% |

Figures are rounded for display. In 2025, customers experienced about 33 more minutes of interruptions on average than in 2024. The interruption frequency fell from 1.26 to 1.19 per customer over the same period. Compare the two separately through `energy.grid`.

```graphql
query CareAndWater {
  sweden {
    familySupport {
      leave(year: 2025) {
        parentalDays { value unit }
        sickChildDays { value unit source { publisher licence } }
      }
    }
    health { services(year: 2025) { availableBeds { value status } } }
    water { connections(year: 2024) { publicWater { value unit } publicSewer { value unit } } }
  }
}
```

Net days are full-day equivalents. People can claim multiple benefits or payment levels during the same year. Use the published totals. The bed series has no 2025 observation in this release. Missing, suppressed and out-of-coverage values are never counted as zero.

### Population, income support and debt

Open the **Society** example in Nitro. For a smaller comparison, ask for a few annual measures by name.

```graphql
query PopulationAndDebt {
  sweden {
    annual(fromYear: 2023, toYear: 2025) {
      year
      demography { residents { value } }
      incomeSupport { benefitRecipientsTotal { value } }
      debtEnforcement { peopleInDebt { value } debtBalance { value unit } }
    }
  }
}
```

| Year | Residents | People receiving unemployment benefits | People with debts in collection | Debt in collection, SEK billion |
| --- | ---: | ---: | ---: | ---: |
| 2023 | 10,551,707 | 235,185 | 417,248 | 119.1 |
| 2024 | 10,587,710 | 289,784 | 436,995 | 138.0 |
| 2025 | 10,605,529 | 311,463 | 449,703 | 154.1 |

The columns describe different populations. Pussel has no person-level links between them. The 2025 benefit figures span a change in insurance rules. Debt balances include people with unknown residence, so dividing them by the resident population requires care. The table rounds debt to billions for readability. GraphQL returns SEK.

Use `examples/IncomeAndDebt.graphql` to see which years have observations for every measure. The median benefit wait ends in 2024. The comparison retains the missing value in 2025.

| Area | Start under `sweden` | What to check |
| --- | --- | --- |
| Demography | `demography.population(year: 2025)` and `demography.families(year: 2025)` | Population is measured at year-end. Births, deaths and moves occur during the year. From 2025, disclosure control can produce small discrepancies across age groupings. |
| Income support | `incomeSupport.insurance(year: 2025)` or `labourMarket.insurance(year: 2025)` | Use the published recipient total. One person can receive multiple types of benefit. Survey unemployment is a different measure. |
| Debt enforcement | `debtEnforcement.collection(year: 2025)` | Outstanding debt is a balance. Relief applications count filings. Amounts in `stateClaims` represent new claims submitted during the year. |
| Elections | `elections.participation(year: 2022)` | Turnout is only observed for elections held in the specified year. Vote share denominators can vary by assembly. |
| Commerce | `commerce.goods(year: 2025)` and `commerce.services(year: 2025)` | Headline values are in millions of SEK. Detailed goods trade uses thousands of SEK. Product groups can include subgroups. |
| Transport | `transport.driving(year: 2025)` | Licence holder totals are rounded. The accident type breakdown includes fatalities through 2025 and injuries through 2024. The injury file reports only zeros after May 2025, so Pussel omits that year. |

### Discover election data

```graphql
query ElectionChoices {
  discover(search: "valdeltagande") {
    edges { node { name path concept { name } } }
  }
  sweden {
    elections {
      seats {
        classifications(dimension: "Party") { edges { node { value } } }
      }
      participation(year: 2022) { riksdag { year value unit status } }
    }
    findSeries(selection: {elections: {seats: {assembly: "Riksdag"}}}) {
      edges { node { name selector latest { year value unit } } }
    }
  }
}
```

The graph accepts the displayed labels. Copy a returned selector into a comparison, or use a named selection such as `RIKSDAG_TURNOUT`. The current release ends in 2025 even if a publisher also provides later years.

### Housing, courts and enterprise technology

Start with `examples/Expansion.graphql` in Nitro. For a time series, request several measures together. This query follows three published measures from 2023 to 2025.

```graphql
query NationalTrends {
  sweden {
    annual(fromYear: 2023, toYear: 2025) {
      year
      housing { annualRent { value unit } }
      justice { districtCourtFilings { value unit } }
      digital { aiUse { value unit } }
    }
  }
}
```

| Year | Median annual rent (SEK/m²) | Cases filed in district courts | Enterprises using AI |
| --- | ---: | ---: | ---: |
| 2023 | 1,246 | 220,192 | 10% |
| 2024 | 1,336 | 238,396 | 25% |
| 2025 | 1,419 | 250,312 | 35% |

The enterprise survey covers selected industries and firms with ten or more employees for this series. The 2025 margin of error is 2 percentage points. These measures describe different populations. Use them as separate trends.

| Question | Start under `sweden` | Interpretation |
| --- | --- | --- |
| How many homes were built? | `housing.construction(year: 2025)` | Apartments and small homes count completed dwellings. Other breakdowns can include the same homes. |
| How expensive is housing? | `housing.market(year: 2025)` | Compare rent per square metre and price indices separately. Housing cost shares and vacancies depend on the survey year. |
| How busy are the courts? | `justice.courts(year: 2025, level: DISTRICT)` | Filed and decided cases cover the year. Pending cases are open at year-end. Age thresholds overlap. Bankruptcy filings count matters and do not establish outcomes. |
| How much timber is growing? | `forestry.balance(year: 2022)` | Growth and losses are five-year annual means outside formally protected areas. Inventory volumes are stocks. Check changing land coverage in source notes. |
| Which technologies are businesses adopting? | `digital.adoption(year: 2025)` | AI use and cloud purchases may overlap. Margins of error use percentage points. |
| What is the distribution of salaries? | `labourMarket.salary(year: 2025, sex: FEMALE)` | Monthly SEK across all sectors. The headline selects the appropriate period. Detailed occupational breakdowns retain the published windows. |
| How much storage is on the grid? | `energy.grid(year: 2025)` | Power in MW and capacity in MWh describe different properties. `districtEnergy` covers heating and cooling. |

For a detailed series, ask for available choices first. Copy a returned `selector` into `sweden.compare`. See `examples/CompareFilings.graphql` for a comparison across subjects. New classifications accept the displayed labels directly.

```graphql
query CourtChoices {
  sweden {
    justice {
      caseload {
        classifications(dimension: "Court type") { edges { node { value } } }
      }
    }
    findSeries(selection: {justice: {caseload: {stage: "Filed"}}}) {
      totalCount
      edges { node { name selector latest { year value unit } } }
    }
  }
}
```

### Start with a question

In Nitro, create a document and run **AccessAndHealth**. Use autocomplete under `sweden` to browse the public fields. The graph links 45 subjects, 139 concepts, 351 statistical measures and 165,989 series. Follow a concept to see its definition, its owner, related concepts and the paths you can query.

```graphql
query ExploreTransport {
  sweden {
    concepts(topic: "transport") {
      name description paths
      related { name }
    }
  }
  discover(topic: "transport", search: "domestic emissions") {
    edges { node { name path concept { key owner { name } } } }
  }
}
```

Domestic transport emissions are discoverable from both Transport and Climate. The inventory definition belongs to Climate. The same fact is available through `transport.mobility` and `climate.emissions`. Education links directly to student support. County and municipality objects link to `sweden` for national context. A national value always describes Sweden, even if reached through a county.

```graphql
query AnnualFacts {
  sweden {
    energy {
      electricity {
        production(year: 2024) { wind { value unit } solar { value unit } }
        consumption(year: 2024) { industrial { value unit } }
      }
    }
    transport {
      passengerCars(year: 2024) { inUse { value unit } emissions { value unit } }
    }
    labourMarket {
      unemployment(year: 2024, age: {from: 15, to: 24}, sex: FEMALE) {
        rate { value unit status source { publisher } }
        persons { value unit }
        rateMarginOfError { value unit }
      }
    }
  }
}
```

For 2024, the labour force survey reports 23.6% unemployment for women aged 15–24, with a margin of error of 2 percentage points. The estimated count is 78,000 people. Use `ageGroups` to list published age ranges. Pussel converts reported thousands to people in the typed `persons` fields. The underlying series retains the published unit.

Annual facts cover calendar years within 1950–2025. Actual coverage varies. Inspect `status`, `reason`, `ruleVersion` and `evidence` to understand how a value was chosen. Only AVAILABLE has a selected observation. NO_OBSERVATION has no numeric evidence. CONFLICT retains comparable observations and leaves the value, source and reason null. The Evidence example shows two publications of the same Swedish emissions inventory. They count once.

Use `StatisticalSeries.fact(year: ...)` for the reviewed decision on any integrated series. The existing `at`, `observations` and `sweden.compare` fields retain individual published series and flags. These can be useful for inspecting the original number.

### Search a classification

```graphql
query Occupations {
  sweden {
    labourMarket {
      relativePay {
        classifications(dimension: "Occupation", search: "nurses") {
          edges { node { dimension value } }
        }
      }
    }
    findSeries(selection: {work: {relativePay: {occupationLabel: "Dental nurses"}}}) {
      edges { node { name selector unit } }
    }
  }
}
```

Use the exact label returned by `classifications`. Search results support `first`, `after` and `pageInfo`. A page can include up to 100 choices. The graph bounds collection expansion across cyclic relationships to 3,000 related objects per operation.

### Find and compare any annual series

Open the **Compare** example in Nitro to compare net wind and solar generation with the share of renewable electricity. To explore your own question, search across all 165,989 series with `sweden.findSeries`. Try everyday terms such as `wind power`, `vindkraft`, `youth unemployment` or `ungdomsarbetslöshet`. The search supports English and selected Swedish terms. Add a partial selection using autocomplete to narrow the results.

```graphql
query FindRates {
  sweden {
    findSeries(
      search: "youth unemployment"
      selection: {work: {unemployment: {labourStatus: UNEMPLOYED, measure: RATE}}}
      year: 2025
    ) {
      totalCount
      breakdowns { dimension options }
      edges {
        node {
          topic measure name selector unit
          at(year: 2025) { value status }
          source { publisher }
        }
      }
    }
  }
}
```

This returns three rates for people aged 15–24, covering women, men and the combined population. A year filter requires a numeric value in that year. Copy the contents of any `selector` string into the list below, without the surrounding JSON quotes. You can also build a selection with autocomplete. Use `named` for common choices, or follow a subject into a measure and choose the categories.

```graphql
query ComparePower {
  sweden {
    compare(
      series: [
        {named: WIND_POWER}
        {energy: {electricitySupply: {plantType: SOLAR, measure: NET}}}
        {named: RENEWABLE_ELECTRICITY_SHARE}
      ]
      fromYear: 2020
      toYear: 2024
    ) {
      commonYears
      columns {
        series { name description unit source { publisher } }
        change { difference unit percentChange status note }
        missingYears flaggedYears
      }
      rows { year readings { value unit status note } }
    }
  }
}
```

From 2020 to 2024, net wind generation grew by 12,893 GWh and net solar generation grew by 3,112 GWh. Eurostat's renewable electricity share rose by 13.648 percentage points. The share covers other renewable sources too. The figures alone do not tell us how much wind and solar contributed to the change in share.

- `sweden.compare` accepts 1–20 distinct selections in any combination of subjects. Each selection must resolve to one series before the year filter applies. A partial selection that matches several series gives an error with a suggestion to use `findSeries`.
- Readings follow the input order. Missing years remain visible. `latestCommonYear` is null if no year in the requested interval contains numbers for all columns. Common years can still include flagged values.
- `change` is also available on a single series. It compares the selected endpoints exactly. It withholds changes for missing endpoints or a break marked by the publisher after the start through the end year. Check source notes for methodology changes without machine-readable flags.
- Differences for percentage levels use percentage points. Relative growth is omitted for percentages, percentage points, Celsius and nonpositive baselines. Other differences keep the original unit. A gap inside the interval is disclosed in the note.
- See `examples/YouthUnemployment.graphql` for a complete comparison by age and sex. For GraphQL variables, pass the same structure as JSON objects with enum values as strings, using the variable type `[SeriesSelection!]!`.

### Browse subjects and common measures

Type `sweden {` and use autocomplete to see the subjects. Choose a subject to find a measure, or use `annual` to compare several measures for the same years. This release covers 45 subjects, 351 statistical groups and 165,989 series. All 203 common measures have direct field names.

```graphql
query Sweden {
  sweden {
    annual(fromYear: 2015, toYear: 2025) {
      year
      transport {
        passengerCarsInUse { value }
        domesticEmissions { value unit }
        renewableShare { value unit }
      }
    }
  }
}
```

| Year | Passenger cars in use | Domestic transport emissions, kt CO₂e | Renewable share in transport, % |
| --- | ---: | ---: | ---: |
| 2015 | 4,669,063 | 18,903.3 | 21.490 |
| 2023 | 4,977,163 | 14,645.5 | 33.645 |
| 2024 | 4,977,791 | 17,679.9 | 26.399 |
| 2025 | 5,039,431 | 17,008.2 | 21.820 |

The car fleet grew by 7.9% from 2015 to 2025. Domestic transport emissions fell by 10.0% over the same period but rose 20.7% between 2023 and 2024. The emissions inventory includes multiple modes of transport. Dividing it by passenger car counts would give a misleading measure of per-car emissions. The renewable share uses Eurostat's transport definition.

### Find a measure by its meaning

```graphql
query Discover {
  sweden { topics { name field description measureCount seriesCount } }
  discover(search: "wind power") {
    edges {
      node {
        name description path
        breakdowns { dimension options }
        series(first: 3) {
          edges {
            node { name path unit latest { year value } source { publisher } }
          }
        }
      }
    }
  }
}
```

Try **vindkraft** for the same subject in Swedish. The results distinguish how many plants exist, installed capacity in MW, and electricity produced in GWh. A group path such as `sweden.energy.electricitySupply` tells you where to browse. A series path such as `sweden.energy.windPower` goes straight to one definition. The wind power shortcut selects net generation.

```graphql
query Wind {
  sweden {
    energy {
      windPower {
        description unit firstYear lastYear
        at(year: 2025) { value status note }
        source { publisher method retrieved }
      }
      electricitySupply {
        series(filters: [{dimension: "Plant type", value: "Wind"}]) {
          edges { node { name categories { dimension value } latest { year value unit } } }
        }
      }
    }
  }
}
```

In 2025 the published figures were 39,166 GWh gross, 195 GWh used by the plants and 38,971 GWh net. Use the label pairs returned in `breakdowns` to refine a group. You can filter by year, label or a combination of dimensions. The series page returns the remaining choices after filtering. Choose `observations(fromYear: 2015, toYear: 2025)` for a time series. Every requested year has a row. A missing numeric value carries `NO_OBSERVATION`. Check the year of `latest` before comparing series with different end dates.

Search ignores case and diacritics. It matches most words by prefix and requires whole words for numbers and terms such as men and women. Names and definitions are in English, with selected Swedish search terms and original category labels indexed. Survey responses, age ranges, estimates, confidence limits, currency units and count measures are separate. See **HealthByAge** for a survey example, **Finance** for a multi-subject comparison and **ExplorePortal** for following links from the catalogue. For complete results follow the cursor in `pageInfo`. Each page holds at most 100 results and a request can select up to 1,000 series slots.

### Catalogue coverage and compatibility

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
- **hasData** selects the 1,353 portal records directly matched to this annual release. Follow measures directly from each result. Use sweden.findSeries for all mapped inputs, including sources without an exact portal match. The source publisher is the reporting organisation given by the API, which can differ from the portal publisher.

### Migrating existing clients

Existing operations remain callable. Deprecated fields appear in introspection when `includeDeprecated` is enabled. Their continued availability is for compatibility. Avoid new dependencies on provider IDs.

| Existing operation | Preferred operation |
| --- | --- |
| Root indicators and dimension codes | sweden.findSeries with search and a domain selection |
| Root compare with IDs | sweden.compare with the selectors returned by findSeries |
| PortalRecord.sourceIds | PortalRecord.concepts and measures |
| Coverage.sources and AnnualSource.provider | sweden.concepts and StatisticalSeries.source.publisher |
| Large enum inputs such as occupation | Measure.classifications and the matching occupationLabel input |

Thirty large classification inputs are deprecated. Their enum definitions remain available for existing operations. New classification values are returned as data. Small reviewed enums still provide autocomplete. The public catalogue lists published metadata and its links to the graph. The private import plans, credentials and execution policy stay outside the active public graph. Deprecation does not restrict access to legacy public identifiers.

### How the vocabulary is maintained

1. Start with a client question, a domain owner and an approved change to `schema.graphql`. This is the single editable public SDL. The files named approved in tests are historical compatibility snapshots. The data importer never writes SDL.
2. Maintain concept owners, definitions, relationships, field paths and membership in `Data/domain-model.json`. Every measure has one canonical concept. A measure can be reached from multiple subjects. Keep labels and search terms in `tools/concepts.txt` and `tools/headlines.txt`. Link new named comparisons to headline paths in `tools/named.json`. Provider identifiers belong in `tools/bindings`. These build-time files are excluded from the runtime image.
3. For an equivalent source on an existing field, review the definition, period, geographic scope, unit, access, revision and original publisher. Add a private binding in `tools/bindings/evidence.json` with its approved target and origin. This release accepts public observed data only. Keep different definitions such as harmonised and national unemployment separate. The importer checks coverage and rejects unknown evidence policies and incompatible units. An equivalent source needs no new public field.
4. Run `python3 tools/semantics.py` from the source directory. Review the generated semantic snapshot, verify the release hash, then update the mapping pin in Domains/Discovery.cs. Update the schema pin in tests/Pilot.cs only for an intentional contract change. Domain bindings in Domains/Facts.cs validate the expected unit and Graph.cs checks every typed fact coordinate.
5. Run `mise run package` and the live checks below. The package task needs Python 3.11+ for the offline architecture checks. A synthetic second publication and a new occupation verify that the importer leaves the public schema unchanged.

The annual selection rule filters ineligible candidates, keeps the latest reviewed revision per original publication, combines duplicate publications, and applies explicit preference if configured. Equal-priority disagreements have no selected value. Six emissions totals have reviewed summary and detail mappings in this release. Other annual series have one mapped source until an equivalence is reviewed. Exact agreement across independent publications is different from the same observation repeated in another table.


### Annual input coverage

| API | Inputs | Series | Numeric values |
| --- | ---: | ---: | ---: |
| SCB PxWeb v2 | 229 | 101,210 | 976,002 |
| Kolada, national indicators | 878 | 1,856 | 16,400 |
| Skatteverket, individual taxation and VAT | 5 | 150 | 1,410 |
| Tillväxtverket, accommodation | 3 | 953 | 12,294 |
| Boverket, construction and real estate | 1 | 45 | 675 |
| Havs- och vattenmyndigheten, aquatic monitoring | 4 | 491 | 8,424 |
| Försäkringskassan, social insurance | 17 | 3,328 | 54,785 |
| Energimarknadsinspektionen, grid reliability | 1 | 10 | 160 |
| IAF, unemployment insurance | 26 | 1,708 | 40,064 |
| Kronofogden, debt enforcement | 4 | 86 | 1,055 |
| Transportstyrelsen, transport | 5 | 31 | 803 |
| Domstolsverket, Swedish courts | 19 | 3,951 | 77,291 |
| SLU, National Forest Inventory | 10 | 405 | 18,173 |
| Folkhälsomyndigheten, health surveys and registered outcomes | 125 | 47,872 | 431,829 |
| CSN, student finance | 6 | 3,503 | 31,832 |
| Eurostat, Sweden | 16 | 45 | 1,152 |
| SMHI, temperature stations | 14 | 14 | 804 |
| Sveriges Riksbank, SWEA | 4 | 4 | 123 |
| Formas, research applications and funding | 2 | 40 | 368 |
| Vinnova, funding calls | 1 | 3 | 56 |
| Digg, purchasing survey | 1 | 4 | 12 |
| Svenska kraftnät, electricity prices | 1 | 24 | 144 |
| Post- och telestyrelsen, broadband and mobile coverage | 3 | 108 | 342 |
| Pensionärernas Riksorganisation, digital participation survey | 1 | 148 | 148 |
| **Total** | **1,376** | **165,989** | **1,674,346** |

The 45 subjects include public safety, elder care, social assistance, taxation, business and civil society. The 1,376 inputs count reviewed source tables, indicators, stations and rates. A single input may combine annual files. Multiple inputs can share one download. Of 27,085 catalogue records, 1,353 datasets have a direct link to queryable observations. Series count under their initial publication. Numeric observations count under the publication that supplied that year.

[Post- och telestyrelsen](https://statistik.pts.se/) publishes the broadband and mobile network mapping data under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). Pussel selects the published national rows, translates categories and converts fractions to percentages. The [PRO survey](https://free.entryscape.com/store/688/resource/7) is marked CC0. Pussel publishes only aggregated answer counts.

[Svenska kraftnät](https://data.svk.se/) publishes the selected market observations under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). Pussel calculates summaries from hourly samples for each zone. Formas, Vinnova and Digg publications are marked CC0. The release includes aggregated funding and purchasing statistics. It excludes individual application and agency rows.

[Boverket](https://www.boverket.se/) supplies building sector indicators under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). Pussel selects annual rows, translates headings and preserves the published units. The reviewed tourism, tax and aquatic monitoring distributions are marked CC0 in the catalogue. Source links, reporting periods and terms are available through the graph and in the analysis export.

[Kolada](https://www.kolada.se/) from Rådet för främjande av kommunala analyser and [Försäkringskassan](https://www.forsakringskassan.se/) publish the selected data under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). Pussel selects annual national cells and supplies English classifications. Source notes retain the indicator definitions and credits. The Kolada adapter requests only the published Riket aggregate. For example, 114 datasets map to one school pass-rate measure. A batch checksum identifies the complete response, and the linked dataset identifies the individual indicator.

[Energimarknadsinspektionen](https://ei.se/) publishes national electricity interruption files under CC0. Pussel converts customer fractions to percentages. Duration is minutes per customer and frequency is interruptions per customer. The input hash covers the ordered JSON array of 16 UTF-8 CSV texts without byte order marks. The notes list each year and file. For material flows, repeated levels with identical observations are excluded. Protected areas can overlap, so use the published total without overlaps.

The 35 inputs from IAF, Kronofogden and Transportstyrelsen are CSV files linked directly to CC0 datasets in the portal. The release builder validates their headers, licences, download links, categories and partition keys. Published totals remain distinct from breakdowns. National sums use documented partitions and exclude incomplete years. Source notes explain each calculation.

SCB serves multiple producers, including the Energy Agency, Environmental Protection Agency, National Mediation Office, Transport Analysis, Board of Agriculture and Financial Supervisory Authority. SCB, FOHM, CSN, Domstolsverket and SLU tables were selected from CC0-labelled records. The survey is intermittent. CSN totals can count each person once across multiple groups. Compare aggregate estimates only after checking definitions. [Eurostat](https://ec.europa.eu/eurostat/about-us/policies/copyright) supplies annual Swedish indicators. Pussel averages reported daily policy and exchange rates from [Sveriges Riksbank](https://www.riksbank.se/en-gb/statistics/). All twelve months must be represented. Partial opening years are excluded. [SMHI](https://www.smhi.se/data) monthly observations are adapted under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). Each station value is the unweighted average of twelve monthly means, with SMHI quality flags retained. Station temperatures do not represent national means.

### Rebuild or export the annual release

The national snapshot is immutable per deployment, separate from the PostgreSQL worker. No network access is needed to query it. Open the **source** package for the Python 3.11+ standard library utilities.

```sh
python3 tools/export.py ../Pussel-analysis.zip
python3 tests/test_projection.py
python3 tests/test_architecture.py
python3 tests/check_facts.py http://127.0.0.1:3000/graphql
python3 tests/check_national_api.py http://127.0.0.1:3000/graphql
python3 tests/check_discovery.py http://127.0.0.1:3000/graphql
```

Start with sweden.csv for 213 selected series aligned by year. The health-survey.csv table places estimates, bounds and response counts alongside each other for each exact survey population. Use sourceId to join the source notes. The series.csv file lists the subject, concept, measure, GraphQL path and category labels for every series. The archive also includes the full long table, dimensions, metadata, source requests and linkage keys. For a fresh import use a new directory outside the project. The tool downloads the DIGG export and the reviewed requests in tools/sources.json. It rejects redirects, oversized payloads, unexpected dimensions, missing linked records and major losses of coverage. Keep the raw cache private. The public projection omits contacts, free-text descriptions and links with detected credentials.

```sh
python3 tools/release.py ../new-inputs --output ../candidate.json.gz
```

Review scope, labels, terms, units, quality flags and counts before replacing Data/national.json.gz. Update the SHA-256 pin in Domains/National.cs and the expected release figures in tests/National.cs. Rebuild and review the vocabulary as described above. Run python3 tests/check_sources.py ../new-inputs, the .NET tests, then rebuild and restart. Use --offline YYYY-MM-DD with the original retrieval date to rebuild from an existing raw cache. Reviewed paths and POST bodies are versioned separately from catalogue metadata. Automatic refresh applies only to the earlier worker imports.

## Earlier population and tax queries


```graphql
query AnnualStatistics {
  municipalityByCode(code: "0180", validOn: "2025-12-31") {
    profile(on: "2025-12-31") { name }
    annualStatistics(fromYear: 2023, toYear: 2025) {
      year
      population { count }
      children: population(group: AGE_0_17) { count method }
      populationChange {
        births
        deaths
        netMigration
        growth
      }
      taxRates { municipal regional total attribution }
    }
  }
}
```

The packaged data gives these results for Stockholm municipality.

| Year | Residents | Age 0–17 | Births | Deaths | Net migration | Growth | Local income tax |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 2023 | 988,943 | 189,727 | 11,553 | 6,161 | −1,560 | 4,195 | 29.82% |
| 2024 | 995,574 | 188,314 | 11,430 | 5,850 | 1,157 | 6,631 | 30.36% |
| 2025 | 999,239 | 185,940 | 11,348 | 5,995 | −1,753 | 3,665 | 30.60% |

Population and movements come from Statistics Sweden (SCB). Tax rates come from RKA's Kolada API. **Källa: Kolada**. Use the published growth field when comparing years. The adjustment term and statistical disclosure controls can make growth differ from births minus deaths plus net migration.

### Find a source or compare a county

```graphql
query Explore {
  datasets(search: "migration") {
    edges { node { title firstYear lastYear publisherName uri licence } }
  }
  countyByCode(code: "01") {
    name(on: "2025-12-31")
    population(on: "2025-12-31") { count method }
    populationChange(year: 2025) { inMigration outMigration netMigration }
  }
}
```

The original datasets query has nine reviewed resources. Use portal for the full national index. Search is case-insensitive across titles, descriptions, publishers and identifiers in resource URLs. Omit the search argument to browse all entries. Each dataset can be refetched using its globally unique ID. County flows count crossings of a county border, so summing the flows of all its municipalities would overcount moves within the county.

Send GraphQL operations as POST requests to `http://127.0.0.1:3000/graphql`. In the source tree, see `examples/` for the supplied client operations. In the runtime release, see `publish/examples/`. Use the following variables for ComparePopulation.

```json
{"code":"0180","from":"2024-12-31","to":"2025-12-31"}
```

Use the returned municipality ID for InspectPopulation and the county ID for CountyMembers. Pass the previous page's endCursor as after. Stop with Ctrl+C. `docker compose down` leaves the named database volume in place.

## Develop from source

Install mise and Docker Compose v2. The SDK is pinned in `global.json`. Review the local tasks before trusting the project. From the project root run

```sh
mise trust
mise install
mise run dev
```

This starts PostgreSQL on loopback port 55432, builds the project and starts both processes. For a manually installed .NET 10 SDK, use `docker compose up -d --wait db`, then run `dotnet run -- serve` and `dotnet run -- worker` in separate terminals. The API defaults to loopback port 3000. Use one launch method at a time.

| Command | Effect |
| --- | --- |
| `mise run test` | Tests the HTTP contract, import lifecycle, domain rules, private catalogue, quota and simulated provider. Uses temporary databases on the local Compose server. |
| `python3 tests/audit.py` | Optional integration check with Python 3.10+ and the local server running. Compares 146,160 fields and expected gaps to the bundled releases. Live revisions can legitimately differ. |
| `mise run package` | Tests and publishes the ready-to-run Compose folder in `dist/`. Requires a POSIX shell. |
| `mise run status` | Reads local provider status. In Compose use `docker compose exec worker dotnet Pussel.dll status`. |
| `dotnet run -- refresh` | Rechecks the 19 worker imports, including Kolada. Each source has a fixed request and deadline. |
| `mise run bulk` | Compatibility command to check 2008–2013. These years are now included at startup. In Compose use `docker compose exec worker dotnet Pussel.dll bulk`. |
| `dotnet run -- catalogue file.rdf` | Validates and stages a local DCAT subset. Only explicit file imports are supported. |

`GET /health` checks the HTTP process. Use the private status command to distinguish disabled, pending, degraded, expired and ready sources. `GET /graphql?sdl` exports the effective schema. The tests compare the exported types, descriptions, fields, arguments, defaults, nullability and enum values with the approved file. A second check verifies that every revision 3 field and signature is preserved. Hot Chocolate adds execution directives. An intentional schema revision also requires reviewing and updating the pinned contract checksum in the tests.

## Population and local tax coverage

The population, geography and tax snapshots were retrieved on **27 December 2026 UTC**. [SCB open data](https://www.scb.se/vara-tjanster/oppna-data/) is distributed under CC0. For these worker imports, the source bundle includes raw inputs and a dated checksum manifest in `Data/`. Fixed request URLs are defined under `Providers/`. No account is needed.

| Input | Mapping |
| --- | --- |
| [2026 county and municipality list](https://www.scb.se/hitta-statistik/regional-statistik-och-kartor/regionala-indelningar/lan-och-kommuner/lan-och-kommuner-i-kodnummerordning/) | 21 counties and 290 municipalities, with string codes and Swedish names. |
| [SCB municipal change register](https://www.scb.se/contentassets/6a74a52b28994e2bbe23dcdd6754987c/knkodnyckel.xls) | The four code periods from 1999 onward inform the reviewed assignments in Geography.cs. The 2026 registry anchors the opaque IDs. Knivsta starts in 2003. Heby changes county and code in 2007. Malung changes name in 2008. |
| [TAB638](https://statistikdatabasen.scb.se/api/v2/tables/TAB638/metadata?lang=en) | Published 21 February 2025. Year-end totals and single-year ages for 1999–2024. SCB uses the following 1 January administrative division. |
| [TAB6776](https://statistikdatabasen.scb.se/api/v2/tables/TAB6776/metadata?lang=en) | Published 24 February 2026. Totals and all three requested age groups on 31 December 2025. SCB reports the administrative division of 1 January 2025. |
| [TAB5169](https://statistikdatabasen.scb.se/api/v2/tables/TAB5169/metadata?lang=en) and [TAB6481](https://statistikdatabasen.scb.se/api/v2/tables/TAB6481/metadata?lang=en) | Published annual population movements for 2000–2024 and 2025 respectively. SCB uses the administrative division at the start of the year. |
| [Kolada API v3](https://kolada.se/om-oss/api/) | Published local income tax percentages for 2003–2026. N00900 is the total, N00901 the municipal part and N00902 the regional part. |

- Code and profile dates span 1999–2026. The annual query accepts this same inclusive range. Individual measures can cover fewer years. Data from a year in progress is never substituted for a completed annual count.
- For 1999–2024, Pussel aggregates single-year ages into 0–17, 18–64 and 65+, including the 100+ group. Every age sum is checked against the published total before import. For 2025, SCB applies disclosure control independently to each cell. The three published Stockholm age groups add up to 999,234 while the published total is 999,239. Pussel returns each published figure unchanged. The population method distinguishes SUM_OF_SINGLE_AGES from PUBLISHED.
- Year-end readings outside coverage return NO_OBSERVATION. Pussel preserves legal identity for Heby across the 2007 transfer, even though SCB uses its current code for older releases. Knivsta before 2003 returns OUTSIDE_MUNICIPALITY_LIFETIME. Uppsala in 2002 and counties 03 and 19 in 2006 return NO_OBSERVATION for population because the published division reflects the following year's split or transfer. Pussel does not reconstruct parcel-level boundary changes.
- Outside their coverage, populationChange and taxRates return null. Missing components remain null, including two Kolada values for municipality 2101 in 2006. Tax rates are percentages, so 30.6 means 30.6%. **Källa: Kolada**. When redistributing the unmodified rates, keep the attribution. Follow [Kolada's terms](https://kolada.se/om-oss/api/) for your own calculations. This project is independent of RKA.
- A missing import yields DATA_PENDING on the affected field. A hard expiry or failed initial fetch yields SOURCE_UNAVAILABLE. Other fields remain usable. A request may reserve up to 1,000 municipality slots and 3,000 annual rows. Page sizes are limited to 100.

### Imports

A GraphQL operation reads each requested snapshot once and makes zero outbound calls. All 19 imports have a pinned seed, so a fresh eligible installation supports all years offline. Upgrading an existing database leaves old snapshots intact and imports the new age and movement tables under separate keys. The new schema adds fields and types without changing any revision 3 identifier.

Each transfer has a 25-second deadline and a 512,000-byte response limit. The database reserves at most 20 PxWeb requests per 10 seconds across workers sharing that database. Each age request covers up to 95,472 cells. See [SCB's live configuration](https://statistikdatabasen.scb.se/api/v2/config). Kolada requests are sequential in batches of four years, each containing 3,480 observations. The worker checks every ten minutes and refreshes the default imports after seven days. The retry interval after a failed open-data refresh is 15 minutes. Snapshot age is measured from retrieval. An observation becomes stale after seven days and unavailable after 365. A rejected import leaves the prior active row intact.

## Activate the optional worker

Trafikverket is disabled by default. After [registration](https://www.trafikverket.se/e-tjanster/trafikverkets-oppna-api-for-trafikinformation/) and approval of the intended use, put the credential in a restricted file under `secrets/traffic/reader` in a private configuration directory. Put the following in `providers.local.json` in that directory.

```json
{
  "providers": {
    "trafikverketTraffic": {
      "enabled": true,
      "credentialRef": "secrets/traffic/reader"
    }
  }
}
```

Set `PUSSEL_CONFIG` for the worker to that directory. The default is its working directory. With Compose, mount the private directory read-only into the worker only and set the variable to the path inside the container. Ensure the container user can read the files. Never commit the key. The worker checks the settings once per minute and validates a single Stockholm Central departure request before polling up to five announcements. Set enabled to false or remove the file to disable. The worker drops the active traffic cache after rejection or disablement. The public graph has no traffic field. This adapter has been exercised against a simulated HTTP service only.

## Deployment boundaries

- This pilot exposes public metadata and reviewed open data. Production user authentication, delegated tokens, organisation entitlements and a production secret manager are outside this build. Restricted selection is tested with synthetic identities. No protected provider data is exposed.
- The private catalogue accepts up to 32 MiB of local RDF/XML with explicit resource URIs. It retains dated inputs and checksums, titles, publishers, declared profiles, service URLs and direct DCAT links. It rejects missing references, lost publishers and changes over 25% in record count. It never follows catalogue URLs. Public Dataset objects are independently allowlisted. The separate portal projection reads the full flat RDF/XML export at release time. It does not implement general RDF reasoning.
- The executable handles both process roles. Federation, generated provider clients and a separate gateway are deferred. The public SDL includes additive fields and supports introspection so Nitro and GraphQL clients can discover the available queries. GraphQL depth, cost, request size, page size and per-operation limits are enabled.
- Both processes use a shared database role in this development configuration. The default password is for local use only. Set `PUSSEL_DB_PASSWORD` before first initialization to override it, or use `PUSSEL_DATABASE` for an existing PostgreSQL connection. Use a protected gateway, separate database roles and an approved network policy before exposing this beyond local development.
- Third-party notices are in `LICENSES/` or `publish/LICENSES/` in the runtime package. Nitro is embedded and its telemetry option is disabled. Its online service indicator can show Offline while local queries work.
