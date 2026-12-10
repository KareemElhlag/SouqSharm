using System.Reflection;
using SouqSharm.Commerce.Application.Carts;
using SouqSharm.Commerce.Application.Checkout;
using SouqSharm.Commerce.Application.Orders;
using SouqSharm.Commerce.Domain.Carts;
using SouqSharm.Commerce.Domain.Errors;
using SouqSharm.Commerce.Domain.Notifications;
using SouqSharm.Commerce.Domain.Orders;
using SouqSharm.Identity.Contracts;
using SouqSharm.Listings.Contracts;
using SouqSharm.SharedKernel.Errors;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Commerce.UnitTests;

public sealed class CartTests
{
    private static Money Egp(decimal amount) => Money.Create(amount, Currency.EGP).Value;

    [Fact]
    public void SameItem_AddsUp_DifferentExtras_MakeANewLine()
    {
        var cart = Cart.Open(Guid.NewGuid());
        var product = Guid.NewGuid();
        var extra = Guid.NewGuid();

        var first = cart.Add(product, null, [], Guid.NewGuid(), Egp(10), 1, World.Start).Value;
        var same = cart.Add(product, null, [], Guid.NewGuid(), Egp(10), 2, World.Start).Value;
        var withExtra = cart.Add(product, null, [extra], Guid.NewGuid(), Egp(12), 1, World.Start).Value;

        Assert.Equal(first, same);
        Assert.NotEqual(first, withExtra);
        Assert.Equal(3, cart.QuantityOf(product, null, []));
    }

    [Fact]
    public void Quantity_IsLimited()
    {
        var cart = Cart.Open(Guid.NewGuid());

        Assert.Equal(CommerceErrorCodes.Cart.QuantityInvalid, cart.Add(Guid.NewGuid(), null, [], Guid.NewGuid(), Egp(1), 0, World.Start).Error.Code);
        Assert.Equal(CommerceErrorCodes.Cart.QuantityInvalid, cart.Add(Guid.NewGuid(), null, [], Guid.NewGuid(), Egp(1), Cart.MaxQuantity + 1, World.Start).Error.Code);
        Assert.Equal(CommerceErrorCodes.Cart.LineNotFound, cart.Remove(Guid.NewGuid()).Error.Code);
    }

    [Fact]
    public async Task AddToCart_RefusesWhatCannotBeBought()
    {
        var world = new World();
        var customer = world.Customer();
        var store = world.Store();
        var product = world.Product(store, 50, stock: 2);

        var ok = await world.AddToCart().HandleAsync(new AddToCartCommand(customer, product, null, null, 2), CancellationToken.None);
        var tooMany = await world.AddToCart().HandleAsync(new AddToCartCommand(customer, product, null, null, 1), CancellationToken.None);
        var merchant = await world.AddToCart().HandleAsync(new AddToCartCommand(world.Customer(AccountKind.Merchant), product, null, null, 1), CancellationToken.None);

        Assert.True(ok.IsSuccess);
        Assert.Equal(CommerceErrorCodes.Cart.NotAvailable, tooMany.Error.Code);
        Assert.Equal(CommerceErrorCodes.Customer.NotCustomer, merchant.Error.Code);
    }
}

public sealed class OrderRequestTests
{
    private static OrderRequest Order()
    {
        var egp = Currency.EGP;
        var line = OrderLine.Create(Guid.NewGuid(), null, LocalizedText.Create(LanguageCode.Arabic, "x").Value, null,
            Money.Create(100, egp).Value, Money.Create(10, egp).Value,
            [new OrderLineExtra(Guid.NewGuid(), LocalizedText.Create(LanguageCode.Arabic, "هدية").Value, Money.Create(5, egp).Value)], 2, World.Start);
        return OrderRequest.Place("SO-1", Guid.NewGuid(), "k", Guid.NewGuid(), "Ahmed", "ar", Guid.NewGuid(), "SS-1", null, egp, [line], World.Start).Value;
    }

    [Fact]
    public void Totals_AreCopied_WithDiscountAndExtras()
    {
        var order = Order();

        Assert.Equal((210m, 20m, 190m), (order.Subtotal.Amount, order.Discount.Amount, order.Total.Amount));
        Assert.Equal(OrderStatus.Requested, order.Status);
        Assert.Single(order.StatusLog);
    }

