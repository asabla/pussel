# Pussel

Pussel is a read-only GraphQL API for Swedish public data. Search in English or Swedish, explore a measure’s definition and compare years across publishers. Each reading carries its unit and source. You can start with a question like *How much water does Swedish industry use?* without finding a table number first.

The [reviewed data release](https://github.com/asabla/pussel/releases/tag/data-2027-01-02) covers **89 subjects**, **4,282,791 annual series** and **32,973,709 numeric observations** from 98 provider feeds. The searchable catalogue contains 27,085 records. Of those, 11,093 datasets link directly to observations. Use `discover` for available measures or `portal(hasData: true)` to browse the linked datasets.

Try [checking a population forecast against the recorded count](docs/how-to/analysis.md#check-a-population-forecast) or [tracing a GDP revision](examples/OutputRevisions.graphql). Both queries include the search terms that lead to the data.

## Run locally

Install Docker with Compose v2. From the repository root or an unpacked Compose release, run

```sh
docker compose up --build
```

The first build downloads images and, from source, .NET packages. Compose installs the reviewed catalogue and all subjects in PostgreSQL before starting the API. The data download is about 229 MiB. Allow several minutes for indexing. To start with only the water data for this example, run `PUSSEL_SUBJECTS=water docker compose up --build`.

GraphQL clients need only the API URL. See [selective installs, offline use and Parquet exports](docs/how-to/data.md) for other ways to work with the data.

Leave ports 3000 and 55432 free. Once [the health check](http://127.0.0.1:3000/health) returns `{"status":"ok"}`, open [Nitro](http://127.0.0.1:3000/graphql/), create a document and run this query.

```graphql
query WaterUse {
  sweden {
    water {
      resources(year: 2020) {
        industry { value unit status source { publisher } }
        used { value unit }
      }
    }
  }
}
```

Industry used **2,096,661** of **3,074,697** thousand cubic metres, about **68%** of total water use. The survey runs every five years. Try 2021 to see how Pussel reports a missing observation.

Send client requests to `POST /graphql`. Stop Compose with Ctrl+C. The local database persists between runs. Read the [deployment notes](docs/reference/runtime.md) before exposing the service beyond your machine.

## Explore the data

| I want to… | Start here |
| --- | --- |
| Compare income, overcrowding and education in one neighbourhood | [Use the same area across five subjects](docs/how-to/analysis.md#compare-neighbourhood-indicators) |
| Measure the vehicle trade balance | [Compare imports and exports](docs/how-to/analysis.md#calculate-the-vehicle-trade-balance) |
| Count sickness benefit recipients by diagnosis | [Choose the denominator](docs/how-to/analysis.md#compare-benefit-recipients-by-diagnosis) |
| Measure how many people stayed in the lowest income decile | [Compare two definitions of persistence](docs/how-to/analysis.md#measure-income-persistence) |
| Track school leavers over time | [Compare follow-ups for one cohort](docs/how-to/analysis.md#follow-one-school-cohort) |
| Check how many municipalities offer dance | [Compare answers across years](docs/how-to/analysis.md#compare-arts-school-provision) |
| Measure the spread of monthly pay | [Compare pay deciles](docs/how-to/analysis.md#compare-pay-deciles) |
| Compare income across years | [Choose a consistent resident population](docs/how-to/analysis.md#compare-income-for-full-year-residents) |
| Compare the price of a dental examination | [Match the procedure and year](docs/how-to/analysis.md#compare-dental-exam-prices) |
| Measure foreign trading in a Swedish share | [Calculate net purchases](docs/how-to/analysis.md#calculate-net-foreign-purchases) |
| Check how many customers experienced a long power outage | [Calculate the share of local customers](docs/how-to/analysis.md#calculate-the-share-of-customers-with-long-outages) |
| Explore the latest additions | [Browse nine examples across six subjects](docs/reference/graphql.md#work-education-and-local-services) |
| Explore income and education | [Browse 19 examples for income, education, housing and health](docs/reference/graphql.md#income-mobility-and-participation) |
| Explore trade, prices and health | [Browse 21 examples for trade, prices, health and more](docs/reference/graphql.md#trade-prices-and-health) |
| Explore neighbourhoods, work and income | [Browse 18 examples](docs/reference/graphql.md#neighbourhoods-work-and-income) |
| Adjust housing allowance for inflation | [Compare two publishers in one query](docs/how-to/analysis.md#adjust-housing-allowance-for-inflation) |
| How many new sickness cases involved mental health? | [Choose the right denominator](docs/how-to/analysis.md#calculate-a-share-of-new-sickness-cases) |
| Explore food, work and tax accounts | [Browse 18 examples](docs/reference/graphql.md#food-work-and-tax-accounts) |
| Compare food prices with overall inflation | [Match the comparison month](docs/how-to/analysis.md#compare-food-and-overall-inflation) |
| Check electricity reserve prices | [Compare coverage before prices](docs/how-to/analysis.md#compare-electricity-reserve-markets) |
| Explore prices, reserves and household finances | [Browse 20 examples](docs/reference/graphql.md#prices-reserves-and-household-finances) |
| Check how close the tax forecast was | [Compare tax and payroll data](docs/how-to/analysis.md#check-a-tax-forecast) |
| Compare access to green areas | [Choose a distance and locality](docs/how-to/analysis.md#compare-access-to-green-areas) |
| Analyse energy use by consumer | [Calculate the share used by houses](docs/how-to/analysis.md#calculate-a-consumer-share) |
| Explore localities, work and accounts | [Browse 22 examples across 19 subjects](docs/reference/graphql.md#localities-work-and-accounts) |
| Learn the query workflow | [Discover and compare wild berry production](docs/tutorials/first-comparison.md) |
| Compare electricity contracts | [Hold usage and zone constant](docs/how-to/analysis.md#compare-electricity-contracts) |
| Track parental leave by age | [Choose a birth cohort](docs/how-to/analysis.md#compare-parental-leave-by-age) |
| Compare paid and unpaid overtime | [Check the published total](docs/how-to/analysis.md#compare-overtime-hours) |
| Compare distance and campus course completion | [Read a share and its margin](docs/how-to/analysis.md#compare-course-completion) |
| Compare July temperatures | [Read a station’s quality flag](docs/how-to/analysis.md#compare-the-same-month-across-stations) |
| Follow graduates into work | [Choose a cohort and follow-up interval](docs/how-to/analysis.md#follow-driving-instructor-graduates) |
| Explore monthly river flow | [Choose a gauge and check for gaps](docs/how-to/analysis.md#compare-river-flow-across-years) |
| Compare hiring outcomes | [Match each estimate to its uncertainty](docs/how-to/analysis.md#compare-hiring-outcomes) |
| Compare sunshine across stations | [Check for complete periods](docs/how-to/analysis.md#compare-sunshine-across-stations) |
| Compare inflation measures | [Choose a price index and category](docs/how-to/analysis.md#compare-december-inflation) |
| Compare spending on a specific date | [Choose a calendar date and price basis](docs/how-to/analysis.md#compare-spending-on-the-same-date) |
| Track respiratory illness by week | [Find reported cases by age and infection](docs/how-to/analysis.md#compare-weekly-respiratory-reports) |
| Count days averaging below freezing | [Compare three Swedish weather stations](docs/how-to/analysis.md#compare-cold-days-across-stations) |
| Find Norway’s share of Swedish goods exports | [Compare a destination with the national total](docs/how-to/analysis.md#calculate-an-export-destinations-share) |
| Compare food spending across years | [Choose an ISO week and price basis](docs/how-to/analysis.md#compare-food-spending-by-week) |
| Track emissions from newly registered cars | [Compare fuel types](docs/how-to/analysis.md#compare-new-car-emissions) |
| Compare Sweden’s trade in services across years | [Check the first-quarter balance](docs/how-to/analysis.md#compare-first-quarter-services-trade) |
| Explore employment after vocational education | [Read the survey margin](docs/how-to/analysis.md#interpret-graduate-employment) |
| Check electricity balancing in a bidding zone | [Read signed energy and reported hours](docs/how-to/analysis.md#check-balancing-energy-in-a-bidding-zone) |
| Check voter turnout among 18–24 year olds | [Read a survey estimate and its margin](docs/how-to/analysis.md#check-turnout-among-young-voters) |
| Compare industrial orders and sales | [Use the same price basis](docs/how-to/analysis.md#compare-industrial-orders-and-turnover) |
| Distinguish World Heritage sites from their mapped parts | [Count distinct properties](docs/how-to/analysis.md#count-world-heritage-sites) |
| Explore the age of Sweden’s apartment stock | [Compare construction periods](docs/how-to/analysis.md#compare-flats-by-construction-period) |
| Track university research spending | [Separate operating costs and investment](docs/how-to/analysis.md#break-down-university-research-spending) |
| Check the uncertainty in a pay estimate | [Read the median and its margin](docs/how-to/analysis.md#check-a-pay-estimate) |
| Explore household spending and income | [Read the household budget survey](docs/how-to/analysis.md#read-a-household-budget) |
| Compare hotel stays in January and July | [Check seasonal demand and revenue](docs/how-to/analysis.md#compare-hotel-seasons) |
| Explore employment by family circumstances | [Choose a survey period and definition](docs/how-to/analysis.md#compare-employment-by-household) |
| Compare work before and after higher vocational education | [Read a graduate follow-up](docs/how-to/analysis.md#compare-work-before-and-after-training) |
| Check a construction material’s climate impact | [Choose an emissions factor](docs/how-to/analysis.md#choose-an-emissions-factor) |
| Find the share of renewable HVO in diesel deliveries | [Compare a fuel component with the blend](docs/how-to/analysis.md#calculate-a-fuel-component-share) |
| Compare European Parliament turnout by age | [Check turnout and its margin](docs/how-to/analysis.md#compare-turnout-by-age) |
| Compare electricity prices for the same household consumption band | [Read half-year prices](docs/how-to/analysis.md#compare-half-year-electricity-prices) |
| Compare nutrients in dry oats and porridge | [Choose a common portion](docs/how-to/analysis.md#compare-foods-by-edible-weight) |
| Track lake fish status | [Check how many lakes were assessed](docs/how-to/analysis.md#compare-lake-assessments) |
| Compare AI and cloud use by business size | [Read the survey margin](docs/how-to/analysis.md#compare-technology-use-by-business-size) |
| Check county health estimates | [Interpret overlapping survey years](docs/how-to/analysis.md#compare-county-survey-results) |
| Explore student aid across Sweden’s 21 counties | [Compare recipients and payments](docs/how-to/analysis.md#compare-student-aid-across-counties) |
| Track investment fund saving | [Reconcile fund flows](docs/how-to/analysis.md#reconcile-fund-flows) |
| Explore job forecasts and commuting routes | [Find labour shortages and travel patterns](docs/how-to/analysis.md#explore-recruitment-and-commuting) |
| Compare summer heat at home | [Choose a settlement group](docs/how-to/analysis.md#compare-summer-heat-at-home) |
| Compare food exports by destination | [Find Norway’s share of exports](docs/how-to/analysis.md#compare-a-partner-with-total-exports) |
| Compare Swedish exports and imports | [Trace the services trade balance](docs/how-to/analysis.md#compare-trade-in-services) |
| Measure persistent poverty | [Choose an income threshold](docs/how-to/analysis.md#compare-poverty-thresholds) |
| Compare student payments across years | [Choose the same calendar half](docs/how-to/analysis.md#compare-student-finance-by-half-year) |
| Find public facilities on a map | [Browse playground coordinates](docs/how-to/analysis.md#find-mapped-facilities) |
| Check how a GDP estimate changed | [Compare quarterly growth estimates](docs/how-to/analysis.md#compare-quarterly-growth-estimates) |
| Count jobs advertised and unadvertised | [Interpret a vacancy estimate](docs/how-to/analysis.md#interpret-a-vacancy-estimate) |
| Compare a population projection with its baseline | [Explore Skåne by age and sex](docs/how-to/analysis.md#compare-a-projection-with-its-baseline) |
| Check the uncertainty in a survey | [Pair a share with its margin of error](docs/how-to/analysis.md#read-a-survey-estimate) |
| Check whether electric cars gained market share | [Compare January registrations](docs/how-to/analysis.md#calculate-the-share-of-new-electric-cars) |
| Track electricity, mortgage rates and prices | [Choose a calendar month](docs/how-to/analysis.md#compare-monthly-observations) |
| Check whether a July infection count was unusual | [Compare notifications with a five-year average](docs/how-to/analysis.md#compare-the-same-month-across-years) |
| Explore waves, temperature and salinity | [Check station, depth and observed days](docs/how-to/analysis.md#compare-buoy-observations) |
| Compare river discharge | [Find a flow station and check missing years](docs/how-to/analysis.md#compare-river-flow) |
| Compare managers across sectors | [Check who counts in each percentage](docs/how-to/analysis.md#compare-management-shares) |
| Count marine detections | [Follow a species from discovery to a time series](docs/how-to/analysis.md#count-harbour-porpoise-detections) |
| Track batteries and electronic waste | [Compare sales and collections](docs/how-to/analysis.md#compare-sales-and-collections) |
| Compare youth sports participation | [Count attendance by age and sport](docs/how-to/analysis.md#compare-sports-participation) |
| Track patent activity | [Separate public applications, specifications and translations](docs/how-to/analysis.md#count-patent-documents) |
| Compare growth and loss in Swedish forests | [Read the timber balance](docs/how-to/analysis.md#calculate-net-timber-growth) |
| Measure generative AI adoption | [Compare two years with margins of error](docs/how-to/analysis.md#compare-generative-ai-use) |
| Explore population forecasts | [Choose a base year and horizon](docs/how-to/analysis.md#read-a-population-forecast) |
| Count digitised museum records | [Check what the catalogue counts](docs/how-to/analysis.md#count-catalogue-records) |
| Count accredited organisations | [Check for missing organisation numbers](docs/how-to/analysis.md#count-accredited-organisations) |
| Follow young people in education and work | [Compare two survey publications](docs/how-to/analysis.md#compare-youth-participation) |
| Compare food prices and hourly pay | [Read annual price links](docs/how-to/analysis.md#compare-prices-and-pay) |
| Explore health and ageing | [Check population and survey denominators](docs/how-to/analysis.md#compare-health-and-ageing) |
| Compare public sector salaries | [Select a sector, occupation and pay statistic](docs/how-to/analysis.md#compare-public-sector-pay) |
| Count public contracts and suppliers | [Find valid framework agreements](docs/how-to/analysis.md#count-public-framework-agreements) |
| Track medicine shortages | [Compare new notices by medicine group](docs/how-to/analysis.md#count-medicine-shortage-notices) |
| Follow graduates into arts education | [Check how long each cohort has been followed](docs/how-to/analysis.md#compare-arts-education-cohorts) |
| Count schools by form and status | [Find active school units](docs/how-to/analysis.md#count-active-school-units) |
| Compare spending and access to care | [Align regional costs and waiting times](docs/how-to/analysis.md#compare-health-spending-and-access) |
| Compare internet access, digital skills and shopping | [Find shared survey years](docs/how-to/analysis.md#compare-online-participation) |
| Explore income, education and life expectancy | [Match neighbourhood types](docs/how-to/analysis.md#compare-neighbourhood-conditions) |
| Find prescribed mobility aids | [Search for rollators](docs/how-to/analysis.md#find-prescribed-devices) |
| Compare rent and indoor heat | [Match the survey years](docs/how-to/analysis.md#compare-rent-and-indoor-heat) |
| Look up a winter design temperature | [Choose a place and duration](docs/how-to/analysis.md#find-a-winter-design-temperature) |
| Compare education, loans and employment | [Follow three national trends](docs/how-to/analysis.md#compare-study-loans-and-work) |
| Measure persistent poverty | [Choose an income threshold](docs/how-to/analysis.md#compare-poverty-measures) |
| Explore pay and skills | [Compare two occupations across publishers](docs/how-to/analysis.md#compare-pay-and-occupation-profiles) |
| Track student finance | [Compare academic years and study locations](docs/how-to/analysis.md#count-student-finance-recipients) |
| Compare health across income groups | [Find the gap in self-rated health](docs/how-to/analysis.md#compare-health-by-income) |
| Locate recycling stations | [Filter by map bounds and check coverage](docs/how-to/analysis.md#map-recycling-stations) |
| Investigate school stress | [Compare schoolwork stress by family finances](docs/how-to/analysis.md#compare-school-stress-by-family-finances) |
| Count frost days | [Check the station and daily sample count](examples/TemperatureExtremes.graphql) |
| Compare adult survey results | [Find green space access, confidence limits and response counts](docs/how-to/analysis.md#compare-survey-waves) |
| Check groundwater quality | [Compare a site with the annual median](examples/Groundwater.graphql) |
| Understand student loan repayments | [Separate annual charges from cash received](examples/StudentPayments.graphql) |
| Map environmental monitoring sites | [Search for air quality sites in a map window](docs/how-to/analysis.md#map-monitoring-sites) |
| Compare household resources | [Check rent, margins and income after housing](examples/HouseholdResources.graphql) |
| Explore career changes | [Find transition study grants and loans](examples/StudentSupport.graphql) |
| Compare employment rates | [Interpret disability estimates and margins of error](docs/how-to/analysis.md#compare-employment-rates-by-disability) |
| Check library use | [Find reported visits and response counts](examples/LibraryVisits.graphql) |
| Explore government staffing | [Find an agency and compare staffing measures](docs/how-to/analysis.md#check-agency-staffing) |
| Compare research spending | [Compare business and higher education](examples/ResearchSpending.graphql) |
| Check what an average represents | [Compare apartment prices](docs/how-to/analysis.md#compare-prices-and-counts) · [Check polling coverage](docs/how-to/analysis.md#check-how-many-polls-reported-a-party-share) |
| Explore trade in services | [Compare Swedish exports and imports by partner](examples/ServicePartners.graphql) |
| Explore international investment | [Find a country and compare inward and outward investment](docs/how-to/analysis.md#compare-investment-between-sweden-and-germany) |
| Compare groups | [Find vaccination coverage by income](docs/how-to/analysis.md#compare-vaccination-coverage-by-household-income) · [Query student debt, court times and health outcomes](examples/NationalOutcomes.graphql) |
| Answer a specific question | [Find and compare series](docs/how-to/query.md) · [Examples by subject](docs/how-to/analysis.md) · [Export CSV](docs/how-to/integrate.md#export-for-analysis) |
| Look up a field or a source | [GraphQL reference](docs/reference/graphql.md) · [Schema](schema.graphql) · [Coverage and licences](docs/reference/coverage.md) |
| Understand how Pussel selects a value | [Domain model and evidence](docs/explanation/domain-model.md) |
| Work on the project | [Run and test from source](docs/how-to/develop.md) · [Integrate a dataset](docs/how-to/integrate.md) |

## Help and contributions

[@asabla](https://github.com/asabla) maintains Pussel with [contributors](https://github.com/asabla/pussel/graphs/contributors). [Open an issue](https://github.com/asabla/pussel/issues) for help, a data correction or a new subject. Include the question you want to answer and, if available, a small query, the year and the expected result. Leave out credentials and personal information.

For a proposed integration, describe the population, unit and time period. Include a reproducible example and tests with your pull request.
