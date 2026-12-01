namespace OrderSphere.Domain.Orders;

/// <summary>
/// Represents the distinct lifecycle states of an Order.
/// State transitions are strictly controlled through aggregate root methods.
/// </summary>
public enum OrderStatus
{
    Draft = 1,
    Submitted = 2,
    Paid = 3,
    Shipped = 4,
    Cancelled = 5
}
