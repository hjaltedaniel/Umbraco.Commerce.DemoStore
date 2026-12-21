using System.Net;
using Flurl.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Relewise.Client.Extensions.DependencyInjection;
using Relewise.Integrations.Umbraco;
using Relewise.Integrations.Umbraco.Commerce;
using Relewise.Integrations.Umbraco.PropertyValueConverters;
using Relewise.Integrations.Umbraco.Search;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.Search;
using Umbraco.Cms.Search.Provider.Examine.Services;
using Umbraco.Commerce.DemoStore;
using Umbraco.Commerce.DemoStore.Models;
using Umbraco.Engage.Infrastructure.Events;
using Umbraco.Engage.Infrastructure.Personalization.Segments.Rules;
using Umbraco.Forms.Core.Providers.Extensions;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
if (IPAddress.TryParse(builder.Configuration["Hosting:ReverseProxyAddress"], out var reverseProxyAddress))
{
    builder.Services.Configure<ForwardedHeadersOptions>(options =>
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        options.KnownProxies.Add(reverseProxyAddress);
    });
}

// Engage's startup check rejects the bundled SQLite store.
var useEngage = !string.Equals(builder.Configuration["ConnectionStrings:umbracoDbDSN_ProviderName"],
    "Microsoft.Data.Sqlite", StringComparison.OrdinalIgnoreCase);
var seedEngage = args.Contains("--seed-engage");
if (seedEngage && !useEngage)
{
    throw new InvalidOperationException("Engage seeding requires a SQL Server store. Check both umbracoDbDSN settings.");
}

if (!useEngage)
{
    var exclusions = builder.Configuration.GetSection("Umbraco:CMS:TypeFinder:AdditionalAssemblyExclusionEntries");
    exclusions[exclusions.GetChildren().Count().ToString()] = "Umbraco.Engage";
}

var relewiseConfigured = builder.Configuration.GetSection("Relewise").Exists();
builder.Services.AddScoped<StorefrontRecommendations>();
builder.Services.AddScoped<TeaJournal>();
builder.Services.AddKeyedTransient<ISearcher>("catalog-browsing", (services, _) =>
    services.GetRequiredService<IExamineSearcher>());

var umbraco = builder.CreateUmbracoBuilder()
    .AddBackOffice()
    .AddNotificationHandler<ContentSavingNotification, TastingFlightValidator>()
    .AddNotificationHandler<ContentSavingNotification, ListingFacetValidator>()
    .AddNotificationAsyncHandler<UmbracoApplicationStartedNotification, ListingFacetSetup>()
    .AddWebsite()
    .AddDeliveryApi()
    .AddDemoStore(commerce =>
    {
        if (relewiseConfigured)
        {
            commerce.AddRelewiseTracking();
        }
    })
    .AddComposers();

if (useEngage)
{
    builder.Services.AddSingleton<TriggerStore>();
    builder.Services.AddSingleton<INotificationAsyncHandler<CategoryInterestReceived>>(s => s.GetRequiredService<TriggerStore>());
    builder.Services.AddTransient<ISegmentRuleFactory, CategoryInterestRuleFactory>();
}

