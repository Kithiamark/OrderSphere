namespace OrderSphere.Domain.Common;

/// <summary>
/// Base class for Value Objects in Domain-Driven Design (DDD).
/// Value Objects have no conceptual identity; they are defined strictly by their attributes
/// and must be immutable. Equality is determined by comparing atomic components.
/// 
/// Note: In modern C#, record types provide built-in value-based equality.
/// This base class is useful for custom equality components or can be combined with records.
/// </summary>
public abstract class ValueObject : IEquatable<ValueObject>
{
    public abstract IEnumerable<object?> GetAtomicValues();

    public override bool Equals(object? obj)
    {
        if (obj is null || obj.GetType() != GetType())
            return false;

        var other = (ValueObject)obj;
        return GetAtomicValues().SequenceEqual(other.GetAtomicValues());
    }

    public bool Equals(ValueObject? other) => Equals((object?)other);

    public override int GetHashCode() =>
        GetAtomicValues()
            .Aggregate(default(int), (hashcode, value) =>
                HashCode.Combine(hashcode, value?.GetHashCode() ?? 0));

    public static bool operator ==(ValueObject? left, ValueObject? right) =>
        Equals(left, right);

    public static bool operator !=(ValueObject? left, ValueObject? right) =>
        !Equals(left, right);
}
