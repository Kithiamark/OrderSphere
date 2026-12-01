using OrderSphere.Domain.Common;
using OrderSphere.Domain.Orders.Events;
using OrderSphere.Domain.Shared;

namespace OrderSphere.Domain.Orders;

/// <summary>
/// The Order Aggregate Root.
/// Enforces all business invariants regarding line items, status progression, and calculations.
/// External callers cannot directly manipulate the items collection.
/// </summary>
public sealed class Order : AggregateRoot<OrderId>
{
    private readonly List<OrderItem> _items = [];

    public CustomerId CustomerId { get; private set; }
    public OrderStatus Status { get; private set; }
    public string Currency { get; private set; } = "USD";
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? UpdatedAtUtc { get; private set; }
    public string? CancellationReason { get; private set; }

    public IReadOnlyCollection<OrderItem> Items => _items.AsReadOnly();

    public Money TotalPrice
    {
        get
        {
            if (_items.Count == 0)
                return Money.Zero(Currency);

            var total = _items[0].LineTotal;
            for (var i = 1; i < _items.Count; i++)
            {
                total += _items[i].LineTotal;
            }
            return total;
        }
    }

    public static Result<Order> Create(CustomerId customerId, string currency = "USD")
    {
        if (string.IsNullOrWhiteSpace(currency) || currency.Trim().Length != 3)
            return Money.InvalidCurrency;

        var order = new Order(OrderId.New(), customerId, currency.Trim().ToUpperInvariant());
        order.RaiseDomainEvent(OrderCreatedDomainEvent.Create(order.Id, customerId));
        return order;
    }

    private Order(OrderId id, CustomerId customerId, string currency)
        : base(id)
    {
        CustomerId = customerId;
        Currency = currency;
        Status = OrderStatus.Draft;
        CreatedAtUtc = DateTime.UtcNow;
    }

    // Required by EF Core
    private Order() : base() { }

    /// <summary>
    /// Adds an item to the order or increments its quantity if the SKU already exists.
    /// Enforces that items can only be modified while the order is in Draft status.
    /// </summary>
    public Result AddItem(Sku sku, Money unitPrice, int quantity)
    {
        if (Status != OrderStatus.Draft)
            return OrderErrors.CannotModifyNonDraft;

        if (unitPrice.Currency != Currency)
            return OrderErrors.CurrencyMismatch;

        var existingItem = _items.FirstOrDefault(i => i.Sku == sku);
        if (existingItem is not null)
        {
            existingItem.UpdateQuantity(quantity);
        }
        else
        {
            var itemResult = OrderItem.Create(Id, sku, unitPrice, quantity);
            if (itemResult.IsFailure)
                return itemResult.Error;

            _items.Add(itemResult.Value);
        }

        UpdatedAtUtc = DateTime.UtcNow;
        return Result.Success();
    }

    /// <summary>
    /// Removes an item from the order by its unique item ID.
    /// </summary>
    public Result RemoveItem(OrderItemId itemId)
    {
        if (Status != OrderStatus.Draft)
            return OrderErrors.CannotModifyNonDraft;

        var item = _items.FirstOrDefault(i => i.Id == itemId);
        if (item is null)
            return Error.NotFound("Order.ItemNotFound", "The specified order item was not found.");

        _items.Remove(item);
        UpdatedAtUtc = DateTime.UtcNow;
        return Result.Success();
    }

    /// <summary>
    /// Submits the draft order, transitioning it to Submitted and raising OrderSubmittedDomainEvent.
    /// </summary>
    public Result Submit()
    {
        if (Status != OrderStatus.Draft)
            return OrderErrors.CannotModifyNonDraft;

        if (_items.Count == 0)
            return OrderErrors.EmptyOrder;

        Status = OrderStatus.Submitted;
        UpdatedAtUtc = DateTime.UtcNow;

        RaiseDomainEvent(OrderSubmittedDomainEvent.Create(Id, TotalPrice));
        return Result.Success();
    }

    /// <summary>
    /// Marks the submitted order as paid.
    /// </summary>
    public Result MarkAsPaid()
    {
        if (Status != OrderStatus.Submitted)
            return OrderErrors.NotSubmitted;

        Status = OrderStatus.Paid;
        UpdatedAtUtc = DateTime.UtcNow;
        return Result.Success();
    }

    /// <summary>
    /// Marks the paid order as shipped.
    /// </summary>
    public Result MarkAsShipped()
    {
        if (Status != OrderStatus.Paid)
            return OrderErrors.NotPaid;

        Status = OrderStatus.Shipped;
        UpdatedAtUtc = DateTime.UtcNow;
        return Result.Success();
    }

    /// <summary>
    /// Cancels the order if it has not already been shipped.
    /// </summary>
    public Result Cancel(string reason)
    {
        if (Status == OrderStatus.Shipped)
            return OrderErrors.CannotCancelShipped;

        if (Status == OrderStatus.Cancelled)
            return OrderErrors.AlreadyCancelled;

        if (string.IsNullOrWhiteSpace(reason))
            return Error.Validation("Order.CancellationReasonRequired", "A reason must be provided to cancel an order.");

        Status = OrderStatus.Cancelled;
        CancellationReason = reason.Trim();
        UpdatedAtUtc = DateTime.UtcNow;

        RaiseDomainEvent(OrderCancelledDomainEvent.Create(Id, CancellationReason));
        return Result.Success();
    }
}