if (relewiseConfigured)
{
    builder.Services.AddRelewise(options => options.ReadFromConfiguration(builder.Configuration));
    builder.Services.AddScoped<IRelewiseUserLocator, StorefrontRelewiseUserLocator>();
    builder.Services.AddTransient<INotificationAsyncHandler<MemberLoginSuccessNotification>, RelewiseMemberLoginHandler>();
    if (useEngage)
    {
        builder.Services.AddTransient<INotificationAsyncHandler<MemberLogoutSuccessNotification>, RelewiseMemberLogoutHandler>();
        umbraco.FormsWorkflows().Add<RelewiseEmailWorkflow>();
        builder.Services.AddSingleton<EngageProfileSync>();
    }
    builder.Services.AddTransient<CollectionBrandMapper>();
    builder.Services.AddAsyncValueConverter<TextAreaPropertyValueConverter>();
    builder.Services.AddAsyncValueConverter<CommerceMediaConverter>();
    builder.Services.AddAsyncValueConverter<TastingNotesConverter>();
    umbraco.AddRelewise(options =>
    {
        options.UseContentKeysAsIds = true;
        options.MapProduct(ProductPage.ModelTypeAlias, product =>
        {
            product.MapCommerceFields(useLowestVariantPrice: true);
            product.UseMapper<CollectionBrandMapper>();
            product.AdditionalCategoriesFrom("categories");
            product.MapData("shortDescription");
            product.MapData("longDescription");
            product.MapData("tastingNotes");
            product.MapData("images");
            product.VariantsFromChildren(ProductVariant.ModelTypeAlias, variant => variant.MapData("shortDescription"));
        });
        options.MapProduct(MultiVariantProductPage.ModelTypeAlias, product =>
        {
            product.MapCommerceFields(useLowestVariantPrice: true);
            product.VariantsFromProperty("variants", variant =>
                variant.MapData("image", field =>
                {
                    field.DataKey = "variantImage";
                    field.UseConverter<CommerceMediaConverter>();
                }));
            product.UseMapper<CollectionBrandMapper>();
            product.AdditionalCategoriesFrom("categories");
            product.MapData("shortDescription");
            product.MapData("longDescription");
            product.MapData("tastingNotes");
            product.MapData("images");
        });
        options.MapProductCategory(CategoryPage.ModelTypeAlias, category =>
        {
            category.MapData("description");
            category.MapData("image");
        });
        options.MapBrand(CollectionPage.ModelTypeAlias, brand =>
        {
            brand.MapData("description");
            brand.MapData("image");
        });
        options.MapContent(StandardPage.ModelTypeAlias, page => page.AutoMap());
        options.ConfigureSearch(search =>
        {
            search.AddProductProvider("relewise-products");
            search.AddProductProvider(ProductListingRequest.Provider, product =>
            {
                product.Map(entity => entity.Id, ProductListingViewComponent.IdField);
                product.Map(entity => entity.Brand, ProductListingViewComponent.BrandField);
                product.Map(entity => entity.CategoryPaths, ProductListingViewComponent.CategoryField);
                product.MapData<string[]>(ProductListingViewComponent.TastingNotesField);
                product.Map(entity => entity.DisplayName, ProductListingViewComponent.NameField);
                product.Map(entity => entity.SalesPrice, ProductListingViewComponent.PriceField);
                product.ConfigureRequest((request, context) =>
                {
                    if (context.Services.GetRequiredService<IHttpContextAccessor>().HttpContext?
                        .Features.Get<ListingCurrency>() is { } currency)
                    {
                        request.Currency = new Relewise.Client.DataTypes.Currency(currency.Code);
                    }
                });
            });
            search.AddContentProvider("relewise-content");
            search.DefaultPublishedContentProviderAlias = "relewise-products";
        });
    });
}

umbraco.Build();

WebApplication app = builder.Build();

await app.BootUmbracoAsync();

if (seedEngage)
{
    using var scope = app.Services.CreateScope();
    EngageSeed.Apply(scope.ServiceProvider, builder.Configuration);
    return;
}

if (useEngage)
{
    await app.Services.GetRequiredService<TriggerStore>().InitializeAsync();
    app.MapPost("/api/relewise/triggers", TriggerEndpoint.Receive)
        .WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(1_048_576));
}

if (relewiseConfigured && useEngage)
{
    // Engage dispatches all implemented event interfaces to each registered listener.
    var profiles = app.Services.GetRequiredService<EngageProfileSync>();
    SystemEventService.Register<AnalyticsPageviewExtractedEvent>(profiles);
    app.Lifetime.ApplicationStopped.Register(() => SystemEventService.Unregister(profiles));
}

if (reverseProxyAddress is not null)
{
    app.UseForwardedHeaders();
}

if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

app.Use(async (context, next) =>
{
    context.Response.Headers.Append("X-Frame-Options", "SAMEORIGIN");
    context.Response.Headers.Append("X-Content-Type-Options", "nosniff");
    await next();
});

FlurlHttp.Clients.WithDefaults(cfg => cfg.OnError(async (req) =>
{
    // When error happens, try to log the response body if possible.
    try
    {
        var logger = app.Services.GetRequiredService<ILogger<IFlurlRequest>>();
        var responseBody = await req.Response.GetStringAsync();
        logger.LogError("Http request failed. Response body: \"{responseBody}\"", responseBody);
    }
    catch
    {
        // Ignore any error when logging.
    }
}));

app.UseUmbraco()
    .WithMiddleware(u =>
    {
        u.UseBackOffice();
        u.UseWebsite();
        if (relewiseConfigured)
        {
            u.TrackEntityViews();
        }
    })
    .WithEndpoints(u =>
    {
        u.UseBackOfficeEndpoints();
        u.UseWebsiteEndpoints();
    });

await app.RunAsync();
