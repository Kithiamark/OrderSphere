using OrderSphere.Application.Common.Messaging;
using OrderSphere.Application.Common.Security;
using OrderSphere.Application.Orders.DTOs;
using OrderSphere.Domain.Common;
using OrderSphere.Domain.Orders;

namespace OrderSphere.Application.Orders.Queries.GetOrderById;

public sealed class GetOrderByIdQueryHandler : IQueryHandler<GetOrderByIdQuery, OrderResponse>
{
    private readonly IOrderRepository _orderRepository;
    private readonly ICurrentUser _currentUser;

    public GetOrderByIdQueryHandler(IOrderRepository orderRepository, ICurrentUser currentUser)
    {
        _orderRepository = orderRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<OrderResponse>> Handle(GetOrderByIdQuery request, CancellationToken cancellationToken)
    {
        var order = await _orderRepository.GetByIdAsync(new OrderId(request.OrderId), cancellationToken);

        if (order is null)
        {
            return Result.Failure<OrderResponse>(OrderErrors.NotFound);
        }

        // Ownership Authorization: only the owning customer or an Admin may view this order
        if (!_currentUser.IsAdmin && _currentUser.CustomerId != order.CustomerId.Value)
        {
            return Result.Failure<OrderResponse>(OrderErrors.Forbidden);
        }

        var itemResponses = order.Items
            .Select(i => new OrderItemResponse(
                i.Id.Value,
                i.Sku.Value,
                i.UnitPrice.Amount,
                i.Quantity,
                i.LineTotal.Amount))
            .ToList();

        var response = new OrderResponse(
            order.Id.Value,
            order.CustomerId.Value,
            order.Status.ToString(),
            order.TotalPrice.Amount,
            order.Currency,
            order.CreatedAtUtc,
            order.UpdatedAtUtc,
            order.CancellationReason,
            itemResponses);

        return Result.Success(response);
    }
}