    [Fact]
    public void Statuses_OnlyMoveForward_StepsMayBeSkipped()
    {
        var order = Order();
        var staff = Guid.NewGuid();

        Assert.True(order.MoveTo(OrderStatus.Paid, "paid by transfer", staff, World.Start).IsSuccess);
        Assert.Equal(CommerceErrorCodes.Order.InvalidTransition, order.MoveTo(OrderStatus.Contacted, null, staff, World.Start).Error.Code);
        Assert.True(order.MoveTo(OrderStatus.Shipped, null, staff, World.Start).IsSuccess);
        Assert.Equal(CommerceErrorCodes.Order.InvalidTransition, order.Cancel("too late", staff, World.Start).Error.Code);
        Assert.True(order.MoveTo(OrderStatus.Delivered, null, staff, World.Start).IsSuccess);
        Assert.Equal(CommerceErrorCodes.Order.InvalidTransition, order.MoveTo(OrderStatus.Delivered, null, staff, World.Start).Error.Code);
        Assert.Equal(4, order.StatusLog.Count);
    }

    [Fact]
    public void Cancel_NeedsAReason_AndMarksTheStockToGiveBack()
    {
        var order = Order();

        Assert.Equal(CommerceErrorCodes.Order.ReasonRequired, order.Cancel(" ", Guid.NewGuid(), World.Start).Error.Code);
        Assert.True(order.Cancel("customer changed mind", Guid.NewGuid(), World.Start).IsSuccess);
        Assert.False(order.StockReleased);
    }

}

public sealed class CheckoutTests
{
    private readonly World _world = new();

    private (Guid Customer, Guid StoreA, Guid StoreB) CartWithTwoStores()
    {
        var customer = _world.Customer();
        var a = _world.Store();
        var b = _world.Store("USD");
        var cart = Cart.Open(customer);
        var p1 = _world.Product(a, 100);
        var p2 = _world.Product(b, 20);
        cart.Add(p1, null, [], a, Money.Create(100, Currency.EGP).Value, 2, World.Start);
        cart.Add(p2, null, [], b, Money.Create(20, Currency.USD).Value, 1, World.Start);
        _world.Carts.Add(cart);
        return (customer, a, b);
    }

