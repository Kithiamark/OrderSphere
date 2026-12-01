using OrderSphere.Domain.Common;
using OrderSphere.Domain.Shared;

namespace OrderSphere.Domain.Orders.Events;

public sealed record OrderSubmittedDomainEvent(
    Guid EventId,
    DateTime OccurredOnUtc,
    OrderId OrderId,
    Money TotalAmount
) : IDomainEvent
{
    public static OrderSubmittedDomainEvent Create(OrderId orderId, Money totalAmount) =>
        new(Guid.NewGuid(), DateTime.UtcNow, orderId, totalAmount);
}
