# Product

<!-- impeccable:product-schema 1 -->

## Platform

web

## Users

Tea shoppers come first. They need to find tea for themselves or someone else, compare options and complete a purchase. Presenters use those same shopping journeys to demonstrate personalization.

## Product Purpose

Blendid is a demo tea shop. Success means a shopper can find a suitable tea and finish a test order, and a presenter can repeat the journey and explain why different shoppers saw different results.

## Positioning

Blendid connects Umbraco CMS and Commerce 19 with Relewise search, recommendations and behavioral tracking. Search, recommendations, basket changes and completed orders share a visitor identity, so presenters can trace a shopping journey across the two systems.

## Operating Context

A presenter might compare two searches for Earl Grey, one for a gift and one for the shopper. This is an example, not a required script. The development plan describes a backoffice change and order reconciliation as demo goals. The combined scenario remains unverified.

## Capabilities and Constraints

- Shoppers can filter by brand, category and price and sort by relevance, name or price.
- Product and basket pages offer related items. Editors can add homepage recommendations in Umbraco.
- Recommendations depend on the dataset and its behavioral history. Use a demo dataset because the site exports the catalogue and sends activity to Relewise.

## Brand Commitments

Keep the Blendid name and tea shop identity.

## Evidence on Hand

- [Store setup and integration behavior](README.md)
- [Demo goals and verification steps](docs/development-plan.md)
- [Personalization scenarios](docs/blog-series.md)
- [Storefront and checkout views](src/Umbraco.Commerce.DemoStore.Web/Views/)

## Product Principles

1. Resolve tradeoffs in favor of the shopper’s task.
2. Demonstrate personalization through realistic shopping decisions. Ground explanations in observable behavior and configuration.
3. Preserve a repeatable test checkout before adding more personalization.
