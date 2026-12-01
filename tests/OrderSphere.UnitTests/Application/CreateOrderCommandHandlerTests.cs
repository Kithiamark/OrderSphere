using FluentAssertions;
using OrderSphere.Application.Orders.Commands.CreateOrder;
using OrderSphere.Domain.Orders;
using OrderSphere.UnitTests.Fakes;

namespace OrderSphere.UnitTests.Application;

public class CreateOrderCommandHandlerTests
{
    private readonly FakeOrderRepository _orderRepository = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly CreateOrderCommandHandler _handler;

    public CreateOrderCommandHandlerTests()
    {
        _handler = new CreateOrderCommandHandler(_orderRepository, _unitOfWork);
    }

    [Fact]
    public async Task Handle_WithValidCommand_CreatesAndPersistsOrder()
    {
        // Arrange
        var customerId = Guid.NewGuid();
        var command = new CreateOrderCommand(customerId, "USD");

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeEmpty();

        var createdOrder = await _orderRepository.GetByIdAsync(new OrderId(result.Value));
        createdOrder.Should().NotBeNull();
        createdOrder!.CustomerId.Value.Should().Be(customerId);
        createdOrder.Currency.Should().Be("USD");
        createdOrder.Status.Should().Be(OrderStatus.Draft);

        _unitOfWork.SaveChangesCount.Should().Be(1);
    }
}
