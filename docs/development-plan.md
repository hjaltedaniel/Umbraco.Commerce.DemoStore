# Blendid development plan

[Blog series](blog-series.md) · [Store setup](../README.md)

## Week of December 21, 2026

**Target demo** — Two shoppers search for Earl Grey. One is buying a gift. Show why their experiences differ, change a recommendation from the backoffice, then complete a test order and reconcile it in Relewise.

Prioritize phases 1–5 in order. If time runs short, finish a reproducible checkout before adding more personalization. Phase 6 is a stretch goal. Forms, reverse profiling and commercial analysis can follow.

## Where to resume

As of December 16, the implementation is split across two working copies. The combined journey is unverified.

| Starting point | What to inspect |
| --- | --- |
| `codex/use-local-relewise-commerce` | Local changes include storefront search, listings, homepage blocks, product and basket recommendations, identity handling and Commerce tracking. Some files are untracked. The README describes local 19.1.0 package builds. |
| `codex/install-relewise-commerce` at `502bb1b` | Commerce integration, Engage 19, SQL Server setup, Engage visitor GUID and `EngageProfileSync.cs` sending active segments, personas and journey steps to Relewise user data. |

Start with these read-only checks from the repository root. Inspect both working trees before integrating anything. A branch diff alone misses the local storefront work.

```sh
git worktree list
git status --short --branch
git diff --stat
git log --oneline -7 codex/install-relewise-commerce
git show codex/install-relewise-commerce:README.md
```

## 1. Establish one runnable store

- [ ] Preserve the local storefront source and review untracked files before combining work. Keep secrets, databases, recordings and generated build output out of source commits.
- [ ] Compare both versions of `Program.cs`, package references, visitor locators and tracking registration. Resolve overlapping handlers so each event has one producer.
- [ ] Confirm which Core, Search and Commerce builds are available. Record exact versions and any local feed requirement for a fresh checkout.
- [ ] Use a separate SQL Server demo database for CMS and Engage. Follow the Engage branch’s BACPAC instructions. The bundled SQLite database cannot run Engage migrations. Recreate any local-only block schemas and content in the SQL seed.
- [ ] Use a dedicated demo dataset. Build, run, export the catalog and check products, variants, categories, brands and content. Capture the old storefront before visual changes.

**Done when** a fresh setup can open the backoffice, search for Earl Grey, filter a listing, render a recommendation and record an Engage page view. Record any manual steps.

## 2. Make Blendid ready to show

- [ ] Preserve the Blendid identity. Start with typography, spacing, photography, consistent product cards and a small set of tea icons.
- [ ] Check the catalog before showing caffeine, brewing time or temperature. Add verified attributes where they make discovery more useful.
- [ ] Follow the gift journey through navigation, search, product, basket, checkout and confirmation on desktop and mobile. Check keyboard navigation, contrast, empty states and long product names.

**Done when** the full journey can be recorded at both sizes without layout issues. Save comparable before-and-after screenshots for article 1.

## 3. Prove checkout end to end

Start in [Program.cs](../src/Umbraco.Commerce.DemoStore.Web/Program.cs). Inspect `StorefrontRelewiseUserLocator.cs` and `RelewiseMemberLoginHandler.cs` alongside the Engage visitor integration.

- [ ] Use a test payment method and a fresh visitor. Search, view a product, select a variant, add it, change quantity, remove it and add it again.
- [ ] Complete checkout as a guest. Repeat with login midway. Check identity continuity in each system and document how anonymous history is handled.
- [ ] Compare the final Commerce order with the Relewise purchase. Check order ID, product and variant IDs, quantities, prices, discounts, tax, shipping and currency. Explain any intentional differences in totals.
- [ ] Refresh confirmation and replay the relevant notification in a test. Check that the purchase counts once. Abandon another checkout and verify it generates no purchase.

**Done when** each completed test order produces one matching purchase and the basket changes can be traced to the same shopper. Save a redacted timeline for article 2.

## 4. Let editors place recommendations

- [ ] Inspect `HomeRecommendationsViewComponent.cs`, `StorefrontRecommendations.cs` and the existing Recommendation element. Reuse the homepage Block List before considering Block Grid.
- [ ] Extend the current type and count controls with heading, optional category and a fallback. Support a brewing guide as the second placement.
- [ ] Publish “Something for a rainy afternoon” with four black teas. Test sparse results, an empty category and an unavailable recommendation service. Hide the placement if the fallback is empty.
- [ ] Document the element schema, allowed blocks and example content so a fresh database can reproduce the experience.

**Done when** an editor can publish and change both placements without a deployment. Capture the editor and storefront views for article 3.

## 5. Make intent visible

- [ ] Create two isolated browser profiles. Give one a history of everyday tea browsing and the other gift collection visits. Write down the exact Engage qualification rules.
- [ ] Trace the Engage visitor GUID and Relewise temporary ID. Inspect segment, persona and journey-step updates. Verify when a change becomes visible on the current or next request.
- [ ] Configure one explicit merchandising rule for gift intent. Run identical searches with the rule off and on to separate its effect from other behavioral differences.
- [ ] Remove or expire membership and verify the effect disappears. Check what happens when tracking is declined, and keep the shop usable without a profile.

**Done when** the same query produces an explainable difference, and a returning shopper can leave gift mode. Save the comparison and rule configuration for article 4.

## 6. Stretch goal — test one basket placement

**Hypothesis** — Boosting complementary accessories in the basket increases revenue per exposed visitor without reducing checkout completion.

- [ ] Verify how Engage 19 exposes a stable assigned variation to the server-rendered component. If unavailable, investigate variant-specific block settings before proceeding.
- [ ] Keep the recommendation strategy, heading, layout and four slots constant. Send `BasketTest=Control` or `BasketTest=Accessories` as [Relewise request context](https://docs.relewise.com/docs/intro/context-values.html). Only the latter activates the boost. Keep the assignment out of persistent user data.
- [ ] Verify both variants with test visitors, including repeat visits and cache isolation. Record assignment separately from a placement actually being shown. Check empty results and failures by group.
- [ ] Define a purchase goal and link orders to the experiment. Choose the attribution window before collecting results. Track clicks and basket additions as diagnostics.

**Done when** a test visitor in either group can be traced from assignment to exposure to a single order. This validates the implementation. A commercial conclusion requires sufficient real traffic.

## Follow-up work

| Work | Acceptance check |
| --- | --- |
| Tea finder · article 5 | Verify Forms and `Umbraco.Engage.Forms` compatibility. A successful submission records one [Engage goal](https://docs.umbraco.com/umbraco-engage/installation/troubleshooting-installs) and returns relevant products within the stated budget. Invalid submissions record none. Keep gift preferences scoped to the task. |
| Reverse signal · article 6 | Check whether a useful category affinity is available from Relewise. Compare one expiring editorial rule with Engage page history. Document freshness, feedback loops and whether the extra integration is worthwhile. |
| Experiment · article 7 | Record both variants, the outgoing context and the rule effect. Document assignment and exposure separately. |
| Value · article 8 | Verify whether [Engage goals](https://docs.umbraco.com/umbraco-engage/marketers-and-editors/settings/setting-up-goals) accept actual per-order values in this version. Otherwise reconcile against Commerce separately. Divide attributed order revenue by unique exposed visitors per group, including non-buyers. Report conversion and average order value alongside it. |

At each milestone, record the tested revision, setup steps, fixture data and known limitations. Save redacted captures for the [corresponding article](blog-series.md). Tag a reproducible version when ready to publish.
