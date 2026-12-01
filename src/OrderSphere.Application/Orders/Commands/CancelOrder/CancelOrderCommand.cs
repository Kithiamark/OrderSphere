using OrderSphere.Application.Common.Messaging;

namespace OrderSphere.Application.Orders.Commands.CancelOrder;

/// <summary>
/// The Sticky Note: holds the OrderId to cancel and the reason why.
/// Implements ICommand because it modifies system state.
/// </summary>
public sealed record CancelOrderCommand(Guid OrderId, string Reason) : ICommand;