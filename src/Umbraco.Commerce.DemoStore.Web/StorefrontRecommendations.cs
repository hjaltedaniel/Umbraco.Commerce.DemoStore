using System.Globalization;
using Relewise.Client.DataTypes;
using Relewise.Integrations.Umbraco;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.PublishedCache;
using Umbraco.Commerce.Core.Services;
using Umbraco.Extensions;

namespace Umbraco.Commerce.DemoStore;

public sealed class StorefrontRecommendations(
    IServiceProvider services,
    IPublishedContentCache contentCache,
    ICurrencyService currencies,
    ILogger<StorefrontRecommendations> logger)
{
    internal const int PlacementSize = 3;

    internal async Task<(User User, Language Language, Currency? Currency)> GetRequestContextAsync(
        IPublishedContent currentPage, Guid? orderCurrencyId = null)
    {
        var user = await services.GetRequiredService<IRelewiseUserLocator>().GetUserAsync();
        var language = new Language(CultureInfo.CurrentUICulture);
        var currencyId = orderCurrencyId ?? (currentPage.GetStore() is { } store
            ? (await currentPage.GetCurrentOrderAsync())?.CurrencyId ?? store.BaseCurrencyId
            : null);
        var currency = currencyId is { } id && await currencies.GetCurrencyAsync(id) is { } storeCurrency
            ? new Currency(storeCurrency.Code)
            : Currency.Undefined;
        return (user, language, currency);
    }

    internal async Task<IEnumerable<string>> RequestIdsAsync(string placement, Func<Task<IEnumerable<string>?>> recommend,
        CancellationToken cancellationToken)
    {
        try
        {
            return await recommend() ?? [];
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(exception, "Could not load {Placement} recommendations for the storefront.", placement);
            return [];
        }
    }

    internal async Task<IReadOnlyList<T>> ResolvePagesAsync<T>(IEnumerable<string> ids, IPublishedContent currentPage,
        int take = PlacementSize)
        where T : IPublishedContent
    {
        var pages = new List<T>();
        var seen = new HashSet<Guid> { currentPage.Key };
        var rootKey = currentPage.Root().Key;
        foreach (var id in ids)
        {
            if (Guid.TryParse(id, out var key)
                && seen.Add(key)
                && await contentCache.GetByIdAsync(key) is T page
                && page.Root().Key == rootKey
                && page.Url() is not ("" or "#"))
            {
                pages.Add(page);
                if (pages.Count == take)
                {
                    break;
                }
            }
        }

        return pages;
    }
}
