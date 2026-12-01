namespace OrderSphere.Domain.Common;

/// <summary>
/// Marker interface for events emitted by Domain Aggregate Roots.
/// Represents a historical fact that occurred within the domain.
/// </summary>
public interface IDomainEvent
{
    Guid EventId { get; }
    DateTime OccurredOnUtc { get; }
}
