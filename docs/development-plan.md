# Blendid development plan

[Blog series](blog-series.md) · [Store setup](../README.md) · [Category Interest setup](relewise-triggers.md)

**Start here** — Preserve a reproducible snapshot and capture the search and Tea Journal examples while drafting articles 1–3. The next development priorities are a verified purchase and a visible change in each direction between Engage and Relewise.

## Current implementation

Reviewed on `Blendid-Revitalization` at `9041e40`, including local changes. At review time the branch was two commits ahead of its tracked remote. The storefront, generated models, frontend, tests and Forms workflow include uncommitted or untracked work. A checkout of that commit alone will differ from the working copy.

| Area | Already in the working copy | Evidence still needed |
| --- | --- | --- |
| Storefront | Redesigned shop, tasting flight, pack comparisons, live search, filters, recovery, Tea Journal, favorites and feedback | Repeatable desktop and mobile captures against a documented catalog |
| Commerce | Relewise Core, Search and Commerce 19.1.0, variant mapping, view and basket tracking, purchase handler, basket suggestions and Engage Commerce integration | One order reconciled across all three systems |
| Editorial | Homepage recommendation blocks with type and count, plus a tasting flight with nested notes and fallback products | Editor-controlled placement on a second page |
| Engage → Relewise | Shared visitor identity, login association, logout rotation, five personas, four journey stages and nine segments | A controlled change to search or recommendations |
| Relewise → Engage | Category Interest receiver, matching, retention and custom segment rule | A live delivery changing editorial content and subsequent expiry |
| Forms | Forms and Engage Forms 19.0.0, configurable guest email workflow | Submission checks, tea finder and goal attribution |

The local verification CSV in `output/engage/` covers five persona journeys. It contains visitor identifiers. Use redacted examples for publication. The checkboxes below track remaining work, including verification of existing code.

## 1. Preserve and demonstrate the current store · Articles 1–3

- [ ] Inspect `git status --short --branch`, untracked files and `git diff --stat`. Preserve the source, frontend lockfile, required models and tests in a reviewed revision. Exclude secrets, visitor data and local database changes from the source snapshot.
- [ ] Follow the [README](../README.md) from a fresh checkout. Verify NuGet restore, frontend build, .NET build and catalog export. Record the tested revision and package versions. Check what the published branch and hosted store actually contain.
- [ ] Document two paths. The bundled SQLite store supports basic discovery without Engage. The full demo needs SQL Server, matching CMS content and media, preserved document GUIDs, Engage migrations and `--seed-engage`. Record the seed match count and supply sanitized fixtures or editor setup steps for the examples.
- [ ] Run the relevant browser checks below against a dedicated demo dataset. Capture desktop and mobile results. Record which examples require existing behavioral history.
- [ ] Locate the original search diff before quoting “about 140 lines”. Separate original integration work from later storefront features. If the count can’t be reproduced, describe it as the original estimate.

| Capture | Replay |
| --- | --- |
| 1 · Integration | Trace one product, both variant mapping patterns and the first search after export. |
| 2 · Search | Type `earl gr`, compare Nemi packs, filter for loose leaf, then test a £50 minimum, `earlgray` and `moonmist`. Identify native predictions, local recovery and recommendation fallbacks. |
| 3 · Editorial | Compare `Earl Grey`, `lavender honey latte` and `crumpets`. Follow the Assam link and return to the same journal feed. |

From the running store’s web project directory, use the relevant checks below. Set `STORE_URL` if needed. These scripts can create baskets and send browsing or engagement events. The checkout tests stop at review.

```sh
npm run test:journey
node tests/search.mjs
node tests/journal.mjs
node tests/journal-history.mjs
node tests/favorites.mjs
node tests/engagement.mjs
npm run test:commerce
```

**Done when** a reader can reproduce each published example using its documented setup. Drafting can proceed while these checks run.

## 2. Verify a completed purchase · Article 4

- [ ] On SQL Server, verify the Engage Commerce migration and segment rules for basket products and completed orders. Use fictional details, a test payment method and an isolated dataset.
- [ ] Extend the current review-only coverage with a separate opt-in purchase test. Complete guest, signed-in and login-midway journeys. Change quantity, remove and re-add a variant, then check identity continuity and basket clearing.
- [ ] Match the Commerce order number and finalization date to Engage. Reconcile Relewise order ID, product and variant IDs, quantities, discounts, tax, shipping, fees and currency. Explain intentional differences.
- [ ] Refresh confirmation and replay the notification in a test. Check that the purchase counts once. Abandon a separate checkout and confirm no purchase appears.

