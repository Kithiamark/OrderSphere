using OrderSphere.Domain.Common;

namespace OrderSphere.Domain.Shared;

/// <summary>
/// Value Object representing a Stock Keeping Unit (SKU) identifying a product.
/// Encapsulates format validation so invalid SKUs cannot exist in the domain.
/// </summary>
public readonly record struct Sku
{
    public string Value { get; init; }

    public static readonly Error Empty =
        Error.Validation("Sku.Empty", "SKU cannot be empty.");

    public static readonly Error InvalidLength =
        Error.Validation("Sku.InvalidLength", "SKU must be between 3 and 30 characters.");

    private Sku(string value) => Value = value;

    public static Result<Sku> Create(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return Empty;

        var trimmed = value.Trim().ToUpperInvariant();

        if (trimmed.Length is < 3 or > 30)
            return InvalidLength;

        return new Sku(trimmed);
    }

    public override string ToString() => Value;
}
