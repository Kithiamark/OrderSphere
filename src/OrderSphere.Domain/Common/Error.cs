namespace OrderSphere.Domain.Common;

/// <summary>
/// Represents a domain or business failure with a machine-readable Code and human-readable Description.
/// Implemented as a C# record for structural equality and immutability.
/// </summary>
public sealed record Error(string Code, string Description)
{
    public static readonly Error None = new(string.Empty, string.Empty);
    public static readonly Error NullValue = new("Error.NullValue", "The specified value is null.");

    public static Error NotFound(string code, string description) => new(code, description);
    public static Error Validation(string code, string description) => new(code, description);
    public static Error Conflict(string code, string description) => new(code, description);
    public static Error Forbidden(string code, string description) => new(code, description);
    public static Error Unauthorized(string code, string description) => new(code, description);
    public static Error Failure(string code, string description) => new(code, description);
}
