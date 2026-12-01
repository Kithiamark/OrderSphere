using FluentAssertions;
using OrderSphere.Domain.Orders;
using OrderSphere.Domain.Orders.Events;
using OrderSphere.Domain.Shared;

namespace OrderSphere.UnitTests.Domain;

public class OrderTests
{
    private readonly CustomerId _customerId = CustomerId.New();
    private readonly Sku _sku1 = Sku.Create("SKU-KEYBOARD-001").Value;
    private readonly Sku _sku2 = Sku.Create("SKU-MOUSE-002").Value;
    private readonly Money _price50Usd = Money.Create(50m, "USD").Value;
    private readonly Money _price25Usd = Money.Create(25m, "USD").Value;

    [Fact]
    public void Create_InitializesOrderInDraftStatus_AndRaisesCreatedEvent()
    {
        // Act
        var orderResult = Order.Create(_customerId, "USD");

        // Assert
        orderResult.IsSuccess.Should().BeTrue();
        var order = orderResult.Value;
        order.Status.Should().Be(OrderStatus.Draft);
        order.CustomerId.Should().Be(_customerId);
        order.Currency.Should().Be("USD");
        order.Items.Should().BeEmpty();
        order.TotalPrice.Amount.Should().Be(0m);

        order.DomainEvents.Should().ContainSingle(e => e is OrderCreatedDomainEvent);
    }

    [Fact]
    public void AddItem_ToDraftOrder_CalculatesTotalPriceCorrectly()
    {
        // Arrange
        var order = Order.Create(_customerId, "USD").Value;

        // Act
        var addResult = order.AddItem(_sku1, _price50Usd, quantity: 2);

        // Assert
        addResult.IsSuccess.Should().BeTrue();
        order.Items.Should().HaveCount(1);
        order.TotalPrice.Amount.Should().Be(100m); // 50 * 2
    }

    [Fact]
    public void AddItem_WithExistingSku_IncrementsQuantityInsteadOfAddingNewRow()
    {
        // Arrange
        var order = Order.Create(_customerId, "USD").Value;
        order.AddItem(_sku1, _price50Usd, quantity: 2);

        // Act
        var addResult = order.AddItem(_sku1, _price50Usd, quantity: 3);

        // Assert
        addResult.IsSuccess.Should().BeTrue();
        order.Items.Should().HaveCount(1);
        order.Items.First().Quantity.Should().Be(5); // 2 + 3
        order.TotalPrice.Amount.Should().Be(250m);
    }

    [Fact]
    public void AddItem_WithCurrencyMismatch_ReturnsCurrencyMismatchError()
    {
        // Arrange
        var order = Order.Create(_customerId, "USD").Value;
        var eurPrice = Money.Create(50m, "EUR").Value;

        // Act
        var result = order.AddItem(_sku1, eurPrice, quantity: 1);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(OrderErrors.CurrencyMismatch);
    }

    [Fact]
    public void Submit_WhenOrderIsEmpty_ReturnsEmptyOrderError()
    {
        // Arrange
        var order = Order.Create(_customerId, "USD").Value;

        // Act
        var result = order.Submit();

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(OrderErrors.EmptyOrder);
        order.Status.Should().Be(OrderStatus.Draft);
    }

    [Fact]
    public void Submit_WithItems_TransitionsToSubmitted_AndRaisesSubmittedEvent()
    {
        // Arrange
        var order = Order.Create(_customerId, "USD").Value;
        order.AddItem(_sku1, _price50Usd, 1);

        // Act
        var result = order.Submit();

        // Assert
        result.IsSuccess.Should().BeTrue();
        order.Status.Should().Be(OrderStatus.Submitted);
        order.DomainEvents.OfType<OrderSubmittedDomainEvent>().Should().ContainSingle();
    }

    [Fact]
    public void AddItem_WhenOrderIsAlreadySubmitted_ReturnsCannotModifyNonDraftError()
    {
        // Arrange
        var order = Order.Create(_customerId, "USD").Value;
        order.AddItem(_sku1, _price50Usd, 1);
        order.Submit();

        // Act
        var result = order.AddItem(_sku2, _price25Usd, 1);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(OrderErrors.CannotModifyNonDraft);
    }

    [Fact]
    public void Lifecycle_FullProgressionFromDraftToShipped()
    {
        // Arrange
        var order = Order.Create(_customerId, "USD").Value;
        order.AddItem(_sku1, _price50Usd, 2);

        // Submit
        order.Submit().IsSuccess.Should().BeTrue();
        order.Status.Should().Be(OrderStatus.Submitted);

        // Pay
        order.MarkAsPaid().IsSuccess.Should().BeTrue();
        order.Status.Should().Be(OrderStatus.Paid);

        // Ship
        order.MarkAsShipped().IsSuccess.Should().BeTrue();
        order.Status.Should().Be(OrderStatus.Shipped);
    }

    [Fact]
    public void Cancel_ShippedOrder_ReturnsCannotCancelShippedError()
    {
        // Arrange
        var order = Order.Create(_customerId, "USD").Value;
        order.AddItem(_sku1, _price50Usd, 1);
        order.Submit();
        order.MarkAsPaid();
        order.MarkAsShipped();

        // Act
        var result = order.Cancel("Customer requested return");

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(OrderErrors.CannotCancelShipped);
        order.Status.Should().Be(OrderStatus.Shipped);
    }
}
