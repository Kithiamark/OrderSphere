using OrderSphere.Domain.Common;
using OrderSphere.Domain.Shared;

namespace OrderSphere.Domain.Orders.Events;

public sealed record OrderCreatedDomainEvent(
    Guid EventId,
    DateTime OccurredOnUtc,
    OrderId OrderId,
    CustomerId CustomerId
) : IDomainEvent
{
    public static OrderCreatedDomainEvent Create(OrderId orderId, CustomerId customerId) =>
        new(Guid.NewGuid(), DateTime.UtcNow, orderId, customerId);
}
