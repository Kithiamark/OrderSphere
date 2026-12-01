namespace OrderSphere.Domain.Orders;

/// <summary>
/// Strongly-typed identifier for an OrderItem entity within an Order aggregate.
/// </summary>
public readonly record struct OrderItemId(Guid Value)
{
    public static OrderItemId New() => new(Guid.NewGuid());
    public static OrderItemId Empty => new(Guid.Empty);

    public override string ToString() => Value.ToString();
}
