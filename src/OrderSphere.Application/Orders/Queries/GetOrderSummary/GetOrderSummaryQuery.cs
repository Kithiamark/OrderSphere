using OrderSphere.Application.Common.Messaging;
using OrderSphere.Application.Orders.DTOs;

namespace OrderSphere.Application.Orders.Queries.GetOrderSummary;

/// <summary>
/// CQRS Query to retrieve an aggregated order summary using raw SQL / Stored Procedure.
/// Note: IQuery<T> already wraps the return in Result<T>.
/// </summary>
public sealed record GetOrderSummaryQuery(Guid OrderId) : IQuery<OrderSummaryDto>;
