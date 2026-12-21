using System.Text.RegularExpressions;
using Relewise.Client;
using Relewise.Client.DataTypes;
using Relewise.Client.Requests.Filters;
using Relewise.Client.DataTypes.Search.Sorting.Content;
using Relewise.Client.Requests.Recommendations;
using Relewise.Client.Requests.Search;
using Relewise.Client.Search;
using Relewise.Integrations.Umbraco;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Commerce.DemoStore.Models;
using Umbraco.Extensions;

namespace Umbraco.Commerce.DemoStore;

public record JournalStory(StandardPage Page, StandardPage Section)
{
    private Guid[]? links;
    public Guid[] Links => links ??= TeaJournal.Links(Page);

    public string? Photo => Page.UmbracoUrlName == "earl-grey-and-lavender-honey-latte" ? "/images/lavender-latte.jpg" : null;

    public string? Intro
    {
        get
        {
            if (Section.UmbracoUrlName != "tea-comparisons") return Page.MetaDescription;
            var clues = Regex.Matches(Page.BodyText?.ToString() ?? "", @"<li>([^<]+look for [^<]+)</li>")
                .Take(2).Select(match => System.Net.WebUtility.HtmlDecode(match.Groups[1].Value)).ToArray();
            return clues.Length == 2 ? string.Join(" ", clues) : Page.MetaDescription;
        }
    }

    public bool Mentions(string term) =>
        Page.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
        Section.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
        Page.MetaDescription?.Contains(term, StringComparison.OrdinalIgnoreCase) == true;
}

public sealed class TeaJournal(IServiceProvider services, StorefrontRecommendations recommendations)
{
    public static StandardPage? Root(IPublishedContent current) =>
        current.GetHomePage().Children<StandardPage>().FirstOrDefault(p => p.UmbracoUrlName == "tea-journal");

    // Read the original Umbraco document keys before the rich text converter expands URLs.
    public static Guid[] Links(StandardPage article) =>
        Regex.Matches(article.GetProperty("bodyText")?.GetSourceValue()?.ToString() ?? "",
                @"umb://document/([a-fA-F0-9]{32})")
            .Select(m => Guid.Parse(m.Groups[1].Value)).Distinct().ToArray();

    public static IEnumerable<JournalStory> Stories(StandardPage root) =>
        root.Children<StandardPage>().SelectMany(section => section.Children<StandardPage>()
            .Select((page, index) => (page, section, index)))
            .OrderBy(item => item.index)
            .Select(item => new JournalStory(item.page, item.section));

    public static bool ReadingIntent(string term) =>
        Regex.IsMatch(term, @"\b(recipes?|lattes?|cocktails?|pairings?|pairs? with|compared? to|versus|vs|how to|workshops?|tasting menus?|iced tea recipes?)\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public async Task<JournalStory[]> SearchAsync(IPublishedContent page, HttpContext http, string term)
    {
        if (term.Length < 2 || Root(page) is not { } root) return [];
        http.Response.Headers.CacheControl = "private, no-store";
        var stories = await RankAsync(root, http, term);
        return stories.DistinctBy(story => story.Section.Key).Take(3).ToArray();
    }

    public async Task<IReadOnlyList<IProductPage>> ProductsAsync(StandardPage article, IProductPage[] featured, HttpContext http)
    {
        if (services.GetService<IRecommender>() is not { } recommender) return [];
        var configuration = services.GetRequiredService<RelewiseUmbracoConfiguration>();
        var (user, language, currency) = await recommendations.GetRequestContextAsync(article);
        var ids = await recommendations.RequestIdsAsync("Journal products", async () =>
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(http.RequestAborted);
            timeout.CancelAfter(TimeSpan.FromSeconds(2));
            var request = new ProductsViewedAfterViewingContentRequest(language, currency, "Journal products",
                user, configuration.GetContentId(article))
            {
                Settings = new() { NumberOfRecommendations = 6, AllowFillIfNecessaryToReachNumberOfRecommendations = true }
            };
            if (featured.Length > 0)
                request.Filters = new FilterCollection(new ProductIdFilter(featured.Select(t => configuration.GetContentId(t)), negated: true));
            return (await recommender.RecommendAsync(request, timeout.Token)).Recommendations?.Select(r => r.ProductId);
        }, http.RequestAborted);
        return await recommendations.ResolvePagesAsync<IProductPage>(ids, article);
    }

