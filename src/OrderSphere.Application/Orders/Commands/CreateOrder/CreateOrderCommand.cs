using OrderSphere.Application.Common.Messaging;

namespace OrderSphere.Application.Orders.Commands.CreateOrder;

/// <summary>
/// Command to create a new Order in Draft status.
/// Returns the generated OrderId.
/// </summary>
public sealed record CreateOrderCommand(Guid CustomerId, string Currency = "USD") : ICommand<Guid>;
