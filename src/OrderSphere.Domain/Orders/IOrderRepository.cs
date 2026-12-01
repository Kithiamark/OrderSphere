namespace OrderSphere.Domain.Orders;

/// <summary>
/// Repository abstraction for the Order aggregate root.
/// Defined in the Domain layer so that use cases depend on an abstraction,
/// not on concrete data access libraries (EF Core, Dapper, Mongo).
/// </summary>
public interface IOrderRepository
{
    Task<Order?> GetByIdAsync(OrderId id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Order>> GetByCustomerIdAsync(Shared.CustomerId customerId, CancellationToken cancellationToken = default);
    Task AddAsync(Order order, CancellationToken cancellationToken = default);
    void Update(Order order);
    void Remove(Order order);
}
