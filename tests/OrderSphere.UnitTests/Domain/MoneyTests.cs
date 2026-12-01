using FluentAssertions;
using OrderSphere.Domain.Shared;

namespace OrderSphere.UnitTests.Domain;

public class MoneyTests
{
    [Fact]
    public void Create_WithValidAmountAndCurrency_ReturnsSuccessResult()
    {
        // Act
        var result = Money.Create(100.50m, "USD");

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Amount.Should().Be(100.50m);
        result.Value.Currency.Should().Be("USD");
    }

    [Fact]
    public void Create_WithNegativeAmount_ReturnsNegativeAmountError()
    {
        // Act
        var result = Money.Create(-10m, "USD");

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(Money.NegativeAmount);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("US")]
    [InlineData("USDT")]
    public void Create_WithInvalidCurrency_ReturnsInvalidCurrencyError(string currency)
    {
        // Act
        var result = Money.Create(50m, currency);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(Money.InvalidCurrency);
    }

    [Fact]
    public void Add_WithSameCurrency_SumsAmountsCorrectly()
    {
        // Arrange
        var m1 = Money.Create(20m, "USD").Value;
        var m2 = Money.Create(30m, "USD").Value;

        // Act
        var sum = m1.Add(m2);

        // Assert
        sum.IsSuccess.Should().BeTrue();
        sum.Value.Amount.Should().Be(50m);
        sum.Value.Currency.Should().Be("USD");
    }

    [Fact]
    public void Add_WithDifferentCurrencies_ReturnsCurrencyMismatchError()
    {
        // Arrange
        var usd = Money.Create(20m, "USD").Value;
        var eur = Money.Create(20m, "EUR").Value;

        // Act
        var result = usd.Add(eur);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(Money.CurrencyMismatch);
    }

    [Fact]
    public void Multiply_ScalesAmountCorrectly()
    {
        // Arrange
        var money = Money.Create(15.25m, "USD").Value;

        // Act
        var result = money * 3;

        // Assert
        result.Amount.Should().Be(45.75m);
        result.Currency.Should().Be("USD");
    }
}
