namespace OrderSphere.Domain.Shared;

/// <summary>
/// Strongly-typed identifier for a Customer. Prevents Primitive Obsession
/// and eliminates accidental parameter-swapping bugs at compile time.
/// </summary>
public readonly record struct CustomerId(Guid Value)
{
    public static CustomerId New() => new(Guid.NewGuid());
    public static CustomerId Empty => new(Guid.Empty);

    public override string ToString() => Value.ToString();
}
