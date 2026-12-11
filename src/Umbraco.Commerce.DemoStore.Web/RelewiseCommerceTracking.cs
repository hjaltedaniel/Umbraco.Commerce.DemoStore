using Relewise.Client;
using Relewise.Client.DataTypes;
using Relewise.Integrations.Umbraco;
using Umbraco.Commerce.Common.Events;
using Umbraco.Commerce.Core.Api;
using Umbraco.Commerce.Core.Events.Notification;
using Umbraco.Commerce.Core.Models;
using CommerceOrder = Umbraco.Commerce.Core.Models.Order;
using RelewiseOrder = Relewise.Client.DataTypes.Order;

namespace Umbraco.Commerce.DemoStore;

internal sealed class RelewiseCartTracking(
    IUmbracoCommerceApi commerceApi,
    IRelewiseUserLocator userLocator,
    RelewiseCommerceTracker tracker)
    : NotificationEventHandlerBase<OrderSavingNotification>
{
    public override async Task HandleAsync(OrderSavingNotification notification, CancellationToken cancellationToken)
    {
        var order = notification.Order;
        if (order.IsFinalizing || order.IsFinalized || order.IsProcessing || commerceApi.Uow.Current is not { } unitOfWork)
        {
            return;
        }

        // Keep the visitor ID on the order so payment callbacks can use it without the storefront cookie.
        var user = await userLocator.GetUserAsync();
        if (user.TemporaryId is { } id && RelewiseCommerceTracker.GetVisitorId(order) != id)
        {
            await order.SetPropertyAsync(RelewiseCommerceTracker.VisitorProperty, new PropertyValue(id, isServerSideOnly: true));
        }

        while (unitOfWork.Outer is { } outer)
        {
            unitOfWork = outer;
        }

        var key = $"Relewise.CartTracking.{order.Id}";
        if (unitOfWork.Items.TryGetValue(key, out var item) && item is PendingCart pending)
        {
            pending.Order = order;
            return;
        }

        var previousOrder = order.IsNew ? null : await commerceApi.GetOrderAsync(order.Id);
        var cart = new PendingCart(order, previousOrder);
        unitOfWork.Items[key] = cart;
        unitOfWork.OnCompleted(() =>
        {
            var saved = cart.Order;
            return !saved.IsFinalized && !saved.IsFinalizing && HasCartChanged(cart.PreviousOrder, saved)
                ? tracker.TrackAsync(saved, isPurchase: false, cancellationToken)
                : Task.CompletedTask;
        });
    }

    private static bool HasCartChanged(OrderReadOnly? previous, OrderReadOnly saved)
    {
        if (previous == null || previous.OrderLines.Count == 0)
        {
            return saved.OrderLines.Count > 0;
        }

        return previous.CurrencyId != saved.CurrencyId
            || previous.SubtotalPrice.Value.WithoutTax != saved.SubtotalPrice.Value.WithoutTax
            || !previous.OrderLines.Select(CompareLine).SequenceEqual(saved.OrderLines.Select(CompareLine));

        static (string Product, string? Variant, decimal Quantity, decimal Total) CompareLine(OrderLineReadOnly line) =>
            (line.ProductReference, line.ProductVariantReference, line.Quantity, line.TotalPrice.Value.WithoutTax);
    }

    private sealed class PendingCart(CommerceOrder order, OrderReadOnly? previousOrder)
    {
        public CommerceOrder Order { get; set; } = order;
        public OrderReadOnly? PreviousOrder { get; } = previousOrder;
    }
}

internal sealed class RelewiseOrderTracking(RelewiseCommerceTracker tracker)
    : NotificationEventHandlerBase<OrderFinalizedNotification>
{
    public override Task HandleAsync(OrderFinalizedNotification notification, CancellationToken cancellationToken) =>
        tracker.TrackAsync(notification.Order, isPurchase: true, cancellationToken);
}

internal sealed class RelewiseCommerceTracker(
    ITracker tracker,
    IUmbracoCommerceApi commerceApi,
    RelewiseOrderLineIds orderLineIds,
    ILogger<RelewiseCommerceTracker> logger)
{
    internal const string VisitorProperty = "relewiseVisitorId";

    public async Task TrackAsync(OrderReadOnly order, bool isPurchase, CancellationToken cancellationToken)
    {
        try
        {
            var user = GetVisitorId(order) is { } id ? User.ByTemporaryId(id) : User.Anonymous();
            var currency = await commerceApi.GetCurrencyAsync(order.CurrencyId);
            var subtotal = new Money(currency.Code, order.SubtotalPrice.Value.WithoutTax);
            var lines = order.OrderLines.Select(line => new LineItem(
                orderLineIds.Resolve(line), (float)line.Quantity, line.TotalPrice.Value.WithoutTax)).ToList();

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(2));
            if (isPurchase)
            {
                await tracker.TrackAsync(new RelewiseOrder(user, subtotal, order.OrderNumber, lines), timeout.Token);
            }
            else
            {
                await tracker.TrackAsync(new Cart(user, subtotal, lines), timeout.Token);
            }
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Could not track {EventType} {OrderId} in Relewise",
                isPurchase ? "order" : "cart", order.Id);
        }
    }

    internal static string? GetVisitorId(OrderReadOnly order) =>
        order.Properties.TryGetValue(VisitorProperty, out var property) ? property.Value : null;
}
