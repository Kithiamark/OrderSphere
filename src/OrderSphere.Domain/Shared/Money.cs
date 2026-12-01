using OrderSphere.Domain.Common;

namespace OrderSphere.Domain.Shared;

/// <summary>
/// Value Object representing monetary values.
/// Invariants:
/// - Currency cannot be null or empty and must be uppercase 3-letter ISO code (e.g., "USD").
/// - Operations (+, -) between mismatched currencies are strictly prohibited.
/// </summary>
public readonly record struct Money
{
    public decimal Amount { get; init; }
    public string Currency { get; init; }

    public static readonly Error InvalidCurrency =
        Error.Validation("Money.InvalidCurrency", "Currency code must be a valid 3-letter ISO code.");

    public static readonly Error CurrencyMismatch =
        Error.Validation("Money.CurrencyMismatch", "Cannot operate on monetary amounts with different currencies.");

    public static readonly Error NegativeAmount =
        Error.Validation("Money.NegativeAmount", "Money amount cannot be negative.");

    private Money(decimal amount, string currency)
    {
        Amount = amount;
        Currency = currency;
    }

    public static Result<Money> Create(decimal amount, string currency)
    {
        if (string.IsNullOrWhiteSpace(currency) || currency.Trim().Length != 3)
            return InvalidCurrency;

        if (amount < 0)
            return NegativeAmount;

        return new Money(amount, currency.Trim().ToUpperInvariant());
    }

    public static Money Zero(string currency = "USD") => new(0m, currency.ToUpperInvariant());

    public Result<Money> Add(Money other)
    {
        if (Currency != other.Currency)
            return CurrencyMismatch;

        return new Money(Amount + other.Amount, Currency);
    }

    public Result<Money> Subtract(Money other)
    {
        if (Currency != other.Currency)
            return CurrencyMismatch;

        if (Amount < other.Amount)
            return NegativeAmount;

        return new Money(Amount - other.Amount, Currency);
    }

    public Money Multiply(int quantity) =>
        new(Amount * quantity, Currency);

    public static Money operator +(Money left, Money right)
    {
        var result = left.Add(right);
        if (result.IsFailure)
            throw new InvalidOperationException(result.Error.Description);
        return result.Value;
    }

    public static Money operator *(Money money, int quantity) =>
        money.Multiply(quantity);

    public override string ToString() => $"{Amount:F2} {Currency}";
}
