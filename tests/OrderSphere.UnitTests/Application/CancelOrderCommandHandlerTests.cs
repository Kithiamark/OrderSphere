using FluentAssertions;
using OrderSphere.Application.Orders.Commands.CancelOrder;
using OrderSphere.Domain.Orders;
using OrderSphere.Domain.Shared;
using OrderSphere.UnitTests.Fakes;

namespace OrderSphere.UnitTests.Application;

public class CancelOrderCommandHandlerTests
{
    private readonly FakeOrderRepository _orderRepository = new();
    private readonly FakeUnitOfWork _unitOfWork = new();

    [Fact]
    public async Task Handle_WhenOrderExists_CancelsAndSavesOrder()
    {
        // 1. ARRANGE: Create an order owned by this customer and authenticate as them
        var customerId = CustomerId.New();
        var order = Order.Create(customerId, "USD").Value;
        await _orderRepository.AddAsync(order);

        var currentUser = FakeCurrentUser.AsCustomer(customerId.Value);
        var handler = new CancelOrderCommandHandler(_orderRepository, _unitOfWork, currentUser);
        var note = new CancelOrderCommand(order.Id.Value, "Wrong shoe size");

        // 2. ACT: Hand the note to the Worker
        var result = await handler.Handle(note, CancellationToken.None);

        // 3. ASSERT: Check what happened!
        result.IsSuccess.Should().BeTrue();
        order.Status.Should().Be(OrderStatus.Cancelled);
        order.CancellationReason.Should().Be("Wrong shoe size");
        _unitOfWork.SaveChangesCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_WhenOrderDoesNotExist_ReturnsNotFoundError()
    {
        // 1. ARRANGE: Fake cabinet is empty, we have a random order ID
        var fakeId = Guid.NewGuid();
        var currentUser = FakeCurrentUser.AsCustomer(Guid.NewGuid());
        var handler = new CancelOrderCommandHandler(_orderRepository, _unitOfWork, currentUser);
        var note = new CancelOrderCommand(fakeId, "Wrong shoe size");

        // 2. ACT: Hand the note to the Worker
        var result = await handler.Handle(note, CancellationToken.None);

        // 3. ASSERT: Did he shout "Not found!"?
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(OrderErrors.NotFound);
        _unitOfWork.SaveChangesCount.Should().Be(0); // Make sure nothing was saved!
    }

    [Fact]
    public async Task Handle_WhenOrderAlreadyShipped_ReturnsCannotCancelShippedError()
    {
        // 1. ARRANGE: Create an order that is already on the delivery truck (Shipped)
        var customerId = CustomerId.New();
        var order = Order.Create(customerId, "USD").Value;
        var sku = Sku.Create("SKU-BOOTS-001").Value;
        var price = Money.Create(100m, "USD").Value;

        order.AddItem(sku, price, 1);
        order.Submit();
        order.MarkAsPaid();
        order.MarkAsShipped();

        await _orderRepository.AddAsync(order);

        var currentUser = FakeCurrentUser.AsCustomer(customerId.Value);
        var handler = new CancelOrderCommandHandler(_orderRepository, _unitOfWork, currentUser);
        var note = new CancelOrderCommand(order.Id.Value, "Changed my mind");

        // 2. ACT: Ask Worker to cancel
        var result = await handler.Handle(note, CancellationToken.None);

        // 3. ASSERT: Did the truck rule protect the order?
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(OrderErrors.CannotCancelShipped);
        order.Status.Should().Be(OrderStatus.Shipped); // It remains Shipped!
    }

    [Fact]
    public async Task Handle_WhenDifferentCustomerAttemptsCancel_ReturnsForbidden()
    {
        // 1. ARRANGE: Alice owns the order, but Bob tries to cancel it
        var aliceId = CustomerId.New();
        var bobId = CustomerId.New();
        var order = Order.Create(aliceId, "USD").Value;
        await _orderRepository.AddAsync(order);

        var bob = FakeCurrentUser.AsCustomer(bobId.Value);
        var handler = new CancelOrderCommandHandler(_orderRepository, _unitOfWork, bob);

        // 2. ACT
        var result = await handler.Handle(new CancelOrderCommand(order.Id.Value, "Hijack attempt"), CancellationToken.None);

        // 3. ASSERT: Ownership check blocks Bob and order remains untouched
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(OrderErrors.Forbidden);
        order.Status.Should().Be(OrderStatus.Draft);
        _unitOfWork.SaveChangesCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_WhenAdminCancelsAnotherCustomersOrder_Succeeds()
    {
        // 1. ARRANGE: Alice owns the order, Admin cancels it for support reasons
        var aliceId = CustomerId.New();
        var order = Order.Create(aliceId, "USD").Value;
        await _orderRepository.AddAsync(order);

        var admin = FakeCurrentUser.AsAdmin();
        var handler = new CancelOrderCommandHandler(_orderRepository, _unitOfWork, admin);

        // 2. ACT
        var result = await handler.Handle(new CancelOrderCommand(order.Id.Value, "Admin support cancellation"), CancellationToken.None);

        // 3. ASSERT
        result.IsSuccess.Should().BeTrue();
        order.Status.Should().Be(OrderStatus.Cancelled);
        _unitOfWork.SaveChangesCount.Should().Be(1);
    }
}
