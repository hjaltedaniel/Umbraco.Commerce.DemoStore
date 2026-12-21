using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Umbraco.Cms.Core;
using Umbraco.Extensions;
using Umbraco.Cms.Core.Cache;
using Umbraco.Cms.Core.Logging;
using Umbraco.Cms.Core.Routing;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Web;
using Umbraco.Cms.Infrastructure.Persistence;
using Umbraco.Cms.Web.Website.Controllers;
using Umbraco.Commerce.Common.Validation;
using Umbraco.Commerce.Core.Api;
using Umbraco.Commerce.Core.Models;
using Umbraco.Commerce.DemoStore.Models;
using Umbraco.Commerce.DemoStore.Web.Dtos;
using Umbraco.Commerce.Extensions;

namespace Umbraco.Commerce.DemoStore.Web.Controllers;

public class CartSurfaceController(
    IPublishedContentQuery content,
    IUmbracoContextAccessor umbracoContextAccessor,
    IUmbracoDatabaseFactory databaseFactory,
    ServiceContext services,
    AppCaches appCaches,
    IProfilingLogger profilingLogger,
    IPublishedUrlProvider publishedUrlProvider,
    IUmbracoCommerceApi commerceApi)
    : SurfaceController(umbracoContextAccessor, databaseFactory, services, appCaches, profilingLogger,
        publishedUrlProvider)
{
    [HttpPost]
    public async Task<IActionResult> AddToCart(AddToCartDto postModel)
    {
        var returnReceipt = Request.Headers.Accept == "application/json" && CurrentPage is HomePage or IProductPage or CartPage;
        JsonResult? receipt = null;
        if (returnReceipt && (string.IsNullOrWhiteSpace(postModel.ProductReference) ||
                              postModel.Quantity < 1 || postModel.Quantity % 1 != 0))
            return BadRequest();

        try
        {
            await commerceApi.Uow.ExecuteAsync(async uow =>
            {
                var store = CurrentPage!.GetStore()!;
                var order = await commerceApi.GetOrCreateCurrentOrderAsync(store.Id)!
                    .AsWritableAsync(uow)
                    .AddProductAsync(postModel.ProductReference, postModel.ProductVariantReference, postModel.Quantity);
                await commerceApi.SaveOrderAsync(order);
                // Undo posts from the basket and should not leave a receipt for a later page.
                if (returnReceipt || CurrentPage is HomePage or IProductPage)
                {
                    var added = order.OrderLines.FirstOrDefault(line =>
                        line.ProductReference == postModel.ProductReference &&
                        (line.ProductVariantReference ?? "") == (postModel.ProductVariantReference ?? ""));
                    if (returnReceipt && added != null)
                    {
                        receipt = Json(new
                        {
                            name = added.Name.PackLabel(),
                            attributes = string.Join(" / ", added.Attributes.Select(attr => attr.Value)),
                            quantity = (int)postModel.Quantity,
                            unitPrice = (await added.UnitPrice.WithoutAdjustments.FormattedAsync()).ToString(),
                            count = (int)order.TotalQuantity,
                            subtotal = (await order.SubtotalPrice.WithoutAdjustments.FormattedAsync()).ToString()
                        });
                    }
                    else if (!returnReceipt)
                    {
                        TempData["addedName"] = added?.Name.PackLabel();
                        TempData["addedProductReference"] = postModel.ProductReference;
                    }
                }
                uow.Complete();
            });
        }
        catch (ValidationException ex)
        {
            if (returnReceipt) return UnprocessableEntity();
            ModelState.AddModelError("productReference", "Failed to add product to cart");

            return CurrentUmbracoPage();
        }

        if (returnReceipt) return receipt is null ? Conflict() : receipt;
        return RedirectToCurrentUmbracoPage();
    }

    [HttpPost]
    public async Task<IActionResult> UpdateCart(UpdateCartDto postModel, bool checkout = false)
    {
        if (!ModelState.IsValid || postModel.OrderLines is not { Length: > 0 } ||
            System.Array.Exists(postModel.OrderLines, line => line.Quantity < 1 || line.Quantity % 1 != 0))
        {
            ModelState.AddModelError("", "Enter a whole quantity of at least one for each item.");
            return CurrentUmbracoPage();
        }

        try
        {
            await commerceApi.Uow.ExecuteAsync(async uow =>
            {
                var store = CurrentPage!.GetStore()!;
                var order = await commerceApi.GetOrCreateCurrentOrderAsync(store.Id)!
                    .AsWritableAsync(uow);

                foreach (var orderLine in postModel.OrderLines)
                {
                    await order.WithOrderLine(orderLine.Id)
                        .SetQuantityAsync(orderLine.Quantity);
                }

                await commerceApi.SaveOrderAsync(order);
                uow.Complete();
            });
        }
        catch (ValidationException ex)
        {
            ModelState.AddModelError("productReference", "Failed to update cart");

            return CurrentUmbracoPage();
        }

        if (checkout)
            return RedirectToUmbracoPage(CurrentPage!.GetCheckoutPage()!.Key);

        if (Request.Headers.Accept == "application/json")
        {
            var order = (await CurrentPage!.GetCurrentOrderAsync())!;
            var totals = new Dictionary<Guid, string>();
            foreach (var line in order.OrderLines)
                totals[line.Id] = await line.TotalPrice.WithoutAdjustments.FormattedAsync();

            return Json(new
            {
                totals,
                count = (int)order.TotalQuantity,
                subtotal = (await order.SubtotalPrice.WithoutAdjustments.FormattedAsync()).ToString()
            });
        }

        TempData["cartUpdated"] = "true";

        return RedirectToCurrentUmbracoPage();
    }

    [HttpPost]
    public async Task<IActionResult> ChangePack(Guid lineId, Guid packId, int? undoQuantity)
    {
        var changed = false;
        try
        {
            await commerceApi.Uow.ExecuteAsync(async uow =>
            {
                var current = await CurrentPage!.GetCurrentOrderAsync();
                var line = current?.OrderLines.FirstOrDefault(x => x.Id == lineId);
                if (line == null || !Guid.TryParse(line.ProductReference, out var key) || key == packId ||
                    content.Content(key) is not ProductVariant original ||
                    content.Content(packId) is not ProductVariant replacement ||
                    original.Parent()?.Key != replacement.Parent()?.Key) return;

                // Undo moves only the units we added, even if the destination already existed.
                var quantity = undoQuantity ?? (int)line.Quantity;
                if (quantity < 1 || quantity > line.Quantity) return;
                var order = await current!.AsWritableAsync(uow);
                if (quantity == line.Quantity)
                    await order.RemoveOrderLineAsync(lineId);
                else
                    await order.WithOrderLine(lineId).SetQuantityAsync(line.Quantity - quantity);

                var reference = replacement.GetProductReference();
                await order.AddProductAsync(reference, null, quantity);
                await commerceApi.SaveOrderAsync(order);
                var destination = order.OrderLines.First(x => x.ProductReference == reference);
                uow.Complete();
                changed = true;

                TempData["packMessage"] = $"{quantity} × {original.Parent()?.Name} · {original.Name.PackLabel()} → {replacement.Name.PackLabel()}";
                if (undoQuantity == null)
                {
                    TempData["packLine"] = destination.Id.ToString();
                    TempData["previousPack"] = line.ProductReference;
                    TempData["packQuantity"] = quantity;
                }
            });
        }
        catch (ValidationException)
        {
            changed = false;
        }

        if (!changed) TempData["packError"] = "Couldn’t change that pack. Check the current quantity and available packs.";
        return RedirectToCurrentUmbracoPage();
    }

    [HttpGet]
    public async Task<IActionResult> RemoveFromCart(RemoveFromCartDto postModel)
    {
        try
        {
            await commerceApi.Uow.ExecuteAsync(async uow =>
            {
                var store = CurrentPage!.GetStore()!;
                var order = await commerceApi.GetOrCreateCurrentOrderAsync(store.Id)!
                    .AsWritableAsync(uow);
                var removed = order.OrderLines.FirstOrDefault(line => line.Id == postModel.OrderLineId);
                if (removed == null) return;

                await order.RemoveOrderLineAsync(postModel.OrderLineId);
                await commerceApi.SaveOrderAsync(order);
                uow.Complete();

                TempData["removedName"] = removed.Name.PackLabel();
                TempData["removedQuantity"] = (int)removed.Quantity;
                TempData["removedProduct"] = removed.ProductReference;
                TempData["removedVariant"] = removed.ProductVariantReference;
            });
        }
        catch (ValidationException ex)
        {
            ModelState.AddModelError("productReference", "Failed to remove cart item");

            return CurrentUmbracoPage();
        }

        return RedirectToCurrentUmbracoPage();
    }
}