**Done when** each completed order has a single matching purchase and a redacted timeline connects the visitor, basket, Engage order and Relewise events.

## 3. Show how intent changes search · Article 6

- [ ] Create isolated Everyday Drinker, Gift Shopper and Tea Explorer sessions. Record reproducible paths, qualification thresholds and the exact segment classifications. Verify when updates sent after the response become available.
- [ ] Configure one Relewise merchandising rule using the gift segment. Keep query, catalog, filters and shopper history fixed while toggling the rule. Capture the ranking with the rule off and on, then compare the three visitors.
- [ ] Remove gift membership and verify the boost disappears. Test deleted segments separately because stale classifications may require cleanup. Check tracking refusal, login and logout with a fresh visitor.

**Done when** the same Earl Grey query visibly changes for an explainable reason and the returning shopper can leave gift mode.

## 4. Turn Category Interest into editorial content · Article 7

- [ ] Follow the [trigger setup and smoke test](relewise-triggers.md). Keep test deliveries local. Trace a real herbal tea interest from Relewise to a known Engage visitor and matching category GUID.
- [ ] Configure an Engage segment with an explicit minimum and lookback. Use it to change one hero or brewing guide. Check an unrelated visitor still sees the default.
- [ ] Record delivery and reporting delays. Verify duplicate handling within the documented window, unknown visitor behavior and expiry using dated test data. Check that the segment does not reinforce its own qualifying signal.

**Done when** a redacted sequence shows receipt, qualification, the changed page and the default experience after expiry. Distinguish simulated delivery from live behavior.

## 5. Finish the editor workflow · Article 5

- [ ] Record an editor reordering flavors in the tasting flight. Demonstrate eligibility checks, duplicate prevention and a fallback when a recommendation is unavailable.
- [ ] Extend the existing Recommendation element with a heading, stable placement identifier, optional category, personalized and recently viewed strategies, and a fallback. Retain the existing type and item count controls.
- [ ] Reuse the placement on a brewing guide and the homepage. Test sparse results, an empty category and an unavailable recommendation service. Hide empty placements. Document the schema and example content.

**Done when** an editor can publish and change both placements without a deployment and explain which choices the shopper’s history influences.

## 6. Connect declared preferences and conversions · Article 8

- [ ] Verify the existing On Submit email workflow with a fictional guest. Check the selected field, personalization permission and temporary identity. Invalid addresses, members, preview and replay must not update a guest profile. Confirm the form survives tracking failure.
- [ ] Build a Forms tea finder for recipient, flavor, caffeine preference and budget. Return recommendations within £50 for the beginner gift example. Keep gift constraints scoped to this task.
- [ ] Configure an Engage submission goal. Verify one completion for a valid submission and none for validation failure. Test repeat submissions and document which answers persist, for how long and with what permission.
- [ ] Compare browsing history, favorites, likes and dislikes with conflicting answers. Revisit as a shopper buying for themselves.

**Done when** a successful submission produces relevant choices and a traceable goal without confusing an email address with an authenticated identity.

## 7. Test a basket placement · Article 9

**Hypothesis** — Boosting complementary accessories increases revenue per assigned visitor without reducing checkout completion.

- [ ] Verify stable Engage assignment is accessible when rendering the placement. If needed, investigate variant-specific block settings.
- [ ] Keep strategy, heading, layout and four slots constant. Send `BasketTest=Control` or `BasketTest=Accessories` as [Relewise request context](https://docs.relewise.com/docs/intro/context-values.html). Only the latter activates the boost. Keep assignment out of persistent user data.
- [ ] Trace both variants through repeat visits, cache isolation, empty results and failures. Record assignment separately from a placement actually shown. Define the conversion window and success criteria before collecting data.

**Done when** each variant can be traced from assignment through request, exposure and checkout. This verifies the wiring. Uplift requires sufficient real traffic.

## 8. Reconcile value and capture lessons · Articles 10–11

- [ ] Treat clicks, basket additions and tea finder completions as diagnostic goals. Verify whether [Engage goals](https://docs.umbraco.com/umbraco-engage/marketers-and-editors/settings/setting-up-goals) accept per-order values in this version. Otherwise reconcile revenue separately against Commerce.
- [ ] Compare revenue per assigned visitor, conversion and average order value by group. Include non-buyers in visitor denominators. Report exposure rates and revenue per exposed visitor separately to reveal missing placements. Label synthetic data.
- [ ] Throughout the work, record effort, consent and retention choices, performance, outages, catalog freshness, rule conflicts and maintenance costs. Identify one piece worth reusing and one worth removing.

**Done when** the calculation can be reproduced from redacted examples and the retrospective explains which conclusions the evidence supports.