    [Fact]
    public async Task Checkout_MakesOneRequestPerStore_TakesStock_EmptiesTheCart_AndLinksWhatsApp()
    {
        var (customer, a, b) = CartWithTwoStores();

        var result = await _world.Checkout().HandleAsync(new CheckoutCommand(customer, "key-1", null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Orders.Count);
        Assert.Contains(result.Value.Orders, o => o.StoreId == a && o.Total == 200m && o.Currency == "EGP");
        Assert.Contains(result.Value.Orders, o => o.StoreId == b && o.Total == 20m && o.Currency == "USD");
        Assert.Empty(_world.Carts[0].Lines);
        Assert.Equal(2, _world.StockCalls.Count(c => c.StartsWith("reserve", StringComparison.Ordinal)));
        Assert.StartsWith("https://wa.me/201000000000?text=", result.Value.WhatsAppUrl, StringComparison.Ordinal);
        Assert.Contains(Uri.EscapeDataString("SO-100001"), result.Value.WhatsAppUrl, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Cart_TotalsEachStoreInItsOwnCurrency_WithoutAnEstimate()
    {
        var (customer, a, b) = CartWithTwoStores();

        var cart = await _world.GetCart().HandleAsync(new GetCartQuery(customer), CancellationToken.None);

        Assert.True(cart.IsSuccess);
        Assert.Contains(new CartStoreTotal(a, 200m, "EGP"), cart.Value.Stores);
        Assert.Contains(new CartStoreTotal(b, 20m, "USD"), cart.Value.Stores);
    }

    [Fact]
    public async Task SameKey_ReturnsTheSameRequests()
    {
        var (customer, _, _) = CartWithTwoStores();

        var first = await _world.Checkout().HandleAsync(new CheckoutCommand(customer, "key-1", null), CancellationToken.None);
        var again = await _world.Checkout().HandleAsync(new CheckoutCommand(customer, "key-1", null), CancellationToken.None);

        Assert.Equal(first.Value.CheckoutId, again.Value.CheckoutId);
        Assert.Equal(2, _world.Orders.Count);
    }

    [Fact]
    public async Task PriceChanged_StopsTheCheckout_AndShowsTheNewPrice()
    {
        var (customer, _, _) = CartWithTwoStores();
        var line = _world.Carts[0].Lines[0];
        var product = _world.Products[line.ProductId];
        _world.Products[line.ProductId] = (product.Store, Money.Create(120, Currency.EGP).Value, product.Stock, product.Block);

        var result = await _world.Checkout().HandleAsync(new CheckoutCommand(customer, "key-1", null), CancellationToken.None);

        Assert.Equal(CommerceErrorCodes.Checkout.CartChanged, result.Error.Code);
        Assert.Equal(120m, _world.Carts[0].Lines[0].UnitPriceSeen.Amount);
        Assert.Empty(_world.Orders);
        Assert.Empty(_world.StockCalls);
    }

    [Fact]
    public async Task StockFailsForTheSecondStore_GivesBackTheFirst()
    {
        var (customer, _, _) = CartWithTwoStores();
        _world.ReserveFailsFor = new Error("LST.Stock.Insufficient");

        var result = await _world.Checkout().HandleAsync(new CheckoutCommand(customer, "key-1", null), CancellationToken.None);

        Assert.Equal("LST.Stock.Insufficient", result.Error.Code);
        Assert.Equal(1, _world.StockCalls.Count(c => c.StartsWith("release", StringComparison.Ordinal)));
        Assert.Empty(_world.Orders);
        Assert.Equal(2, _world.Carts[0].Lines.Count);
    }

    [Fact]
    public async Task Checkout_NeedsAKey_AndACustomer()
    {
        var (customer, _, _) = CartWithTwoStores();

        var noKey = await _world.Checkout().HandleAsync(new CheckoutCommand(customer, " ", null), CancellationToken.None);
        var suspended = await _world.Checkout().HandleAsync(new CheckoutCommand(_world.Customer(state: AccountState.Suspended), "k", null), CancellationToken.None);

        Assert.Equal(CommerceErrorCodes.Checkout.KeyRequired, noKey.Error.Code);
        Assert.Equal(CommerceErrorCodes.Customer.Inactive, suspended.Error.Code);
    }

    [Fact]
    public async Task CancelByTheTeam_AndExpiry_GiveTheStockBack()
    {
        var (customer, _, _) = CartWithTwoStores();
        var placed = await _world.Checkout().HandleAsync(new CheckoutCommand(customer, "key-1", null), CancellationToken.None);
        var change = _world.ChangeStatus();

        var cancelled = await change.HandleAsync(new ChangeOrderStatusCommand(placed.Value.Orders[0].Id, "cancelled", "no answer", Guid.NewGuid()), CancellationToken.None);
        _world.UtcNow = World.Start.AddHours(49);
        var expired = await _world.Expire().HandleAsync(new ExpireStaleOrdersCommand(), CancellationToken.None);

        Assert.True(cancelled.IsSuccess);
        Assert.Equal(1, expired.Value);
        Assert.All(_world.Orders, o => Assert.Equal((OrderStatus.Cancelled, true), (o.Status, o.StockReleased)));
        Assert.Equal(2, _world.StockCalls.Count(c => c.StartsWith("release", StringComparison.Ordinal)));
        Assert.Null(_world.Orders.Single(o => o.StatusLog[^1].ActorId is null).StatusLog[^1].ActorId);
    }

    [Fact]
    public void ErrorCatalog_MatchesTheCodes()
    {
        var catalog = ErrorCatalog.FromJson(Directory
            .GetFiles(AppContext.BaseDirectory, "*.errors.json", SearchOption.AllDirectories)
            .Select(path => new ErrorCatalogSource(Path.GetFileName(path), File.ReadAllText(path))));
        var inCode = typeof(CommerceErrorCodes).GetNestedTypes()
            .SelectMany(t => t.GetFields(BindingFlags.Public | BindingFlags.Static))
            .Select(f => (string)f.GetRawConstantValue()!)
            .ToHashSet(StringComparer.Ordinal);
        var inCatalog = catalog.All.Where(d => d.Module == "Commerce").Select(d => d.Code).ToHashSet(StringComparer.Ordinal);

        Assert.Empty(inCode.Except(inCatalog));
        Assert.Empty(inCatalog.Except(inCode));
        _ = PurchaseBlock.NotFound;
    }

    [Fact]
    public async Task Checkout_NotifiesEachStoreOwner_AndAStatusChange_NotifiesTheCustomer()
    {
        var (customer, a, b) = CartWithTwoStores();

        var placed = await _world.Checkout().HandleAsync(new CheckoutCommand(customer, "key-1", null), CancellationToken.None);
        await _world.DeliverNoticesAsync();
        var requested = _world.Sent.Where(n => n.TemplateKey == CommerceNotifications.OrderRequested).ToList();
        var again = await _world.Checkout().HandleAsync(new CheckoutCommand(customer, "key-1", null), CancellationToken.None);
        await _world.DeliverNoticesAsync();
        var order = placed.Value.Orders[0];
        var moved = await _world.ChangeStatus().HandleAsync(new ChangeOrderStatusCommand(order.Id, "contacted", null, Guid.NewGuid()), CancellationToken.None);
        await _world.DeliverNoticesAsync();

        Assert.True(again.IsSuccess);
        Assert.Equal(2, _world.Sent.Count(n => n.TemplateKey == CommerceNotifications.OrderRequested));
        Assert.Equal(
            new[] { _world.Stores[a].OwnerUserId, _world.Stores[b].OwnerUserId }.Order(),
            requested.Select(n => (Guid?)n.RecipientUserId).Order());
        Assert.True(moved.IsSuccess);
        var changed = Assert.Single(_world.Sent, n => n.TemplateKey == CommerceNotifications.OrderStatusChanged);
        Assert.Equal((customer, order.Number, "Contacted"), (changed.RecipientUserId, changed.Parameters["number"], changed.Parameters["status"]));
    }

    [Fact]
    public async Task StatusChanged_Redelivered_NotifiesTheCustomerOnce_AndTheCommandSendsNothingItself()
    {
        var (customer, _, _) = CartWithTwoStores();
        var placed = await _world.Checkout().HandleAsync(new CheckoutCommand(customer, "key-1", null), CancellationToken.None);
        await _world.DeliverNoticesAsync();
        _world.Sent.Clear();

        var moved = await _world.ChangeStatus()
            .HandleAsync(new ChangeOrderStatusCommand(placed.Value.Orders[0].Id, "contacted", null, Guid.NewGuid()), CancellationToken.None);
        Assert.True(moved.IsSuccess);
        Assert.Empty(_world.Sent);

        var order = _world.Orders.Single(o => o.Id.Value == placed.Value.Orders[0].Id);
        var domainEvent = Assert.Single(order.DomainEvents.OfType<OrderStatusChanged>());
        var handler = new OrderStatusChangedNotificationHandler(_world, _world);
        await handler.HandleAsync(domainEvent, CancellationToken.None);
        await handler.HandleAsync(domainEvent, CancellationToken.None);

        var notice = Assert.Single(_world.Sent);
        Assert.Equal(
            (customer, CommerceNotifications.OrderStatusChanged, "Contacted"),
            (notice.RecipientUserId, notice.TemplateKey, notice.Parameters["status"]));
    }

    [Fact]
    public async Task Hold_KeepsTheStock_ExpiryIgnoresIt_ReleaseGoesBackToThePreviousStatus()
    {
        var (customer, _, _) = CartWithTwoStores();
        var placed = await _world.Checkout().HandleAsync(new CheckoutCommand(customer, "key-1", null), CancellationToken.None);
        await _world.ChangeStatus().HandleAsync(new ChangeOrderStatusCommand(placed.Value.Orders[0].Id, "paid", null, Guid.NewGuid()), CancellationToken.None);
        var holds = new OrderHolds(_world, _world, _world, []);
        var actor = Guid.NewGuid();

        var held = await holds.HoldAsync(HoldTarget.Customer(customer), "Fraud reports", actor, CancellationToken.None);

        Assert.Equal(2, held);
        Assert.All(_world.Orders, o => Assert.Equal(OrderStatus.OnHold, o.Status));
        Assert.DoesNotContain(_world.StockCalls, c => c.StartsWith("release", StringComparison.Ordinal));
        Assert.Equal(("Fraud reports", actor), (_world.Orders[0].StatusLog[^1].Note, _world.Orders[0].StatusLog[^1].ActorId));
        Assert.True((await _world.ChangeStatus().HandleAsync(new ChangeOrderStatusCommand(_world.Orders[0].Id.Value, "shipped", null, actor), CancellationToken.None)).IsFailure);

        _world.UtcNow = World.Start.AddHours(100);
        Assert.Equal(0, (await _world.Expire().HandleAsync(new ExpireStaleOrdersCommand(), CancellationToken.None)).Value);

        var released = await holds.ReleaseAsync(HoldTarget.Customer(customer), actor, CancellationToken.None);
        await _world.DeliverNoticesAsync();

        Assert.Equal(2, released);
        Assert.Contains(_world.Orders, o => o.Status == OrderStatus.Paid);
        Assert.Contains(_world.Orders, o => o.Status == OrderStatus.Requested && o.RequestedSinceUtc == World.Start.AddHours(100));
        Assert.Equal(2, _world.Sent.Count(n => n.TemplateKey == CommerceNotifications.OrderResumed));
    }

    [Fact]
    public async Task Hold_SkipsShippedRequests_AndCountOpen_IncludesThem()
    {
        var (customer, _, _) = CartWithTwoStores();
        var placed = await _world.Checkout().HandleAsync(new CheckoutCommand(customer, "key-1", null), CancellationToken.None);
        await _world.ChangeStatus().HandleAsync(new ChangeOrderStatusCommand(placed.Value.Orders[0].Id, "shipped", null, Guid.NewGuid()), CancellationToken.None);
        var holds = new OrderHolds(_world, _world, _world, []);

        Assert.Equal(1, await holds.HoldAsync(HoldTarget.Customer(customer), "Fraud reports", Guid.NewGuid(), CancellationToken.None));
        Assert.Equal(2, await holds.CountOpenAsync(HoldTarget.Customer(customer), CancellationToken.None));
    }

    [Fact]
    public async Task HeldForTwoReasons_TheFirstRestoreLeavesIt_TheSecondReleasesIt_ToThePreviousStatus()
    {
        var (customer, _, _) = CartWithTwoStores();
        var placed = await _world.Checkout().HandleAsync(new CheckoutCommand(customer, "key-1", null), CancellationToken.None);
        await _world.ChangeStatus().HandleAsync(new ChangeOrderStatusCommand(placed.Value.Orders[0].Id, "paid", null, Guid.NewGuid()), CancellationToken.None);
        var paid = _world.Orders.Single(o => o.Id.Value == placed.Value.Orders[0].Id);
        var other = _world.Orders.Single(o => o.Id != paid.Id);
        var stores = new FakeHoldBlocker(HoldSubject.Store);
        var customers = new FakeHoldBlocker(HoldSubject.Customer);
        var holds = new OrderHolds(_world, _world, _world, [stores, customers]);
        var actor = Guid.NewGuid();

        // The store is suspended first, then the buyer: the store's order is not held a second time.
        stores.Suspended.Add(paid.StoreId);
        Assert.Equal(1, await holds.HoldAsync(HoldTarget.Store(paid.StoreId), "store fraud", actor, CancellationToken.None));
        customers.Suspended.Add(customer);
        Assert.Equal(1, await holds.HoldAsync(HoldTarget.Customer(customer), "buyer fraud", actor, CancellationToken.None));
        Assert.Single(paid.StatusLog, l => l.To == OrderStatus.OnHold);

        // The buyer comes back: only the order whose store is not suspended goes back.
        customers.Suspended.Remove(customer);
        Assert.Equal(1, await holds.ReleaseAsync(HoldTarget.Customer(customer), actor, CancellationToken.None));
        Assert.Equal((OrderStatus.OnHold, OrderStatus.Requested), (paid.Status, other.Status));

        // The store comes back: its order returns to Paid, the status it had before the first hold.
        stores.Suspended.Remove(paid.StoreId);
        Assert.Equal(1, await holds.ReleaseAsync(HoldTarget.Store(paid.StoreId), actor, CancellationToken.None));
        Assert.Equal(OrderStatus.Paid, paid.Status);
    }

    [Fact]
    public async Task ReleaseForAStore_KeepsTheRequestsOfASuspendedBuyerOnHold()
    {
        var (customer, _, _) = CartWithTwoStores();
        await _world.Checkout().HandleAsync(new CheckoutCommand(customer, "key-1", null), CancellationToken.None);
        var order = _world.Orders[0];
        var customers = new FakeHoldBlocker(HoldSubject.Customer);
        var holds = new OrderHolds(_world, _world, _world, [customers]);

        await holds.HoldAsync(HoldTarget.Store(order.StoreId), "store fraud", Guid.NewGuid(), CancellationToken.None);
        customers.Suspended.Add(customer);

        Assert.Equal(0, await holds.ReleaseAsync(HoldTarget.Store(order.StoreId), Guid.NewGuid(), CancellationToken.None));
        await _world.DeliverNoticesAsync();
        Assert.Equal(OrderStatus.OnHold, order.Status);
        Assert.DoesNotContain(_world.Sent, n => n.TemplateKey == CommerceNotifications.OrderResumed);
    }

    [Fact]
    public async Task HoldAgain_AfterAnUndoneSuspend_DoesNotHoldTwice_NorLoseThePreviousStatus()
    {
        var (customer, _, _) = CartWithTwoStores();
        var placed = await _world.Checkout().HandleAsync(new CheckoutCommand(customer, "key-1", null), CancellationToken.None);
        await _world.ChangeStatus().HandleAsync(new ChangeOrderStatusCommand(placed.Value.Orders[0].Id, "paid", null, Guid.NewGuid()), CancellationToken.None);
        var paid = _world.Orders.Single(o => o.Id.Value == placed.Value.Orders[0].Id);
        var holds = new OrderHolds(_world, _world, _world, []);

        // A retried suspend-with-owner calls HoldAsync again for the same store.
        Assert.Equal(1, await holds.HoldAsync(HoldTarget.Store(paid.StoreId), "fraud", Guid.NewGuid(), CancellationToken.None));
        Assert.Equal(0, await holds.HoldAsync(HoldTarget.Store(paid.StoreId), "fraud", Guid.NewGuid(), CancellationToken.None));

        Assert.Single(paid.StatusLog, l => l.To == OrderStatus.OnHold);
        Assert.Equal(1, await holds.ReleaseAsync(HoldTarget.Store(paid.StoreId), Guid.NewGuid(), CancellationToken.None));
        Assert.Equal(OrderStatus.Paid, paid.Status);
    }

    [Fact]
    public async Task ReleaseForAStore_Twice_ReleasesOnce_RestartsThe48Hours_AndNotifiesOnce()
    {
        var (customer, _, _) = CartWithTwoStores();
        await _world.Checkout().HandleAsync(new CheckoutCommand(customer, "key-1", null), CancellationToken.None);
        var order = _world.Orders[0];
        var holds = new OrderHolds(_world, _world, _world, [new FakeHoldBlocker(HoldSubject.Customer)]);
        await holds.HoldAsync(HoldTarget.Store(order.StoreId), "store fraud", Guid.NewGuid(), CancellationToken.None);

        // The plain store restore (D67) releases the same way as restore-with-owner; a second call finds nothing.
        _world.UtcNow = World.Start.AddHours(100);
        Assert.Equal(1, await holds.ReleaseAsync(HoldTarget.Store(order.StoreId), Guid.NewGuid(), CancellationToken.None));
        Assert.Equal(0, await holds.ReleaseAsync(HoldTarget.Store(order.StoreId), Guid.NewGuid(), CancellationToken.None));
        await _world.DeliverNoticesAsync();

        Assert.Equal((OrderStatus.Requested, World.Start.AddHours(100)), (order.Status, order.RequestedSinceUtc));
        Assert.Single(_world.Sent, n => n.TemplateKey == CommerceNotifications.OrderResumed && n.RecipientUserId == customer);
    }
}