    public async Task<JournalStory[]> RankAsync(StandardPage root, HttpContext http, string? term = null,
        IPublishedContent? seed = null, StandardPage? section = null, string list = "personal")
    {
        var all = Stories(root).ToArray();
        var stories = all.Where(s => (section == null || section.Key == s.Section.Key) && s.Page.Key != seed?.Key).ToArray();
        if (stories.Length == 0) return [];
        var configuration = services.GetService<RelewiseUmbracoConfiguration>();
        var (user, language, currency) = configuration == null ? default : await recommendations.GetRequestContextAsync(root);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(http.RequestAborted);
        timeout.CancelAfter(TimeSpan.FromSeconds(2));
        var discovery = seed == null && term == null && list == "personal" && configuration != null;
        var history = discovery || list == "read" ? ReadAsync() : Task.FromResult<IEnumerable<string>>([]);
        var products = discovery ? ViewedAsync() : Task.FromResult<IEnumerable<string>>([]);

        async Task<IEnumerable<string>> ReadAsync() =>
            await recommendations.RequestIdsAsync("Journal reading history", async () =>
            {
                if (configuration == null || services.GetService<ISearcher>() is not { } searcher) return [];
                var request = new ContentSearchRequest(language, currency, user, "Journal reading history", null, 0, 100)
                {
                    Filters = new FilterCollection(new ContentRecentlyViewedByUserFilter(DateTimeOffset.UtcNow.AddDays(-30)))
                };
                return (await searcher.SearchAsync(request, timeout.Token)).Results?.Select(r => r.ContentId);
            }, http.RequestAborted);

        async Task<IEnumerable<string>> ViewedAsync() =>
            await recommendations.RequestIdsAsync("Journal tea history", async () =>
            {
                if (services.GetService<IRecommender>() is not { } recommender) return [];
                var request = new RecentlyViewedProductsRequest(language, currency, "Journal tea history", user)
                {
                    Settings = new() { NumberOfRecommendations = 8, AllowFillIfNecessaryToReachNumberOfRecommendations = false }
                };
                return (await recommender.RecommendAsync(request, timeout.Token)).Recommendations?.Select(r => r.ProductId);
            }, http.RequestAborted);

        var ids = await recommendations.RequestIdsAsync("Tea Journal", async () =>
        {
            if (list == "read") return await history;
            if ((term != null || list == "popular") && configuration != null && services.GetService<ISearcher>() is { } searcher)
            {
                var request = new ContentSearchRequest(language, currency, user,
                    list == "popular" ? "Popular stories" : "Tea Journal search", term, 0, list == "popular" ? 100 : 12);
                if (list == "popular")
                {
                    request.Sorting = new ContentPopularitySorting(Relewise.Client.DataTypes.Search.Sorting.Enums.SortOrder.Descending);
                    request.Filters = new FilterCollection(new ContentIdFilter(stories.Select(s => configuration.GetContentId(s.Page))));
                }
                var result = await searcher.SearchAsync(request, timeout.Token);
                return result.Results?.Select(r => r.ContentId);
            }
            if (term == null && list != "popular" && configuration != null && services.GetService<IRecommender>() is { } recommender)
            {
                ContentRecommendationRequest request = seed switch
                {
                    IProductPage => new ContentsViewedAfterViewingProductRequest(language, currency, "Product reading",
                        user, new ProductAndVariantId(configuration.GetContentId(seed))),
                    StandardPage => new ContentsViewedAfterViewingContentRequest(language, currency, "Read next",
                        user, configuration.GetContentId(seed)),
                    _ => new PersonalContentRecommendationRequest(language, currency, section?.Name ?? "Tea Journal", user)
                };
                request.Filters = new FilterCollection(new ContentIdFilter(stories.Select(s => configuration.GetContentId(s.Page))));
                request.Settings = new()
                {
                    NumberOfRecommendations = seed == null ? Math.Min(100, stories.Length) : 6,
                    AllowFillIfNecessaryToReachNumberOfRecommendations = discovery
                };
                var result = await recommender.RecommendAsync(request, timeout.Token);
                return result.Recommendations?.Select(r => r.ContentId);
            }
            return [];
        }, http.RequestAborted);

        static IEnumerable<Guid> Keys(IEnumerable<string> values) =>
            values.Select(id => Guid.TryParse(id, out var key) ? key : Guid.Empty);
        var ranked = Keys(ids).Join(stories, key => key, story => story.Page.Key, (_, story) => story);
        if (list is "read" or "popular") return ranked.DistinctBy(s => s.Page.Key).ToArray();

        IEnumerable<JournalStory> fallback = stories;
        if (term != null)
            fallback = stories.Where(s => s.Mentions(term))
                .OrderByDescending(s => s.Page.Name.Contains(term, StringComparison.OrdinalIgnoreCase));
        if (seed is IProductPage)
            fallback = stories.Where(s => s.Links.Contains(seed.Key) ||
                (seed.Name.Length >= 4 && s.Page.Name.Contains(seed.Name, StringComparison.OrdinalIgnoreCase)))
                .OrderByDescending(s => s.Links.Contains(seed.Key));
        if (seed is StandardPage article)
        {
            var links = Links(article);
            fallback = stories.OrderByDescending(s => s.Links.Intersect(links).Count());
        }

        var ordered = ranked.Concat(fallback).DistinctBy(s => s.Page.Key).ToArray();
        var read = Keys(await history).ToHashSet();
        var teas = await recommendations.ResolvePagesAsync<IProductPage>(await products, root, 8);
        var viewed = teas.Select(tea => tea.Key).ToHashSet();
        if (read.Count == 0 && viewed.Count == 0) return ordered;

        // Keep Relewise order within each group. Explicit links also work for teas with little co-view data.
        var related = all.Where(s => read.Contains(s.Page.Key)).SelectMany(s => s.Links).ToHashSet();
        var names = teas.SelectMany(t => t.Name.Split(' ')).Where(word => word.Length >= 5)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        bool AboutTea(JournalStory story) => story.Links.Any(viewed.Contains) ||
            story.Page.Name.Split(' ').Any(names.Contains) ||
            teas.Any(t => t.Name.Length >= 4 && story.Page.Name.Contains(t.Name, StringComparison.OrdinalIgnoreCase));
        var unread = ordered.Where(s => !read.Contains(s.Page.Key)).ToArray();
        var byTea = unread.Where(AboutTea).Take(3).ToArray();
        var byArticle = unread.Where(s => s.Links.Any(related.Contains)).Take(3).ToArray();
        return byTea.Zip(byArticle).SelectMany(pair => new[] { pair.First, pair.Second })
            .Concat(byTea).Concat(byArticle).Concat(unread).Concat(ordered).DistinctBy(s => s.Page.Key).ToArray();
    }
}
