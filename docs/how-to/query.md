# Find and compare series

## Start with a question

In Nitro, create a document and run [AccessAndHealth](../../examples/Boreal.graphql). Use autocomplete under `sweden` to browse the public fields. The graph links 87 subjects, 387 concepts, 2,073 statistical measures and 1,173,186 series. Follow a concept to see its definition, its owner, related concepts and the paths you can query.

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

Run [SchoolLife](../../examples/SchoolLife.graphql) to search for `skolstress`. The English search `schoolwork stress` also leads to `sweden.schoolLife.schoolPressure`. Look up `classifications(dimension: "Breakdown")` on this measure to choose age, birthplace or family finances. Copy a returned series selector into [CompareSchoolPressure](../../examples/CompareSchoolPressure.graphql) to change a group.

For a Swedish search, run [EnvironmentalHealth](../../examples/EnvironmentalHealth.graphql). Search for `grönområde` or `green space` to find access and visits. Choose `greenSpaceAccess` to ask about walking distance or `greenSpaceVisits` for frequency by season. Use [CompareSurveyWaves](../../examples/CompareSurveyWaves.graphql) to select age groups without a table ID.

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

## Find an occupation without a table number

Run [OccupationPay](../../examples/OccupationPay.graphql). Search `discover` for `kompetenser` or `skills` and follow the `occupationProfiles` concept. Use `work.occupationLinks.classifications(dimension: "Occupation")` to browse occupations. The [comparison example](../../examples/CompareOccupations.graphql) uses the same occupation labels in two measures.

For a specific job, try `sweden.findSeries(search: "systemutvecklare")`. Check the categories and units on each match. Select `Monthly salary` for mean pay or `Skills` for the number of links in the classification. The [coverage reference](../reference/coverage.md#occupations-employment-and-pay) explains why some occupations have no corresponding salary.

## Find listings by subject

Run [ListingSnapshots](../../examples/ListingSnapshots.graphql). Search `discover` for `samåkning` or `ridesharing` to find `transport.rideSharing`. Read the county choices from `classifications` and select the same county in both columns. Blekinge has 78 offers and 43 requests. The source leaves the listing period unspecified.

For product composition, search for `nikotinpåsar` and select `consumerProducts.pouchComposition`. The shortcut `pouches(year: 2026)` returns the number of listings and the median content across formats. Read `source` for attribution and [snapshot limits](../reference/coverage.md#listings-on-28-december-2026).

## Search a classification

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

## Find and compare any annual series

Open the [Compare example](../../examples/Compare.graphql) in Nitro to compare net wind and solar generation with the share of renewable electricity. To explore your own question, search across all 1,173,186 series with `sweden.findSeries`. Try `vattenföring` for river discharge, `utlandsstudier` for study abroad, `tumlare` for harbour porpoise monitoring, `fotundersökning` for diabetes care, or everyday terms such as `wind power`, `vindkraft`, `youth unemployment` or `ungdomsarbetslöshet`. The search supports English and selected Swedish terms. Add a partial selection using autocomplete to narrow the results.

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

## Browse subjects and common measures

Type `sweden {` and use autocomplete to see the subjects. Choose a subject to find a measure, or use `annual` to compare several measures for the same years. This release covers 87 subjects, 2,073 statistical groups and 1,173,186 series. All 1,474 named series have direct field names.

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

## Find a measure by its meaning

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

When several named series match the same number of search words, `findSeries` puts an exact title match first. For example, `Wind power` selects net production in GWh first and `Wind turbine output` selects the MWh series first. Search ignores case and diacritics. It matches most words by prefix and requires whole words for numbers and terms such as men and women. Names and definitions are in English, with selected Swedish search terms and original category labels indexed. Survey responses, age ranges, estimates, confidence limits, currency units and count measures are separate. See **HealthByAge** for a survey example, **Finance** for a multi-subject comparison and **ExplorePortal** for following links from the catalogue. For complete results follow the cursor in `pageInfo`. Each page holds at most 100 results and a request can select up to 1,000 series slots.

See the [comparison rules and limits](../reference/graphql.md) and [examples by subject](analysis.md).

## Browse a subject with more than 100 measures

The environmental health subject spans several pages. Run this query with an empty variables object, then pass the returned `endCursor` as `after` until `hasNextPage` is false. Start a new page sequence when you change the subject or search terms.

```graphql
query EnvironmentalMeasures($after: String) {
  discover(topic: "environmentalHealth", first: 100, after: $after) {
    totalCount
    edges { node { path name concept { key } } }
    pageInfo { hasNextPage endCursor }
  }
}
```
