# Compare wild berry production in Sweden

Which berry did Swedish forests produce more of in 2025, bilberries or lingonberries? You’ll start with a Swedish search term and finish with two comparable estimates.

Start Pussel using the [local setup](../../README.md#run-locally). Open [Nitro](http://127.0.0.1:3000/graphql/). Run each query in a new document.

## Find the measure

```graphql
query FindBerries {
  discover(search: "blåbär") {
    edges { node { path name description } }
  }
}
```

Look for `sweden.forestEcology.wildBerries`. The search also finds plant cover and occurrence. Those measures tell you where a plant grows. To compare how much fruit it produced, choose **Wild berry production**.

## Choose a unit

```graphql
query BerryChoices {
  sweden {
    forestEcology {
      wildBerries {
        series {
          edges { node { name categories { dimension value } unit selector } }
        }
      }
    }
  }
}
```

Find the two rows with `Mass` in their categories. Both use thousand tonnes. The other rows count berries per square metre. Copy the two mass selectors into the list in the next query, or use the completed example.

## Compare the same years

```graphql
query BerryHarvests {
  sweden {
    compare(
      fromYear: 2023
      toYear: 2025
      series: [{ named: BILBERRY_MASS }, { named: LINGONBERRY_MASS }]
    ) {
      commonYears
      columns { series { name unit source { publisher } } }
      rows { year readings { value status } }
    }
  }
}
```

Read the columns in the order you requested them. In 2025 the national forest inventory estimated **555 thousand tonnes of bilberries** and **356 thousand tonnes of lingonberries**. The difference is 199 thousand tonnes. These figures describe berries produced in the forest. The amount people picked is a different question.

Try replacing `blåbär` with `tumlare` in the first query. Check the returned description before interpreting the count. The [wildlife example](../../examples/DiscoverWildlife.graphql) also shows how to retrieve the source and licence.
