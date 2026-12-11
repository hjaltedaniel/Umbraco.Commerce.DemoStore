using System.Net;
using Flurl.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Relewise.Client.Extensions.DependencyInjection;
using Relewise.Integrations.Umbraco;
using Relewise.Integrations.Umbraco.PropertyValueConverters;
using Relewise.Integrations.Umbraco.Search;
using Umbraco.Cms.Core.Search;
using Umbraco.Cms.Search.Provider.Examine.Services;
using Umbraco.Commerce.Core.Events.Notification;
using Umbraco.Commerce.DemoStore;
using Umbraco.Commerce.DemoStore.Models;
using Umbraco.Commerce.Extensions;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
if (IPAddress.TryParse(builder.Configuration["Hosting:ReverseProxyAddress"], out var reverseProxyAddress))
{
    builder.Services.Configure<ForwardedHeadersOptions>(options =>
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        options.KnownProxies.Add(reverseProxyAddress);
    });
}

var relewiseConfigured = builder.Configuration.GetSection("Relewise").Exists();
builder.Services.AddScoped<StorefrontRecommendations>();
builder.Services.AddKeyedTransient<ISearcher>("catalog-browsing", (services, _) =>
    services.GetRequiredService<IExamineSearcher>());

var umbraco = builder.CreateUmbracoBuilder()
    .AddBackOffice()
    .AddWebsite()
    .AddDeliveryApi()
    .AddDemoStore(commerce =>
    {
        if (relewiseConfigured)
        {
            commerce.WithNotificationEvent<OrderSavingNotification>().RegisterHandler<RelewiseCartTracking>();
            commerce.WithNotificationEvent<OrderFinalizedNotification>().RegisterHandler<RelewiseOrderTracking>();
        }
    })
    .AddComposers();

if (relewiseConfigured)
{
    builder.Services.AddRelewise(options => options.ReadFromConfiguration(builder.Configuration));
    builder.Services.AddSingleton<IRelewiseUserLocator, StorefrontRelewiseUserLocator>();
    builder.Services.AddTransient<RelewiseCommerceTracker>();
    builder.Services.AddTransient<RelewiseOrderLineIds>();
    builder.Services.AddTransient<CollectionBrandMapper>();
    builder.Services.AddSingleton<CommerceVariantUpdates>();
    builder.Services.AddAsyncValueConverter<TextAreaPropertyValueConverter>();
    builder.Services.AddAsyncValueConverter<CommerceMediaConverter>();
    umbraco.AddRelewise(options =>
    {
        options.UseContentKeysAsIds = true;
        options.MapProduct(ProductPage.ModelTypeAlias, product =>
        {
            product.UseMapper<CollectionBrandMapper>();
            product.AdditionalCategoriesFrom("categories");
            product.MapData("sku");
            product.MapData("shortDescription");
            product.MapData("longDescription");
            product.MapData("images");
            product.MapData("isGiftCard");
            product.Map(entity => entity.SalesPrice, "price", price => price.UseConverter<CommercePriceConverter>());
            product.VariantsFromChildren(ProductVariant.ModelTypeAlias, variant =>
            {
                variant.MapData("sku");
                variant.MapData("shortDescription");
                variant.Map(entity => entity.SalesPrice, "price", price => price.UseConverter<CommercePriceConverter>());
            });
        });
        CommerceVariantUpdates.MapMultiVariantProduct(options, product =>
        {
            product.UseMapper<CommerceVariantMapper>();
            product.AdditionalCategoriesFrom("categories");
            product.MapData("sku");
            product.MapData("shortDescription");
            product.MapData("longDescription");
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
                product.Map(entity => entity.Brand, ProductListingViewComponent.BrandField);
                product.Map(entity => entity.CategoryPaths, ProductListingViewComponent.CategoryField);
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
    CommerceVariantUpdates.ConfigureTracker(builder.Services);
}

umbraco.Build();

WebApplication app = builder.Build();

await app.BootUmbracoAsync();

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
