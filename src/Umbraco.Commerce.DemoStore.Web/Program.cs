using Flurl.Http;
using Relewise.Client.Extensions.DependencyInjection;
using Relewise.Integrations.Umbraco;
using Relewise.Integrations.Umbraco.Commerce;
using Relewise.Integrations.Umbraco.PropertyValueConverters;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Commerce.DemoStore;
using Umbraco.Commerce.DemoStore.Models;
using Umbraco.Engage.Infrastructure.Events;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

var relewiseConfigured = builder.Configuration.GetSection("Relewise").Exists();
var umbraco = builder.CreateUmbracoBuilder()
    .AddBackOffice()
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

if (relewiseConfigured)
{
    builder.Services.AddRelewise(options => options.ReadFromConfiguration(builder.Configuration));
    builder.Services.AddScoped<IRelewiseUserLocator, StorefrontRelewiseUserLocator>();
    builder.Services.AddTransient<INotificationAsyncHandler<MemberLoginSuccessNotification>, RelewiseMemberLoginHandler>();
    builder.Services.AddTransient<INotificationAsyncHandler<MemberLogoutSuccessNotification>, RelewiseMemberLogoutHandler>();
    builder.Services.AddSingleton<EngageProfileSync>();
    builder.Services.AddTransient<CollectionBrandMapper>();
    builder.Services.AddAsyncValueConverter<TextAreaPropertyValueConverter>();
    builder.Services.AddAsyncValueConverter<CommerceMediaConverter>();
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
            product.MapData("images");
            product.VariantsFromChildren(ProductVariant.ModelTypeAlias, variant => variant.MapData("shortDescription"));
        });
        options.MapProduct(MultiVariantProductPage.ModelTypeAlias, product =>
        {
            product.MapCommerceFields(useLowestVariantPrice: true);
            product.VariantsFromProperty("variants");
            product.UseMapper<CollectionBrandMapper>();
            product.AdditionalCategoriesFrom("categories");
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
    });
}

umbraco.Build();

WebApplication app = builder.Build();

await app.BootUmbracoAsync();

if (relewiseConfigured)
{
    var profileSync = app.Services.GetRequiredService<EngageProfileSync>();
    SystemEventService.Register(profileSync);
    app.Lifetime.ApplicationStopped.Register(() => SystemEventService.Unregister(profileSync));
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
