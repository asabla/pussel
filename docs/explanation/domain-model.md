# How a question becomes a data point

A client looking for emissions from transport can start in **Transport** or **Climate**. Both routes lead to the same concept for transport emissions. A second publisher or a renamed table should not change how a client asks that question.

## What stays stable

A **subject** groups questions. A **concept** has a single owning subject, a definition and links to related concepts. A **measure** describes what is measured and which choices are available. Choosing a value for every relevant dimension identifies a **series**. A year picks out one **reading** in that series.

A measure can appear under more than one subject. For example, the mobility concept belongs to Transport, while the original query path for vehicle gas filling stations is `sweden.energy.vehicleGasStations`. Searching either subject finds that measure and all its series. An unrestricted search counts the measure once.

For example, the forest ecology subject includes the forest plants concept. Wild berry production is one measure. Choosing bilberry and mass identifies a series. Selecting 2025 gives an estimate in thousand tonnes. The direct field `forestEcology.bilberryMass` and the matching selection use the same series.

The public schema describes this vocabulary. Private bindings connect the vocabulary to data. Adding a newly reported plant species changes the available labels. It does not require adding a GraphQL enum member. A different quantity, such as the area covered by a plant, needs a separate measure.

## Why some similar numbers stay separate

- **Place and demand** answer different questions. A German origin in the Swedish household footprint means the emissions occurred in Germany while meeting Swedish demand. A territorial inventory counts emissions within a geographical boundary.
- **Scope** changes the denominator. The long series for `nature.designatedArea` includes parks, reserves, nature management and habitat protection areas. The broader `nature.protectedArea` also covers other designations, including Natura 2000. Adding categories can double count land.
- **Time** can represent a window. A three-year estimate of crown loss shares two years with the following estimate. A berry production figure covers one year. Aligning the year labels alone does not make the estimates independent.
- **Sample size** can change without a change in population. A marine examination record tells us that an animal entered a monitoring programme. Variation in recovery and examination affects the counts.

## Evidence and gaps

The annual selection rule filters ineligible candidates, keeps the latest reviewed revision per original publication, combines duplicate publications, and applies explicit preference if configured. Equal-priority disagreements have no selected value. Six emissions totals have reviewed summary and detail mappings in this release. Other annual series have one mapped source until an equivalence is reviewed. Exact agreement across independent publications is different from the same observation repeated in another table.

Use `fact(year: …)` to see the reviewed choice and its evidence. Use `at` or `observations` to see a particular series as published. An unanswered question stays visible. For example, the water survey has no 2021 estimate. Filling the gap with zero would imply no water use.

## Catalogue and release

The portal holds descriptions, links and declared access conditions. Searching it never triggers a provider request. A dataset becomes queryable when its licence, meaning, scope and measurements have been reviewed and the projection has been verified. This is why catalogue results can outnumber available datasets.

The annual snapshot is fixed for a deployment. The separate worker refreshes selected population and tax inputs in PostgreSQL. [Runtime details](../reference/runtime.md) describe their different freshness rules.
