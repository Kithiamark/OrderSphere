using OrderSphere.Application.Common.Data;
using OrderSphere.Application.Common.Messaging;
using OrderSphere.Application.Common.Security;
using OrderSphere.Domain.Common;
using OrderSphere.Domain.Orders;

namespace OrderSphere.Application.Orders.Commands.CancelOrder;

/// <summary>
/// The Worker: retrieves the order from the repository, verifies ownership/role authorization,
/// asks the order to cancel itself, and persists the changes.
/// </summary>
public sealed class CancelOrderCommandHandler : ICommandHandler<CancelOrderCommand>
{
    private readonly IOrderRepository _orderRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;

    public CancelOrderCommandHandler(
        IOrderRepository orderRepository,
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser)
    {
        _orderRepository = orderRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result> Handle(CancelOrderCommand request, CancellationToken cancellationToken)
    {
        // 1. Look up the order in the repository
        var order = await _orderRepository.GetByIdAsync(new OrderId(request.OrderId), cancellationToken);

        if (order is null)
        {
            return OrderErrors.NotFound;
        }

        // 2. Ownership Authorization (Prevents IDOR: Customer B cannot cancel Customer A's order)
        if (!_currentUser.IsAdmin && _currentUser.CustomerId != order.CustomerId.Value)
        {
            return OrderErrors.Forbidden;
        }

        // 3. Execute domain logic
        var cancelResult = order.Cancel(request.Reason);
        if (cancelResult.IsFailure)
        {
            return cancelResult;
        }

        // 4. Persist changes
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
