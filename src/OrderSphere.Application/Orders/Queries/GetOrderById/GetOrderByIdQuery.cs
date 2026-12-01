using OrderSphere.Application.Common.Messaging;
using OrderSphere.Application.Orders.DTOs;

namespace OrderSphere.Application.Orders.Queries.GetOrderById;

/// <summary>
/// Query to retrieve an Order and its line items by ID.
/// </summary>
public sealed record GetOrderByIdQuery(Guid OrderId) : IQuery<OrderResponse>;
