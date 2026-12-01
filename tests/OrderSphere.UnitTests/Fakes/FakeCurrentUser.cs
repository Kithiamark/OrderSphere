using OrderSphere.Application.Common.Security;

namespace OrderSphere.UnitTests.Fakes;

/// <summary>
/// In-memory fake for ICurrentUser so unit tests can simulate
/// any Customer, Admin, or Anonymous caller without ASP.NET HttpContext.
/// </summary>
public sealed class FakeCurrentUser : ICurrentUser
{
    public Guid? CustomerId { get; set; }
    public string? Email { get; set; }
    public bool IsAdmin { get; set; }
    public bool IsAuthenticated { get; set; }

    public static FakeCurrentUser AsCustomer(Guid customerId, string email = "customer@ordersphere.dev") =>
        new()
        {
            CustomerId = customerId,
            Email = email,
            IsAdmin = false,
            IsAuthenticated = true
        };

    public static FakeCurrentUser AsAdmin(Guid? adminId = null) =>
        new()
        {
            CustomerId = adminId ?? Guid.NewGuid(),
            Email = "admin@ordersphere.dev",
            IsAdmin = true,
            IsAuthenticated = true
        };

    public static FakeCurrentUser Anonymous() =>
        new()
        {
            CustomerId = null,
            Email = null,
            IsAdmin = false,
            IsAuthenticated = false
        };
}
