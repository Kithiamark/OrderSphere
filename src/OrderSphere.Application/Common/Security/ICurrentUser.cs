namespace OrderSphere.Application.Common.Security;

/// <summary>
/// Abstraction representing the authenticated user making the current request.
/// Defined in Application so handlers can enforce ownership and role rules
/// without depending on ASP.NET Core HttpContext directly (Dependency Inversion).
/// </summary>
public interface ICurrentUser
{
    Guid? CustomerId { get; }
    string? Email { get; }
    bool IsAdmin { get; }
    bool IsAuthenticated { get; }
}
