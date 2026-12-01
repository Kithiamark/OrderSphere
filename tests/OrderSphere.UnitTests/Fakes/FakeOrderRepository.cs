using OrderSphere.Domain.Orders;
using OrderSphere.Domain.Shared;

namespace OrderSphere.UnitTests.Fakes;

public class FakeOrderRepository : IOrderRepository
{
    public readonly Dictionary<OrderId, Order> Orders = new();

    public Task<Order?> GetByIdAsync(OrderId id, CancellationToken cancellationToken = default)
    {
        Orders.TryGetValue(id, out var order);
        return Task.FromResult(order);
    }

    public Task<IReadOnlyList<Order>> GetByCustomerIdAsync(CustomerId customerId, CancellationToken cancellationToken = default)
    {
        var list = Orders.Values.Where(o => o.CustomerId == customerId).ToList();
        return Task.FromResult<IReadOnlyList<Order>>(list);
    }

    public Task AddAsync(Order order, CancellationToken cancellationToken = default)
    {
        Orders[order.Id] = order;
        return Task.CompletedTask;
    }

    public void Update(Order order)
    {
        Orders[order.Id] = order;
    }

    public void Remove(Order order)
    {
        Orders.Remove(order.Id);
    }
}
