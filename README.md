# Relewise × Umbraco Commerce Demo Store

This demo adds Relewise search, recommendations and behavioral tracking to [Umbraco's Commerce Demo Store](https://github.com/umbraco/Umbraco.Commerce.DemoStore). It uses the original Blendid tea shop, built on Umbraco CMS 19 and Umbraco Commerce 19.

## What to try

- **Preview a search.** Open header search for personal picks and flavour links. Type `earl gr` and select `earl grey` under **Suggested searches** with the arrow keys and Enter or a tap. Compare up to three packs, open one or choose **View all results**. Enter in the field goes straight to the full search. Clear returns to personal picks and Escape closes the overlay.
- **Check the source.** “Suggested searches” comes from Relewise Search Term Prediction. For an empty prediction response, “From the catalogue” uses published product names. Check the default search index’s product display name prediction setting if this happens for every prefix. Selecting a phrase requests Relewise products. Previewing a miss such as `earlgray` tries the same recovery as the results page.

- **Search and browse.** Search for Earl Grey, choose Loose leaf and open Nemi to see the matching pack. The format filter uses product and pack names, with a five-minute cache. Unclassified products remain in unfiltered search. You can also filter by brand, category or price. Category and brand pages use the same product listing, with relevance, name and price sorting.
- **See recommendations in context.** Product pages show “Frequently bought together” and “Shoppers also viewed,” and the basket suggests complementary products. You can also add recommendation blocks to the home page in Umbraco. Results depend on the dataset and its behavioral history.
- **Recover a filtered search.** Search for `tea`, select **£50 and over**, then replace the text with `Earl Grey` in the same search field. Or open `/search/?q=Earl%20Grey&price=50-plus` on the running site. Expect zero matches and “Related teas outside your filters”. Open a pack or clear filters to see the full Earl Grey results. This shelf uses only Relewise Search Term-Based Product recommendations for the submitted term, with automatic fill disabled.
- **Recover a typo.** With filters cleared, try `earlgray`. If the submitted term returns no usable recommendations, Blendid looks for a unique multiword catalogue name that matches after removing spaces and changing at most one letter. This applies to single words of six or more letters. **Suggestions for “Earl Grey”** identifies the term used for the second Relewise request. The original query and zero count stay visible. Try `moonmist` to check the separate “You might like” personal fallback. Recommendations depend on [live shopper history](https://docs.relewise.com/docs/recommendations/recommendation-types.html) and may change or be absent.
- **Resume browsing.** Clear the search to see example queries and eligible popular searches. With no suitable popular terms, the search page tries recently viewed products and then personal recommendations. The empty basket, tea categories and collection directory use that same product fallback. Static links remain available without Relewise.
- **Follow the tracking.** Relewise middleware tracks views of mapped entities. Umbraco Commerce notifications track basket changes and completed orders using the same Relewise visitor identity as search and recommendations.

## Run locally

You'll need the .NET 11 SDK and Node.js 24 with npm. Vite compiles the SolidJS islands before the .NET build. For frontend development run `npm run watch` from the web project. Docker builds the assets in a separate Node stage. For the Relewise experience, you'll also need a Relewise dataset ID, an API key and a server URL. Use a demo dataset because the site exports the catalogue and sends activity to the configured dataset.

The web project restores Relewise Core, Search and Commerce 19.1.0 from NuGet.org. If you previously built these packages locally under the same version, set `export NUGET_PACKAGES="$(mktemp -d)"` before restoring to avoid reusing cached local builds.

```sh
git clone --branch Blendid-Revitalization https://github.com/hjaltedaniel/Umbraco.Commerce.DemoStore.git
cd Umbraco.Commerce.DemoStore
npm --prefix src/Umbraco.Commerce.DemoStore.Web ci
npm --prefix src/Umbraco.Commerce.DemoStore.Web run build
dotnet user-secrets set "Relewise:DatasetId" "<dataset-id>" --project src/Umbraco.Commerce.DemoStore.Web
dotnet user-secrets set "Relewise:ApiKey" "<api-key>" --project src/Umbraco.Commerce.DemoStore.Web
dotnet user-secrets set "Relewise:ServerUrl" "<server-url>" --project src/Umbraco.Commerce.DemoStore.Web
dotnet run --project src/Umbraco.Commerce.DemoStore.Web
```

To replay the SolidJS demo, choose **Fruity & Citrus**, open search, type `earl gr`, choose **earl grey**, open Nemi and switch to **30 tea bags**. Refresh to check the selected pack, add it to your basket, then choose **Continue shopping**. The drawer uses the saved Commerce order for its quantity and subtotal. The Relewise **Add to basket powerstep** placement requests up to three suggestions with PurchasedWithProduct, using the newly added item and excluding products already in the basket. Use **+ Add** to add the displayed pack and refresh the suggestions. Relewise can fill sparse results, so the drawer labels these as suggestions.

For a short editorial demo, compare `Earl Grey` (products first), `lavender honey latte` (recipe first) and `crumpets` (a story with a link to Assam). The storefront uses wording and available results to choose the layout. Relewise can rank the content, while **More like this** reorders the current feed locally by shared links and topic. Open a story and use Back to resume the same feed.

Use fictional details at checkout. Try an invalid discount code after filling an address to see the form retain it. Sheffield pickup is simulated. Stop at review to avoid recording a purchase. The FAQ, terms and privacy pages describe the demo only.

For the browser smoke test, run `npx playwright install chromium --only-shell` and `npm run test:journey` in the web project with the site running. Override `STORE_URL` for another local port. This test assumes the demo catalogue and native predictions. It creates two test baskets and sends normal browsing and basket events to the configured demo dataset. It never submits checkout.

Run `npm run test:commerce` against the same local site to check filters, sorting, browser history, quantity changes, undo and guest checkout on desktop and mobile. This creates two more demo baskets with example UK addresses and stops at review with the terms unchecked. It expects Nemi Earl Grey at £8.49 for 30 bags, Royal Mail at £2.50 and fee-free invoicing as the only payment option for a positive total.

Open [the local storefront](https://localhost:44322). The bundled SQLite demo runs without Engage. For Engage, follow the SQL Server setup below. The site also runs with Examine search if you skip the three Relewise settings.

If the dashboard asks you to register `AddRelewise`, check the running environment. The `LocalCatalogue` environment skips Development settings and user secrets. Stop that instance and run `dotnet run --project src/Umbraco.Commerce.DemoStore.Web --launch-profile Kestrel` to load them.

To populate a fresh Relewise dataset, sign into the [local Umbraco backoffice](https://localhost:44322/umbraco) with the bundled demo account, `admin@example.com` / `password1234`. Open **Settings → Relewise Dashboard** and run a full export. Once the entities are in Relewise, try a search or open a category page.

After importing products into Umbraco, repeat the full export and allow time for indexing. Search for a newly imported product by name to verify the update. Examine and Relewise use different matching rules, so broad queries such as "Earl Grey" can return different totals.

If you're running without Relewise, go to **Settings → Advanced → Search** and rebuild the `Umb_PublishedContent` index to populate local search and category results on a fresh checkout.

### Configure product listing filters

On startup the store adds a **Product listing** group to Home, Category and Collection (brand) in Umbraco. In **Content → Home → Product listing → Default filters**, add blocks in the order shoppers should see them, then save and publish. Shop all uses Home. A published category or brand list replaces Home for that page. Clear the page list to inherit again. With both lists empty, the store keeps its original filters and price bands. Search retains its own filters, including Format.

- Add **Brand**, **Category** or **Tasting notes** once each. The current category or brand stays fixed and is omitted from the choices.
- Set **Initially visible values** to e.g. 5 for a **Show more** button. Leave it empty or set it to zero to show all values. Selected values stay visible.
- Choose **Price ranges** for checkboxes. Enter increasing boundaries such as `5, 12.50, 25` for amounts below 5, from 5 to 12.49, from 12.50 to 24.99 and 25 or more. The default boundaries are 10, 20 and 50.
- Alternatively, choose **Price slider** for minimum and maximum controls in whole currency units. The top position removes the upper limit. The slider defaults to 100.

These filters require Relewise. To smoke-test a configured demo, use the example settings at the top of `tests/listing-facets.mjs` and run `node tests/listing-facets.mjs` in the web project.

### Add home page recommendation blocks

The bundled database is the upstream demo seed. To enable the optional home page placements in your own copy:

1. In **Settings**, create a **Recommendation** element type with the alias `recommendation`. Add a **Type** property (`type`) using a single-select dropdown with these choices: Popular Products, Popular Product Categories, Popular Search Terms, Popular Content and Popular Brands.
2. Add a **Take** property (`take`) using a slider from 1 to 10.
3. Add a **Recommendations** property (`recommendations`) to the **Home Page** document type. Use a Block List that allows the **Recommendation** element.
4. In **Content**, add the blocks you want to the home page and publish it. For example, add **Popular Products** and **Popular Brands** with three results each.

## Umbraco Engage and Relewise

The web project includes Umbraco Engage 19.0.0. Use a SQL Server copy of the store for both Umbraco and Engage. The CMS catalogue and media are deployed separately. Preserve the Umbraco document GUIDs when moving the content. To use an existing SQL Server copy locally, set both values before starting the Development profile. Keep credentials out of source control.

```sh
dotnet user-secrets set "ConnectionStrings:umbracoDbDSN" "<SQL Server connection string>" --project src/Umbraco.Commerce.DemoStore.Web
dotnet user-secrets set "ConnectionStrings:umbracoDbDSN_ProviderName" "Microsoft.Data.SqlClient" --project src/Umbraco.Commerce.DemoStore.Web
```

### Umbraco Engage for Umbraco Commerce

`Umbraco.Engage.Commerce` 19.0.0 registers automatically and runs its database migration on startup with SQL Server. The bundled SQLite demo skips Engage and its Commerce integration.

To verify the integration, open the Engage segment editor and look for the Commerce rules for products in the cart and completed orders. To check visitor tracking, start a new storefront session, add a product and complete checkout. With Commerce access, open the visitor's order overview in Engage and check the order number and finalization date.

### Deploy the Blendid profiles

1. Configure the target SQL Server store. In a container set `ConnectionStrings__umbracoDbDSN` and `ConnectionStrings__umbracoDbDSN_ProviderName=Microsoft.Data.SqlClient`. Start the site normally once to finish package migrations. Import the Blendid content if needed.
2. Stop the site and run the seed once from the published app directory with the same database settings. For Docker, pass `--seed-engage` as the argument to the image entrypoint.

   ```sh
   dotnet Umbraco.Commerce.DemoStore.Web.dll --seed-engage
   ```

   From the repository root in Development, use `dotnet run --project src/Umbraco.Commerce.DemoStore.Web -- --seed-engage`.

3. Check the match count, then start the site normally. The complete catalogue matches 3,711 GUIDs, with 3,811 persona scores and 3,711 journey scores. The smaller store in this branch matches 189. The importer skips missing documents and fails if no keys match. Rerun after importing more content. Existing groups, segments and scores are left in place, including local editor changes.

[Profiles.json](src/Umbraco.Commerce.DemoStore.Web/Engage/Profiles.json) defines the Blendid tea shoppers and Blendid tea journey groups, five personas, four stages and nine segments. Each segment follows one active persona or stage. The importer keeps their GUIDs and resolves the local numeric IDs for the rules. Engage's default journey remains available.

[Scores.csv](src/Umbraco.Commerce.DemoStore.Web/Engage/Scores.csv) has one row per document key. Positive values add points, zero leaves that association unset. The columns follow the profile order. Shared pages give every persona equal points. The seed contains no visitor history or Relewise credentials.

### Verify the integration

With Relewise configured, the storefront uses the Engage visitor GUID as the Relewise temporary ID. Login links it to the Umbraco member key. Logout rotates the visitor ID. Existing SQLite installations keep the standalone Relewise cookie.

### Send a form visitor's email to Relewise

With Engage and Relewise enabled, open any form in **Forms → Design → Configure workflow**. Under **On Submit**, add a workflow, give it a name and choose **Relewise → Send visitor email to Relewise**. Under **Email field**, click **Select field** and choose the field that collects the visitor's address. Submit both dialogs and save the form. Contact Blendid uses **Email address**. Each form stores its own selection by alias, so reselect the field if its alias changes.

The workflow sends the guest's selected address as `User.Email` alongside the Engage temporary ID. Only member login supplies an authenticated ID. It skips missing or invalid addresses, signed-in members, previews, simulated segments and visitors without Engage personalization permission. It runs during storefront form submission, so approving or replaying an entry in the backoffice won't update the editor's profile. The form still saves if tracking fails. Failed updates are logged without the address.

Engage pageview, goal and scoring events trigger a user update after the response. Multiple events for one visitor in a request produce one update. The update uses Engage’s active memberships and skips simulated and preview segments.

| Engage membership | Relewise user field |
| --- | --- |
| Segment | Classification `EngageSegment:<segment GUID>` with the segment name as its value. Inactive memberships send null. |
| Persona | `EngagePersonas` and `EngagePersonaIds` string lists |
| Journey stage | `EngageCustomerJourneySteps` and `EngageCustomerJourneyStepIds` string lists |

With a new visitor outside preview mode, open the Black Tea category. Check for Everyday Drinker and Compare, with Everyday tea regulars and Comparing teas as the active classifications. Compare the Engage visitor GUID with the Relewise temporary ID. Segment membership refreshes on pageviews and client-side goal completions. A deleted segment is no longer returned by Engage, so remove its classification separately in Relewise.

## Where the integration lives

| Area | Start here |
| --- | --- |
| Entity mapping and search provider registration | [Program.cs](src/Umbraco.Commerce.DemoStore.Web/Program.cs) maps products, variants, brands, categories and content, then registers the Relewise search providers. |
| Search and product listings | [ProductListingViewComponent.cs](src/Umbraco.Commerce.DemoStore.Web/ProductListingViewComponent.cs) builds the filters, facets and sort order. |
| Commerce mapping and tracking | [Program.cs](src/Umbraco.Commerce.DemoStore.Web/Program.cs) uses the Commerce package for catalog fields, Variants Editor items, basket updates and purchases. Each Variants Editor item exports its selected media URL as `variantImage` alongside the Commerce snapshot’s `image`. The [visitor locator](src/Umbraco.Commerce.DemoStore.Web/StorefrontRelewiseUserLocator.cs) supplies the storefront's temporary ID. |
| Recommendation placements | Start with the [home](src/Umbraco.Commerce.DemoStore.Web/HomeRecommendationsViewComponent.cs), [product](src/Umbraco.Commerce.DemoStore.Web/ProductRecommendationsViewComponent.cs) and [basket](src/Umbraco.Commerce.DemoStore.Web/CartRecommendationsViewComponent.cs) view components. |

For the packages and integration guides, see [Relewise.Integrations.Umbraco](https://github.com/Relewise/relewise-integrations-umbraco). For the original checkout walkthrough and optional SQL Server setup, see the [upstream demo README](https://github.com/umbraco/Umbraco.Commerce.DemoStore/blob/b2bc11bc9a66396784cb9e80ba5a3114dcdc2c9f/README.md).

## License

Copyright © 2023 Umbraco

This demo store is [licensed under MIT](LICENSE.md). The core Umbraco Commerce product is covered by Umbraco's commercial license.
