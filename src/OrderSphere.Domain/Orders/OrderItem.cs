using OrderSphere.Domain.Common;
using OrderSphere.Domain.Shared;

namespace OrderSphere.Domain.Orders;

/// <summary>
/// Represents an individual line item inside an Order aggregate.
/// As a child entity in DDD, it is encapsulated and managed exclusively by Order.
/// </summary>
public sealed class OrderItem : Entity<OrderItemId>
{
    public OrderId OrderId { get; private set; }
    public Sku Sku { get; private set; }
    public Money UnitPrice { get; private set; }
    public int Quantity { get; private set; }
    public Money LineTotal => UnitPrice * Quantity;

    public static readonly Error InvalidQuantity =
        Error.Validation("OrderItem.InvalidQuantity", "Quantity must be greater than zero.");

    internal static Result<OrderItem> Create(OrderId orderId, Sku sku, Money unitPrice, int quantity)
    {
        if (quantity <= 0)
            return InvalidQuantity;

        return new OrderItem(OrderItemId.New(), orderId, sku, unitPrice, quantity);
    }

    private OrderItem(OrderItemId id, OrderId orderId, Sku sku, Money unitPrice, int quantity)
        : base(id)
    {
        OrderId = orderId;
        Sku = sku;
        UnitPrice = unitPrice;
        Quantity = quantity;
    }

    // Required by EF Core
    private OrderItem() : base() { }

    internal void UpdateQuantity(int additionalQuantity)
    {
        Quantity += additionalQuantity;
    }
}
