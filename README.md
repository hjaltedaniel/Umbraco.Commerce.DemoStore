# Relewise × Umbraco Commerce Demo Store

This demo adds Relewise search, recommendations and behavioral tracking to [Umbraco's Commerce Demo Store](https://github.com/umbraco/Umbraco.Commerce.DemoStore). It uses the original Blendid tea shop, built on Umbraco CMS 19 and Umbraco Commerce 19.

## What to try

- **Search and browse.** Search for tea, then filter by brand, category or price. Category and brand pages use the same product listing, with relevance, name and price sorting.
- **See recommendations in context.** Product pages show “Frequently bought together” and “Shoppers also viewed,” and the basket suggests complementary products. You can also add recommendation blocks to the home page in Umbraco. Results depend on the dataset and its behavioral history.
- **Follow the tracking.** Relewise middleware tracks views of mapped entities. Umbraco Commerce notifications track basket changes and completed orders using the same Relewise visitor identity as search and recommendations.

## Run locally

You'll need the .NET 11 SDK. For the Relewise experience, you'll also need a Relewise dataset ID, an API key and a server URL. Use a demo dataset because the site exports the catalogue and sends activity to the configured dataset.

This branch uses local v19.1.0 builds of the Relewise Core, Search and Commerce packages. Use revision `b25fe89` or later of the [integration repository](https://github.com/Relewise/relewise-integrations-umbraco). Run this from the demo repository root before restoring or building the Docker image:

```sh
integration_repo=/Library/Projects/relewise-integrations-umbraco
feed="$PWD/src/.local-nuget"
for project in Integrations.Umbraco Integrations.Umbraco.Search Integrations.Umbraco.Commerce; do
    dotnet pack "$integration_repo/src/$project/$project.csproj" \
        -c Release -p:UmbracoMajorVersion=19 -o "$feed" || break
done
```

The web project adds the ignored feed to NuGet restore sources when it exists. To verify the source or pick up a rebuilt package with the same version, restore with a fresh package cache using `dotnet restore --packages <empty-directory>`.

```sh
git clone https://github.com/hjaltedaniel/Umbraco.Commerce.DemoStore.git
cd Umbraco.Commerce.DemoStore
dotnet user-secrets set "Relewise:DatasetId" "<dataset-id>" --project src/Umbraco.Commerce.DemoStore.Web
dotnet user-secrets set "Relewise:ApiKey" "<api-key>" --project src/Umbraco.Commerce.DemoStore.Web
dotnet user-secrets set "Relewise:ServerUrl" "<server-url>" --project src/Umbraco.Commerce.DemoStore.Web
dotnet run --project src/Umbraco.Commerce.DemoStore.Web
```

Open [the local storefront](https://localhost:44322). The repo ships with a SQLite demo database. The site also runs with Examine search if you skip the three Relewise settings.

To populate a fresh Relewise dataset, sign into the [local Umbraco backoffice](https://localhost:44322/umbraco) with the bundled demo account, `admin@example.com` / `password1234`. Open **Settings → Relewise Dashboard** and run a full export. Once the entities are in Relewise, try a search or open a category page.

If you're running without Relewise, go to **Settings → Advanced → Search** and rebuild the `Umb_PublishedContent` index to populate local search and category results on a fresh checkout.

### Add home page recommendation blocks

The bundled database is the upstream demo seed. To enable the optional home page placements in your own copy:

1. In **Settings**, create a **Recommendation** element type with the alias `recommendation`. Add a **Type** property (`type`) using a single-select dropdown with these choices: Popular Products, Popular Product Categories, Popular Search Terms, Popular Content and Popular Brands.
2. Add a **Take** property (`take`) using a slider from 1 to 10.
3. Add a **Recommendations** property (`recommendations`) to the **Home Page** document type. Use a Block List that allows the **Recommendation** element.
4. In **Content**, add the blocks you want to the home page and publish it. For example, add **Popular Products** and **Popular Brands** with three results each.

## Where the integration lives

| Area | Start here |
| --- | --- |
| Entity mapping and search provider registration | [Program.cs](src/Umbraco.Commerce.DemoStore.Web/Program.cs) maps products, variants, brands, categories and content, then registers the Relewise search providers. |
| Search and product listings | [ProductListingViewComponent.cs](src/Umbraco.Commerce.DemoStore.Web/ProductListingViewComponent.cs) builds the filters, facets and sort order. |
| Commerce mapping and tracking | [Program.cs](src/Umbraco.Commerce.DemoStore.Web/Program.cs) uses the Commerce package for catalog fields, Variants Editor items, basket updates and purchases. The [visitor locator](src/Umbraco.Commerce.DemoStore.Web/StorefrontRelewiseUserLocator.cs) supplies the storefront's temporary ID. |
| Recommendation placements | Start with the [home](src/Umbraco.Commerce.DemoStore.Web/HomeRecommendationsViewComponent.cs), [product](src/Umbraco.Commerce.DemoStore.Web/ProductRecommendationsViewComponent.cs) and [basket](src/Umbraco.Commerce.DemoStore.Web/CartRecommendationsViewComponent.cs) view components. |

For the packages and integration guides, see [Relewise.Integrations.Umbraco](https://github.com/Relewise/relewise-integrations-umbraco). For the original checkout walkthrough and optional SQL Server setup, see the [upstream demo README](https://github.com/umbraco/Umbraco.Commerce.DemoStore/blob/b2bc11bc9a66396784cb9e80ba5a3114dcdc2c9f/README.md).

## License

Copyright © 2023 Umbraco

This demo store is [licensed under MIT](LICENSE.md). The core Umbraco Commerce product is covered by Umbraco's commercial license.
