using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Commerce.DemoStore.Models;
using Umbraco.Extensions;
using Umbraco.Commerce.Core.Api;
using Umbraco.Commerce.Core.Models;
using Umbraco.Commerce.Extensions;

namespace Umbraco.Commerce.DemoStore;

public static partial class PublishedContentExtensions
{
    // A sole, fee-free invoice can be confirmed alongside delivery.
    public static async Task<Guid?> SoleInvoiceAsync(this OrderReadOnly order, IUmbracoCommerceApi api)
    {
        if (order.TotalPrice.Value.WithTax <= 0 || order.PaymentInfo.CountryId is not Guid country) return null;
        var allowed = await api.GetPaymentMethodsAllowedInAsync(country).ToListAsync();
        var methods = allowed.Where(method => method.Alias != "zeroValue").ToList();
        if (methods.Count != 1 || methods[0].Alias != "invoicing") return null;
        var fee = await methods[0].TryCalculateFeeAsync();
        return fee.Success && fee.Result!.WithTax == 0 ? methods[0].Id : null;
    }

    public static IPublishedContent? GetNextStep(this ICheckoutStepPage content)
    {
        return content.GetCheckoutPage()?.Children().SkipWhile(x => !x.Id.Equals(content.Id)).Skip(1).FirstOrDefault();
    }
    
    public static IPublishedContent? GetPreviousStep(this ICheckoutStepPage content)
    {
        return content.GetCheckoutPage()?.Children().TakeWhile(x => !x.Id.Equals(content.Id)).LastOrDefault();
    }
}
