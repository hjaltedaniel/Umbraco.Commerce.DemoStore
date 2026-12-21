using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.PropertyEditors;
using Umbraco.Cms.Core.Serialization;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Strings;
using Umbraco.Commerce.DemoStore.Models;

namespace Umbraco.Commerce.DemoStore;

internal sealed class ListingFacetSetup(IContentTypeService types, IDataTypeService data, IShortStringHelper strings,
    PropertyEditorCollection editors, IConfigurationEditorJsonSerializer serializer, IRuntimeState runtime)
    : INotificationAsyncHandler<UmbracoApplicationStartedNotification>
{
    public async Task HandleAsync(UmbracoApplicationStartedNotification notification, CancellationToken cancellationToken)
    {
        if (runtime.Level != RuntimeLevel.Run) return;
        const string listName = "Product listing - Filters";
        const string blockListUi = "Umb.PropertyEditorUi.BlockList";
        var user = Constants.Security.SuperUserKey;
        var list = await data.GetAsync(listName);
        if (list is { EditorAlias: "Umbraco.BlockList", EditorUiAlias: null or "" or "Umbraco.BlockList" })
        {
            list.EditorUiAlias = blockListUi;
            var repaired = await data.UpdateAsync(list, user);
            if (!repaired.Success) throw new InvalidOperationException($"{listName}: {repaired.Status}");
        }

        var aliases = new[] { HomePage.ModelTypeAlias, CategoryPage.ModelTypeAlias, CollectionPage.ModelTypeAlias };
        var pages = aliases.Select(alias => types.Get(alias)).OfType<IContentType>()
            .Where(type => type.PropertyTypes.All(property => property.Alias != "listingFacets")).ToArray();
        if (pages.Length == 0) return;

        var numeric = await data.GetAsync("Numeric") ?? throw new InvalidOperationException("Missing Numeric data type.");
        var text = await data.GetAsync("Textstring") ?? throw new InvalidOperationException("Missing Textstring data type.");

        async Task<object> Block(string alias, string name)
        {
            var type = types.Get(alias);
            if (type == null)
            {
                type = new ContentType(strings, -1) { Name = name, Alias = alias, IsElement = true, Icon = "icon-filter" };
                if (alias == "listingPriceSlider")
                    type.AddPropertyType(new PropertyType(strings, numeric, "sliderMaximum")
                    {
                        Name = "Slider maximum", Description = "Whole currency units. Leave blank for 100. The top position includes higher prices."
                    });
                else
                    type.AddPropertyType(new PropertyType(strings, numeric, "visibleValues")
                    {
                        Name = "Initially visible values", Description = "Leave blank or enter 0 to show all values."
                    });
                if (alias == "listingPriceRanges")
                    type.AddPropertyType(new PropertyType(strings, text, "priceBreaks")
                    {
                        Name = "Price boundaries", Description = "Increasing amounts separated by commas, e.g. 5, 12.50, 25. Leave blank for 10, 20, 50."
                    });
                var created = await types.CreateAsync(type, user);
                if (!created.Success) throw new InvalidOperationException($"{name}: {created.Result}");
            }
            return new { contentElementTypeKey = type.Key, label = name };
        }

        if (list == null)
        {
            var editor = editors["Umbraco.BlockList"]!;
            list = new DataType(editor, serializer)
            {
                Name = listName,
                EditorUiAlias = blockListUi,
                ConfigurationData = new Dictionary<string, object>
                {
                    ["blocks"] = new[]
                    {
                        await Block("listingBrand", "Brand"),
                        await Block("listingCategory", "Category"),
                        await Block("listingTastingNotes", "Tasting notes"),
                        await Block("listingPriceRanges", "Price ranges"),
                        await Block("listingPriceSlider", "Price slider")
                    }
                }
            };
            var created = await data.CreateAsync(list, user);
            if (!created.Success) throw new InvalidOperationException($"{listName}: {created.Status}");
        }

        foreach (var type in pages)
        {
            type.AddPropertyGroup("listing", "Product listing");
            type.AddPropertyType(new PropertyType(strings, list, "listingFacets")
            {
                Name = type.Alias == HomePage.ModelTypeAlias ? "Default filters" : "Filters",
                Description = (type.Alias == HomePage.ModelTypeAlias ? "Leave empty for the built-in filters." : "Leave empty to inherit Home.") +
                    " Add filters in display order. Use each once and choose one price style. The current category or brand is always fixed."
            }, "listing");
            var updated = await types.UpdateAsync(type, user);
            if (!updated.Success) throw new InvalidOperationException($"{type.Alias}: {updated.Result}");
        }
    }
}
