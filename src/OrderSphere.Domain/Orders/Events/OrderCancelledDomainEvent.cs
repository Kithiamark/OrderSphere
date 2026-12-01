using OrderSphere.Domain.Common;

namespace OrderSphere.Domain.Orders.Events;

public sealed record OrderCancelledDomainEvent(
    Guid EventId,
    DateTime OccurredOnUtc,
    OrderId OrderId,
    string Reason
) : IDomainEvent
{
    public static OrderCancelledDomainEvent Create(OrderId orderId, string reason) =>
        new(Guid.NewGuid(), DateTime.UtcNow, orderId, reason);
}
